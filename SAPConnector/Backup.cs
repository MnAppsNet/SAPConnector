using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SAPConnector
{
    /// <summary>
    /// On-disk format of a backup file. Everything except the crypto parameters is encrypted.
    /// </summary>
    public class BackupFile
    {
        public string format { get; set; }
        public int version { get; set; }
        public string kdf { get; set; }
        public int iterations { get; set; }
        public string salt { get; set; }
        public string iv { get; set; }
        public string data { get; set; }
        public string mac { get; set; }
    }
    /// <summary>
    /// Plain content of a backup (connections with plain text passwords).
    /// </summary>
    public class BackupPayload
    {
        public string created { get; set; }
        public List<Connection> connections { get; set; }
    }
    public class BackupException : Exception
    {
        public bool WrongPassword { get; private set; }
        public BackupException(string message, bool wrong_password = false) : base(message)
        {
            WrongPassword = wrong_password;
        }
    }

    /// <summary>
    /// Password protected export/import of all connections.
    /// The passwords stored in config.json are bound to this machine and Windows user, so they are decrypted
    /// and re-encrypted with a key derived from the backup password:
    ///   PBKDF2-HMAC-SHA256 (random 16 byte salt) -> 32 byte AES-256-CBC key + 32 byte HMAC-SHA256 key,
    ///   random IV, encrypt-then-MAC (the MAC also covers the header so parameters cannot be tampered with).
    /// </summary>
    static class Backup
    {
        public const string FILE_EXTENSION = "sapcbak";
        public const string FILE_FILTER = "SAPConnector backup (*.sapcbak)|*.sapcbak|All files (*.*)|*.*";
        public const int MIN_PASSWORD_LENGTH = 8;
        const string FORMAT = "SAPConnectorBackup";
        const int VERSION = 1;
        const string KDF = "PBKDF2-SHA256";
        const int ITERATIONS = 600000;
        const int MIN_ITERATIONS = 100000;
        const int MAX_ITERATIONS = 10000000;

        /// <summary>
        /// Export connections to an encrypted backup file.
        /// Returns the descriptions of connections whose saved password could not be decrypted
        /// on this machine (they are exported without password).
        /// </summary>
        public static List<string> Export(string path, IEnumerable<Connection> connections, string password)
        {
            List<string> failed = new List<string>();
            BackupPayload payload = new BackupPayload
            {
                created = DateTime.Now.ToString("o"),
                connections = new List<Connection>()
            };
            foreach (Connection stored in connections)
            {
                Connection connection = stored.Clone();
                connection.Normalize();
                string plain;
                if (!Security.TryDecrypt(connection.password, out plain))
                    failed.Add(connection.description);
                connection.password = plain;
                payload.connections.Add(connection);
            }

            byte[] plain_bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
            byte[] salt = randomBytes(16);
            byte[] iv = randomBytes(16);
            byte[] enc_key, mac_key;
            deriveKeys(password, salt, ITERATIONS, out enc_key, out mac_key);
            try
            {
                byte[] cipher = aes(plain_bytes, enc_key, iv, true);
                BackupFile file = new BackupFile
                {
                    format = FORMAT,
                    version = VERSION,
                    kdf = KDF,
                    iterations = ITERATIONS,
                    salt = Convert.ToBase64String(salt),
                    iv = Convert.ToBase64String(iv),
                    data = Convert.ToBase64String(cipher)
                };
                file.mac = Convert.ToBase64String(computeMac(mac_key, file, iv, cipher));
                string json = JsonSerializer.Serialize(file, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, json, new UTF8Encoding(false));
            }
            finally
            {
                Array.Clear(plain_bytes, 0, plain_bytes.Length);
                Array.Clear(enc_key, 0, enc_key.Length);
                Array.Clear(mac_key, 0, mac_key.Length);
            }
            return failed;
        }

        /// <summary>
        /// Read and decrypt a backup file. The returned connections contain plain text passwords.
        /// Throws BackupException on an invalid file or a wrong password.
        /// </summary>
        public static List<Connection> Import(string path, string password)
        {
            BackupFile file;
            try
            {
                file = JsonSerializer.Deserialize<BackupFile>(File.ReadAllText(path));
            }
            catch (JsonException)
            {
                throw new BackupException("The selected file is not a SAPConnector backup.");
            }
            if (file == null || file.format != FORMAT)
                throw new BackupException("The selected file is not a SAPConnector backup.");
            if (file.version > VERSION)
                throw new BackupException("The backup was created by a newer version of SAPConnector.");
            if (file.kdf != KDF || file.iterations < MIN_ITERATIONS || file.iterations > MAX_ITERATIONS)
                throw new BackupException("The backup uses unsupported encryption parameters.");

            byte[] salt, iv, cipher, mac;
            try
            {
                salt = Convert.FromBase64String(file.salt ?? "");
                iv = Convert.FromBase64String(file.iv ?? "");
                cipher = Convert.FromBase64String(file.data ?? "");
                mac = Convert.FromBase64String(file.mac ?? "");
            }
            catch (FormatException)
            {
                throw new BackupException("The backup file is corrupted.");
            }
            if (salt.Length < 16 || iv.Length != 16 || cipher.Length == 0 || mac.Length != 32)
                throw new BackupException("The backup file is corrupted.");

            byte[] enc_key, mac_key;
            deriveKeys(password, salt, file.iterations, out enc_key, out mac_key);
            byte[] plain_bytes = null;
            try
            {
                if (!fixedTimeEquals(mac, computeMac(mac_key, file, iv, cipher)))
                    throw new BackupException("Wrong password or the backup file has been modified.", true);
                plain_bytes = aes(cipher, enc_key, iv, false);
                BackupPayload payload = JsonSerializer.Deserialize<BackupPayload>(plain_bytes);
                if (payload == null || payload.connections == null)
                    throw new BackupException("The backup file is corrupted.");
                List<Connection> connections = payload.connections.Where(c => c != null).ToList();
                foreach (Connection connection in connections)
                    connection.Normalize();
                return connections;
            }
            catch (CryptographicException)
            {
                throw new BackupException("The backup file is corrupted.");
            }
            catch (JsonException)
            {
                throw new BackupException("The backup file is corrupted.");
            }
            finally
            {
                if (plain_bytes != null) Array.Clear(plain_bytes, 0, plain_bytes.Length);
                Array.Clear(enc_key, 0, enc_key.Length);
                Array.Clear(mac_key, 0, mac_key.Length);
            }
        }

        private static void deriveKeys(string password, byte[] salt, int iterations, out byte[] enc_key, out byte[] mac_key)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256))
            {
                byte[] key_material = kdf.GetBytes(64);
                enc_key = new byte[32];
                mac_key = new byte[32];
                Buffer.BlockCopy(key_material, 0, enc_key, 0, 32);
                Buffer.BlockCopy(key_material, 32, mac_key, 0, 32);
                Array.Clear(key_material, 0, key_material.Length);
            }
        }
        private static byte[] aes(byte[] input, byte[] key, byte[] iv, bool encrypt)
        {
            using (Aes aes = Aes.Create())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (ICryptoTransform transform = encrypt ? aes.CreateEncryptor(key, iv) : aes.CreateDecryptor(key, iv))
                {
                    return transform.TransformFinalBlock(input, 0, input.Length);
                }
            }
        }
        private static byte[] computeMac(byte[] mac_key, BackupFile file, byte[] iv, byte[] cipher)
        {
            byte[] header = Encoding.UTF8.GetBytes($"{file.format}|{file.version}|{file.kdf}|{file.iterations}|{file.salt}|");
            using (HMACSHA256 hmac = new HMACSHA256(mac_key))
            {
                hmac.TransformBlock(header, 0, header.Length, null, 0);
                hmac.TransformBlock(iv, 0, iv.Length, null, 0);
                hmac.TransformFinalBlock(cipher, 0, cipher.Length);
                return hmac.Hash;
            }
        }
        private static bool fixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
        private static byte[] randomBytes(int length)
        {
            byte[] bytes = new byte[length];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            return bytes;
        }
    }
}

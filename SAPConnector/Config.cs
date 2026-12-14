using System.Text.Json;
using System.Collections.Generic;

namespace SAPConnector
{
    [System.Serializable]
    public class Connection
    {
        public Connection() { }
        public Connection(string guid, string description,
                    string host, string system_id, string instance,
                    string client, string language,
                    string username, string password = "", string notes = "",
                    string process = "") {
            this.guid = guid;
            this.description = description;
            this.host = host;
            this.system_id = system_id;
            this.instance = instance;
            this.client = client;
            this.language = language;
            this.username = username;
            this.password = password;
            this.notes = notes;
            this.process = process;
        }
        public string guid { get; set; }
        public string description { get; set; }
        public string host { get; set; }
        public string system_id { get; set; }
        public string instance { get; set; }
        public string client { get; set; }
        public string language { get; set; }
        public string username { get; set; }
        public string password { get; set; }
        public string notes { get; set; }
        public string process { get; set; }
        public Connection Clone()
        {
            return (Connection)MemberwiseClone();
        }
        public void Normalize()
        { //Replace missing values (e.g. fields added in newer versions) with empty strings
            if (string.IsNullOrWhiteSpace(guid)) guid = System.Guid.NewGuid().ToString();
            description = description ?? "";
            host = host ?? "";
            system_id = system_id ?? "";
            instance = string.IsNullOrEmpty(instance) ? "0" : instance;
            client = string.IsNullOrEmpty(client) ? "0" : client;
            language = string.IsNullOrEmpty(language) ? "EN" : language;
            username = username ?? "";
            password = password ?? "";
            notes = notes ?? "";
            process = process ?? "";
        }
        public override string ToString()
        {
            return description;
        }
        public override bool Equals(object obj)
        {
            if (obj is Connection)
                return this.guid == ((Connection)obj).guid;
            if (obj is string)
                return this.guid == (string)obj;
            return false;
        }
        public override int GetHashCode()
        {
            return guid == null ? 0 : guid.GetHashCode();
        }
    }
    [System.Serializable]
    public class Config
    {
        public const string APP_FOLDER = "SAPConnector";
        public const string CONFIG_FILE = "config.json";
        public const System.Environment.SpecialFolder APP_DATA_PATH = System.Environment.SpecialFolder.LocalApplicationData;
        public string sapshcut { get; set; }
        public IList<Connection> connections { get; set; }
        public bool save()
        {
            return Config.Save(this);
        }
        private static string ConfigPath()
        {
            string app_data = System.Environment.GetFolderPath(APP_DATA_PATH);
            return System.IO.Path.Combine(app_data, APP_FOLDER, CONFIG_FILE);
        }
        public static Config Initialize(Config conf = null)
        {
            if (conf == null)
                conf = new Config();
            if (conf.connections == null)
                conf.connections = new List<Connection>();
            //Look for sapshcut location
            string[] search_paths =
            {
                    @"C:\Program Files\SAP\FrontEnd\SAPGUI\sapshcut.exe",
                    @"C:\Program Files (x86)\SAP\FrontEnd\SAPGUI\sapshcut.exe"
                };
            conf.sapshcut = "";
            foreach (string path in search_paths)
            {
                if (System.IO.File.Exists(path))
                {
                    conf.sapshcut = path;
                    break;
                }
            }
            if (conf.sapshcut == "")
            {
                System.Windows.Forms.MessageBox.Show(
                       "Please choose the path to sapshcut.exe.\nIt should be somewhere in the installation folder of SAP GUI.",
                       "Choose the path to sapshcut.exe",
                       System.Windows.Forms.MessageBoxButtons.OK,
                       System.Windows.Forms.MessageBoxIcon.Information);
                using (System.Windows.Forms.OpenFileDialog file_dialog = new System.Windows.Forms.OpenFileDialog())
                {
                    file_dialog.Title = "Choose the path to sapshcut.exe";
                    file_dialog.Filter = "sapshcut.exe|sapshcut.exe|*.exe|*.exe";
                    if (file_dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        conf.sapshcut = file_dialog.FileName;
                    }
                }
            }
            if (conf.sapshcut == "")
            {
                System.Windows.Forms.MessageBox.Show(
                       "Failed to determine the path to sapshcut.exe",
                       "Error",
                       System.Windows.Forms.MessageBoxButtons.OK,
                       System.Windows.Forms.MessageBoxIcon.Error);
                return null;
            }
            Save(conf);
            return conf;
        }
        public static Config Load()
        {
            string json_path = ConfigPath();
            if (!System.IO.File.Exists(json_path))
            {
                //No config to load...
                return Initialize();
            }
            Config conf;
            try
            {
                string json = System.IO.File.ReadAllText(json_path);
                conf = JsonSerializer.Deserialize<Config>(json);
                if (conf == null) throw new JsonException("Configuration file is empty");
            }
            catch (System.Exception e)
            {
                //Keep the broken file so that nothing is lost and start with a fresh configuration
                string broken_path = json_path + "." + System.DateTime.Now.ToString("yyyyMMddHHmmss") + ".corrupt";
                try { System.IO.File.Move(json_path, broken_path); } catch { }
                System.Windows.Forms.MessageBox.Show(
                       $"Failed to read the configuration file:\n{e.Message}\n\nThe file was renamed to:\n{broken_path}\n\nA new configuration will be created.",
                       "Error",
                       System.Windows.Forms.MessageBoxButtons.OK,
                       System.Windows.Forms.MessageBoxIcon.Error);
                return Initialize();
            }
            if (conf.connections == null)
            {
                conf.connections = new List<Connection>();
            }
            foreach (Connection connection in conf.connections)
                connection.Normalize();
            return conf;
        }
        public static bool Save(Config conf)
        {
            string json_path = ConfigPath();
            string tmp_path = json_path + ".tmp";
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(json_path));
                string json = JsonSerializer.Serialize(conf);
                //Write to a temporary file first so that a failure never leaves a half-written config behind
                System.IO.File.WriteAllText(tmp_path, json);
                if (System.IO.File.Exists(json_path))
                    System.IO.File.Replace(tmp_path, json_path, null);
                else
                    System.IO.File.Move(tmp_path, json_path);
                return true;
            }
            catch (System.Exception e)
            {
                System.Windows.Forms.MessageBox.Show(
                       "Failed to save configuration:\n" + e.Message,
                       "Error",
                       System.Windows.Forms.MessageBoxButtons.OK,
                       System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }
    }
}

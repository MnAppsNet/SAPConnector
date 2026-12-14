using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SAPConnector
{
    class Connector
    {
        public static bool ConnectToSystem(Config conf, string guid)
        { //Connect to SAP system
            //Check configuration for sapshcut.exe path
            if (!System.IO.File.Exists(conf.sapshcut))
            {
                if (Config.Initialize(conf) == null) return false;
            }
            //Gather connection information
            Connection connection = getConnectionInfo(conf.connections, guid);
            if (connection == null) return false; //Failed to get connection info
            //Execute sapshcut.exe with connection arguments
            return ConnectToSystem(conf.sapshcut, connection);
        }
        public static bool ConnectToSystem(string sapshcut, Connection connection)
        {
            //Work on a copy so that the caller's object is not modified
            connection = connection.Clone();
            connection.Normalize();
            //Fix arguments formating
            connection.instance = connection.instance.PadLeft(2, '0');
            connection.client = connection.client.PadLeft(3, '0');

            //Execute sapshcut
            string arguments = $"-max -guiparm=\"{connection.host} {connection.instance}\" " +
                               quoteArgument($"-system={connection.system_id}") + " " +
                               quoteArgument($"-client={connection.client}") + " " +
                               quoteArgument($"-l={connection.language}");
            if (connection.username != "")
                arguments += " " + quoteArgument($"-user={connection.username}") +
                             " " + quoteArgument($"-pw={connection.password}");
            return execute(sapshcut, arguments);
        }
        private static string quoteArgument(string argument)
        { //Quote an argument only when needed (e.g. passwords with spaces or quotes), following the Windows command line rules
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
                return argument;
            StringBuilder sb = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\') { backslashes++; continue; }
                if (c == '"')
                    sb.Append('\\', backslashes * 2 + 1);
                else
                    sb.Append('\\', backslashes);
                backslashes = 0;
                sb.Append(c);
            }
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }
        private static bool execute(string executable, string arguments)
        { //Execute a process with specified arguments
            try
            {
                System.Diagnostics.ProcessStartInfo start_info = new System.Diagnostics.ProcessStartInfo();
                start_info.FileName = executable;
                start_info.Arguments = arguments;
                start_info.UseShellExecute = false;
                using (System.Diagnostics.Process.Start(start_info)) { }
                return true;
            }
            catch (Exception e)
            {
                System.Windows.Forms.MessageBox.Show(
                      $"Failed to start {executable}:\n{e.Message}",
                      "Error",
                      System.Windows.Forms.MessageBoxButtons.OK,
                      System.Windows.Forms.MessageBoxIcon.Error);
                return false;
            }
        }
        private static Connection getConnectionInfo(IList<Connection> connections, string guid)
        { //Get connection information (a copy, the stored connection keeps its encrypted password)
            Connection stored = connections.FirstOrDefault(item => item.guid == guid);
            if (stored == null)
            {
                System.Windows.Forms.MessageBox.Show(
                      "Connection information not found for the selected system",
                      "Missing connection information",
                      System.Windows.Forms.MessageBoxButtons.OK,
                      System.Windows.Forms.MessageBoxIcon.Error);
                return null;
            }
            Connection connection = stored.Clone();
            connection.Normalize();
            string password;
            if (connection.password != "" && Security.TryDecrypt(connection.password, out password))
            {
                connection.password = password;
            }
            else if (connection.username != "")
            {
                //If password is not saved (or cannot be decrypted on this machine), ask for user input
                using (PasswordInput password_input = new PasswordInput())
                {
                    password_input.Text = $"Password - {connection.description}";
                    if (password_input.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                        return null;
                    connection.password = password_input.password.Text;
                }
            }
            return connection;
        }
    }
}

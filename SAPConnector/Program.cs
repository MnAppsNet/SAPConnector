using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace SAPConnector
{
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Config conf = Config.Load();
            if (conf == null) return; //Configuration could not be initialized (sapshcut.exe not found)

            string[] parts = string.Join(" ", args).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0)
            { //Application run with arguments (connection shortcut), the last argument is the connection guid
                string guid = parts[parts.Length - 1];
                if (conf.connections.Any(item => item.guid == guid))
                {
                    Connector.ConnectToSystem(conf, guid);
                    return;
                }
                MessageBox.Show(
                    "The connection of this shortcut was not found. It may have been deleted.",
                    "Connection not found",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            Application.Run(new Main(conf));
        }
    }
}

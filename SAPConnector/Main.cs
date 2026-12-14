using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace SAPConnector
{
    public partial class Main : Form
    {
        const string CONNECTON_PLACEHOLDER = "Connection Name...";
        private Config conf;
        private bool loading = false; //Suppress change detection while the screen is filled programmatically

        public Main(Config conf)
        {
            this.conf = conf;
            InitializeComponent();
        }
        private void Form_Main_Load(object sender, EventArgs e)
        {
            loadConnections();
            updateSaveButton();
        }
        private void description_Leave(object sender, EventArgs e)
        {
            if (description.Text == "") description.Text = CONNECTON_PLACEHOLDER;
        }

        private void description_Enter(object sender, EventArgs e)
        {
            if (description.Text == CONNECTON_PLACEHOLDER) description.Text = "";
        }

        private void description_TextChanged(object sender, EventArgs e)
        {
            if (loading) return;
            if (label_guid.Text == "" && description.Text != CONNECTON_PLACEHOLDER && description.Text != "")
            {
                label_guid.Text = Guid.NewGuid().ToString();
            }
            updateSaveButton();
        }

        private void dropdown_connection_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            loadConnection(description.SelectedItem as Connection);
        }
        private void button_save_Click(object sender, EventArgs e)
        {
            saveConnection();
        }

        private void textbox_value_changed(object sender, EventArgs e)
        {
            updateSaveButton();
        }

        private void updateSaveButton()
        { //Show the save button when the screen differs from the stored connection
            if (loading) return;
            if (label_guid.Text == "")
            {
                button_save.Visible = conf.connections.Count == 0;
                return;
            }
            Connection stored = findConnection(label_guid.Text);
            button_save.Visible = stored == null || hasChanges(stored);
        }
        private bool hasChanges(Connection stored)
        {
            string stored_password;
            Security.TryDecrypt(stored.password, out stored_password);
            bool password_saved = stored.password != "";
            return description.Text != stored.description
                || host.Text != stored.host
                || system_id.Text != stored.system_id
                || instance.Value.ToString() != stored.instance
                || client.Value.ToString() != stored.client
                || language.Text != stored.language
                || username.Text != stored.username
                || notes.Text != stored.notes
                || process.Text != stored.process
                || checkbox_save_password.Checked != password_saved
                || (checkbox_save_password.Checked && password.Text != stored_password);
        }
        private Connection findConnection(string guid)
        {
            return conf.connections.FirstOrDefault(item => item.guid == guid);
        }

        private void clearScreen(bool clear_password = true)
        {
            loading = true;
            try
            {
                description.SelectedItem = null;
                description.Text = CONNECTON_PLACEHOLDER;
                label_guid.ResetText();
                notes.ResetText();
                process.ResetText();
                host.ResetText();
                system_id.ResetText();
                language.Text = "EN";
                username.ResetText();
                checkbox_save_password.Checked = false;
                if (clear_password) password.ResetText();
                instance.Value = 0;
                client.Value = 0;
            }
            finally { loading = false; }
            updateSaveButton();
        }
        private void loadConnections()
        {
            loading = true;
            try
            {
                description.Items.Clear();
                foreach (Connection connection in conf.connections)
                {
                    description.Items.Add(connection);
                }
            }
            finally { loading = false; }
        }
        private void loadConnection(Connection connection, bool keep_unsaved_password = false)
        {
            if (connection == null) return;
            loading = true;
            try
            {
                description.SelectedItem = connection;
                description.Text = connection.description;
                label_guid.Text = connection.guid;
                host.Text = connection.host;
                system_id.Text = connection.system_id;
                language.Text = connection.language;
                username.Text = connection.username;
                notes.Text = connection.notes;
                process.Text = connection.process;
                //A saved password that cannot be decrypted (config copied from another PC/user) is shown empty,
                //you will be asked for it when connecting
                //keep_unsaved_password: right after saving, keep a typed (but not saved) password so that it can be used to connect
                if (connection.password != "" || !keep_unsaved_password)
                {
                    string saved_password;
                    Security.TryDecrypt(connection.password, out saved_password);
                    password.Text = saved_password;
                }
                checkbox_save_password.Checked = connection.password != "";
                instance.Value = parseNumber(connection.instance, instance.Maximum);
                client.Value = parseNumber(connection.client, client.Maximum);
            }
            finally { loading = false; }
            updateSaveButton();
        }
        private static decimal parseNumber(string value, decimal maximum)
        {
            int number;
            if (!int.TryParse(value, out number) || number < 0 || number > maximum) return 0;
            return number;
        }

        private bool saveConnection()
        {
            //Validation checks
            if (!isInputValid()) return false;
            Connection connection = findConnection(label_guid.Text);
            if (connection == null)
            {
                //Connection not found, create a new one
                connection = new Connection();
                connection.guid = label_guid.Text;
                conf.connections.Add(connection);
            }
            connection.description = description.Text;
            connection.host = host.Text;
            connection.system_id = system_id.Text;
            connection.language = language.Text;
            connection.instance = instance.Value.ToString();
            connection.client = client.Value.ToString();
            connection.username = username.Text;
            connection.password = ((checkbox_save_password.Checked) ? (Security.Encrypt(password.Text)) : (""));
            connection.notes = notes.Text;
            connection.process = process.Text;
            bool saved = conf.save();
            clearScreen(checkbox_save_password.Checked);
            loadConnections();
            loadConnection(connection, true);
            if (!saved) button_save.Visible = true;
            return saved;
        }
        private bool isInputValid()
        {
            if (description.Text == "" || description.Text == CONNECTON_PLACEHOLDER)
                return invalid("Please set a connection name", description);
            if (host.Text == "")
                return invalid("Please set a host", host);
            if (system_id.Text == "")
                return invalid("Please set a system ID", system_id);
            if (language.Text == "") language.Text = "EN";
            if (label_guid.Text == "") label_guid.Text = Guid.NewGuid().ToString();
            return true;
        }
        private bool invalid(string message, Control control)
        {
            MessageBox.Show(
              message,
              "Missing connection information",
              MessageBoxButtons.OK,
              MessageBoxIcon.Warning);
            control.Focus();
            return false;
        }

        private void button_new_Click(object sender, EventArgs e)
        {
            clearScreen();
        }

        private void button_connect_Click(object sender, EventArgs e)
        {
            if (!isInputValid())
            {
                return;
            }
            string connect_password = password.Text;
            if (username.Text != "" && connect_password == "")
            {
                using (PasswordInput password_input = new PasswordInput())
                {
                    if (password_input.ShowDialog(this) != DialogResult.OK)
                        return;
                    connect_password = password_input.password.Text;
                }
            }
            Connector.ConnectToSystem(conf.sapshcut,
                new Connection(
                    label_guid.Text,
                    description.Text,
                    host.Text,
                    system_id.Text,
                    instance.Value.ToString(),
                    client.Value.ToString(),
                    language.Text,
                    username.Text,
                    connect_password));
        }

        private void button_delete_Click(object sender, EventArgs e)
        {
            if (label_guid.Text == "") return;
            Connection connection = findConnection(label_guid.Text);
            if (connection == null)
            { //Not saved yet, just discard the input
                clearScreen();
                return;
            }
            if (MessageBox.Show(
                $"Do you really want to delete connection '{connection.description}'?",
                $"Delete '{connection.description}'",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            conf.connections.Remove(connection);
            conf.save();
            loadConnections();
            clearScreen();
        }

        private void button_shortcut_Click(object sender, EventArgs e)
        {
            Connection connection = findConnection(label_guid.Text);
            if (connection == null)
            {
                MessageBox.Show(
                    "Please select or save a connection first.",
                    "Create shortcut",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }
            Shortcut.Create(connection.description, connection.guid);
        }

        private void button_execute_Click(object sender, EventArgs e)
        {
            if (process.Text.Trim() == "") return;
            try
            {
                System.Diagnostics.ProcessStartInfo startInfo = new System.Diagnostics.ProcessStartInfo();
                startInfo.WindowStyle = System.Diagnostics.ProcessWindowStyle.Normal;
                startInfo.FileName = process.Text.Trim();
                startInfo.UseShellExecute = true;
                using (System.Diagnostics.Process.Start(startInfo)) { }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to start '{process.Text}':\n{ex.Message}",
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void button_menu_Click(object sender, EventArgs e)
        {
            menu.Show(button_menu, new Point(0, button_menu.Height));
        }

        private void menu_export_Click(object sender, EventArgs e)
        {
            if (conf.connections.Count == 0)
            {
                MessageBox.Show("There are no connections to export.", "Export backup",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (button_save.Visible && findConnection(label_guid.Text) != null &&
                MessageBox.Show("The current connection has unsaved changes that will not be included in the backup.\nContinue?",
                    "Export backup", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            string path;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "Export backup";
                dialog.Filter = Backup.FILE_FILTER;
                dialog.DefaultExt = Backup.FILE_EXTENSION;
                dialog.FileName = $"SAPConnector_{DateTime.Now:yyyyMMdd}.{Backup.FILE_EXTENSION}";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                path = dialog.FileName;
            }
            string backup_password;
            using (BackupPasswordDialog dialog = new BackupPasswordDialog(true))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                backup_password = dialog.Password;
            }

            List<string> failed;
            Cursor = Cursors.WaitCursor;
            try
            {
                failed = Backup.Export(path, conf.connections, backup_password);
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                MessageBox.Show("Failed to export the backup:\n" + ex.Message, "Export backup",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Cursor = Cursors.Default;

            string message = $"{conf.connections.Count} connection(s) exported to:\n{path}";
            if (failed.Count > 0)
                message += "\n\nThe saved password of the following connection(s) could not be decrypted on this " +
                           "computer and was not included:\n- " + string.Join("\n- ", failed);
            MessageBox.Show(message, "Export backup", MessageBoxButtons.OK,
                failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        private void menu_import_Click(object sender, EventArgs e)
        {
            string path;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Import backup";
                dialog.Filter = Backup.FILE_FILTER;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                path = dialog.FileName;
            }

            List<Connection> imported = null;
            while (imported == null)
            {
                string backup_password;
                using (BackupPasswordDialog dialog = new BackupPasswordDialog(false))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    backup_password = dialog.Password;
                }
                Cursor = Cursors.WaitCursor;
                try
                {
                    imported = Backup.Import(path, backup_password);
                }
                catch (BackupException ex)
                {
                    Cursor = Cursors.Default;
                    MessageBox.Show(ex.Message, "Import backup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    if (!ex.WrongPassword) return; //Let the user retry only when the password was wrong
                }
                catch (Exception ex)
                {
                    Cursor = Cursors.Default;
                    MessageBox.Show("Failed to import the backup:\n" + ex.Message, "Import backup",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                Cursor = Cursors.Default;
            }

            if (imported.Count == 0)
            {
                MessageBox.Show("The backup does not contain any connections.", "Import backup",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool replace = false;
            if (conf.connections.Count > 0)
            {
                DialogResult answer = MessageBox.Show(
                    $"The backup contains {imported.Count} connection(s).\n\n" +
                    "Do you want to keep your current connections?\n\n" +
                    "Yes - Merge: add the connections of the backup, connections that exist in both are overwritten by the backup.\n" +
                    "No - Replace: delete all current connections and keep only the ones of the backup.",
                    "Import backup",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                replace = answer == DialogResult.No;
            }

            //Passwords are stored encrypted with the key of this computer/user
            foreach (Connection connection in imported)
                connection.password = Security.Encrypt(connection.password);

            if (replace)
            {
                conf.connections = imported;
            }
            else
            {
                foreach (Connection connection in imported)
                {
                    int index = conf.connections.IndexOf(connection); //Connections are equal when they have the same guid
                    if (index >= 0)
                        conf.connections[index] = connection;
                    else
                        conf.connections.Add(connection);
                }
            }
            bool saved = conf.save();
            loadConnections();
            clearScreen();
            if (saved)
                MessageBox.Show($"{imported.Count} connection(s) imported.", "Import backup",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}

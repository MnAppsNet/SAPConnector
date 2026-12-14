using System;
using System.Drawing;
using System.Windows.Forms;

namespace SAPConnector
{
    /// <summary>
    /// Asks for the backup password. When confirm is true (export) the password must be entered twice
    /// and have a minimum length.
    /// </summary>
    public class BackupPasswordDialog : Form
    {
        private readonly bool confirm;
        private readonly TextBox textbox_password;
        private readonly TextBox textbox_confirm;

        public string Password { get { return textbox_password.Text; } }

        public BackupPasswordDialog(bool confirm)
        {
            this.confirm = confirm;
            Text = confirm ? "Export backup" : "Import backup";
            Font = new Font("Arial", 9F);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(300, confirm ? 150 : 100);

            Label label_info = new Label
            {
                Location = new Point(10, 10),
                Size = new Size(280, 32),
                Text = confirm
                    ? $"The backup contains all connections and passwords. Choose a password (min. {Backup.MIN_PASSWORD_LENGTH} characters) to protect it:"
                    : "Enter the password of the backup:"
            };
            textbox_password = new TextBox
            {
                Location = new Point(10, 45),
                Size = new Size(280, 21),
                UseSystemPasswordChar = true,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(label_info);
            Controls.Add(textbox_password);

            int y = 75;
            if (confirm)
            {
                Label label_confirm = new Label
                {
                    Location = new Point(10, y),
                    Size = new Size(280, 16),
                    Text = "Confirm password:"
                };
                textbox_confirm = new TextBox
                {
                    Location = new Point(10, y + 18),
                    Size = new Size(280, 21),
                    UseSystemPasswordChar = true,
                    BorderStyle = BorderStyle.FixedSingle
                };
                Controls.Add(label_confirm);
                Controls.Add(textbox_confirm);
                y += 48;
            }

            Button button_ok = new Button
            {
                Text = "OK",
                Location = new Point(134, y),
                Size = new Size(75, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.MediumAquamarine
            };
            Button button_cancel = new Button
            {
                Text = "Cancel",
                Location = new Point(215, y),
                Size = new Size(75, 24),
                FlatStyle = FlatStyle.Flat,
                DialogResult = DialogResult.Cancel
            };
            button_ok.Click += button_ok_Click;
            Controls.Add(button_ok);
            Controls.Add(button_cancel);
            AcceptButton = button_ok;
            CancelButton = button_cancel;
        }

        private void button_ok_Click(object sender, EventArgs e)
        {
            if (textbox_password.Text == "")
            {
                MessageBox.Show(this, "Please enter a password.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (confirm)
            {
                if (textbox_password.Text.Length < Backup.MIN_PASSWORD_LENGTH)
                {
                    MessageBox.Show(this, $"The password must have at least {Backup.MIN_PASSWORD_LENGTH} characters.",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (textbox_password.Text != textbox_confirm.Text)
                {
                    MessageBox.Show(this, "The passwords do not match.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    textbox_confirm.Focus();
                    textbox_confirm.SelectAll();
                    return;
                }
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}

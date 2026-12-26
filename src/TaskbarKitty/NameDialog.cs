using System.Drawing;
using System.Windows.Forms;

namespace TaskbarKitty
{
    static class NameDialog
    {
        /// <returns>The new name, empty for none, or null when nothing should change.</returns>
        public static string Ask(string now, Icon icon)
        {
            using (var form = new Form
            {
                Text = "Name her", Icon = icon, Font = SystemFonts.MessageBoxFont, AutoScaleMode = AutoScaleMode.Font, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ShowInTaskbar = false, TopMost = true, StartPosition = FormStartPosition.CenterScreen,
            })
            using (var rows = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(12) })
            {
                var label = new Label { Text = "What is she called?", AutoSize = true, Margin = new Padding(3, 3, 3, 6) };
                var box = new TextBox { Text = now, MaxLength = 20, Width = form.Font.Height * 14 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, Anchor = AnchorStyles.Right };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
                rows.Controls.Add(label, 0, 0); rows.SetColumnSpan(label, 2);
                rows.Controls.Add(box, 0, 1); rows.SetColumnSpan(box, 2);
                rows.Controls.Add(ok, 0, 2); rows.Controls.Add(cancel, 1, 2);
                form.Controls.Add(rows);
                form.AcceptButton = ok; form.CancelButton = cancel;
                form.Shown += (s, e) => form.Activate();
                return form.ShowDialog() == DialogResult.OK ? box.Text.Trim() : null;
            }
        }
    }
}

using System.Drawing;
using System.Windows.Forms;

namespace TaskbarKitty
{
    static class NameDialog
    {
        /// <summary>A question with a button for each answer.</summary>
        /// <returns>Which one, or -1 when it was closed.</returns>
        public static int Choose(string title, string question, string[] answers, Icon icon)
        {
            int chosen = -1;
            using (var form = new Form
            {
                Text = title, Icon = icon, Font = SystemFonts.MessageBoxFont, AutoScaleMode = AutoScaleMode.Font, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ShowInTaskbar = false, TopMost = true, StartPosition = FormStartPosition.CenterScreen, KeyPreview = true,
            })
            using (var rows = new TableLayoutPanel { AutoSize = true, ColumnCount = answers.Length, Padding = new Padding(12) })
            {
                var label = new Label { Text = question, AutoSize = true, UseMnemonic = false, Margin = new Padding(3, 3, 3, 10) };
                rows.Controls.Add(label, 0, 0); rows.SetColumnSpan(label, answers.Length);
                for (int i = 0; i < answers.Length; i++)
                {
                    int n = i;
                    var button = new Button { Text = answers[i], AutoSize = true };
                    button.Click += (s, e) => { chosen = n; form.Close(); };
                    rows.Controls.Add(button, i, 1);
                }
                form.Controls.Add(rows);
                form.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) form.Close(); };
                form.Shown += (s, e) => form.Activate();
                form.ShowDialog();
                return chosen;
            }
        }

        /// <returns>What was typed, which may be nothing, or null when nothing should change.</returns>
        public static string Ask(string title, string question, string now, Icon icon, int longest = 20)
        {
            using (var form = new Form
            {
                Text = title, Icon = icon, Font = SystemFonts.MessageBoxFont, AutoScaleMode = AutoScaleMode.Font, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ShowInTaskbar = false, TopMost = true, StartPosition = FormStartPosition.CenterScreen,
            })
            using (var rows = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(12) })
            {
                var label = new Label { Text = question, AutoSize = true, Margin = new Padding(3, 3, 3, 6) };
                var box = new TextBox { Text = now, MaxLength = longest, Width = form.Font.Height * (longest > 20 ? 20 : 14) };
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

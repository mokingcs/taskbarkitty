using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace TaskbarKitty
{
    /// <summary>Her window: the page from <see cref="Panel"/> in the web view of Windows.</summary>
    sealed class AppWindow : Form
    {
        readonly Panel panel;
        readonly Companion mind;
        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill };
        static bool found;                                  // the loader of the web view
        bool loaded;

        public Panel Panel { get { return panel; } }

        public AppWindow(Panel panel, Companion mind, Icon icon)
        {
            this.panel = panel; this.mind = mind;
            Text = "Taskbar Kitty"; Name = "TaskbarKittyApp"; Icon = icon;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = web.DefaultBackgroundColor = MenuLook.Dark() ? Color.FromArgb(38, 32, 29) : Color.FromArgb(253, 249, 244);
            var room = Screen.FromPoint(Cursor.Position).WorkingArea;
            double zoom = Native.Zoom(Screen.FromPoint(Cursor.Position).Bounds);
            Size = new Size(Math.Min(room.Width, (int)(1140 * zoom)), Math.Min(room.Height, (int)(780 * zoom)));
            MinimumSize = new Size(Math.Min(room.Width, (int)(500 * zoom)), Math.Min(room.Height, (int)(460 * zoom)));
            Controls.Add(web);
        }

        /// <summary>Throws when this PC has no web view, or won't start it.</summary>
        public async Task Fill(string folder)
        {
            // Once: after the first window has loaded it, saying where it is throws.
            if (!found) { CoreWebView2Environment.SetLoaderDllFolderPath(WebParts.Loader(folder)); found = true; }
            var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(folder, "web"));
            await web.EnsureCoreWebView2Async(environment);
            var view = web.CoreWebView2;
            view.Settings.AreDevToolsEnabled = view.Settings.AreBrowserAcceleratorKeysEnabled = view.Settings.IsStatusBarEnabled = false;
            view.NewWindowRequested += (s, e) => e.Handled = true;
            bool ours = false;                              // there is one page, and nowhere to go from it
            view.NavigationStarting += (s, e) => { e.Cancel = ours; ours = true; };
            view.WebMessageReceived += (s, e) =>
            {
                panel.Got(e.TryGetWebMessageAsString(), DateTime.UtcNow);
                Tell();
            };
            view.NavigateToString(Panel.Page());
            loaded = true;
        }

        /// <summary>Tells the page what changed since last time.</summary>
        public void Tell()
        {
            mind.Watched = loaded && Visible && WindowState != FormWindowState.Minimized;
            if (!mind.Watched) mind.Room.Watched = false;
            if (mind.Watched) foreach (string call in panel.News(DateTime.Now)) Run("kitty." + call);
        }

        public async void Run(string script)
        {
            try { await web.CoreWebView2.ExecuteScriptAsync(script); }
            catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { }      // it is closing
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            mind.Watched = mind.Room.Watched = false;
            base.OnFormClosed(e);
        }
    }
}

using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TaskbarKitty
{
    // Her window, and what it can see and change here.
    sealed partial class CatWindow
    {
        static readonly string WebFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskbarKitty");
        AppWindow window;
        double nextNews;
        bool AppOpen { get { return window != null; } }

        async void OpenApp() { await OpenWindow(); }

        /// <returns>What went wrong, or null.</returns>
        async Task<string> OpenWindow()
        {
            if (window != null)
            {
                if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
                window.Activate();
                return null;
            }
            var opening = window = new AppWindow(new Panel(mind, new Home(this)), mind, Icon);
            opening.FormClosed += (s, e) => { if (window == opening) window = null; };
            opening.Show();
            opening.Activate();
            try { await opening.Fill(WebFolder); return null; }
            catch (Exception e)
            {
                // Windows 11 has the web view, but it can be missing, broken or forbidden in any way at all. She lives on without it.
                bool closed = opening.IsDisposed;           // you closed it before it was there
                opening.Close();
                if (!closed && !IsDisposed) Say("I couldn't open my window. It needs Microsoft Edge WebView2: click here to get it.", "https://developer.microsoft.com/microsoft-edge/webview2/");
                return e.ToString();
            }
        }

        void StartOrStop()
        {
            if (mind.Focus.Running) mind.StopFocus(DateTime.UtcNow);
            else if (mind.Usual == "") BeginInvoke((Action)OpenApp);
            else mind.StartFocus(0, "", DateTime.UtcNow, mind.Usual);
        }

        void Furnish(bool on, bool cardboard)
        {
            Settings.Box = box = cardboard;
            PutBed(on ? bed?.At ?? new Point((int)(brain.X + CatArt.W * scale / 2), (int)brain.Feet - 1) : (Point?)null);
        }

        sealed class Home : IHome
        {
            readonly CatWindow at;
            public Home(CatWindow at) { this.at = at; }

            public string System { get { return "Windows"; } }
            public int Cat { get { return cat; } set { Settings.Cat = cat = value; } }
            public int Hat { get { return hat; } set { Settings.Hat = hat = value; } }
            public int Size { get { return size; } set { Settings.Size = size = value; } }
            public string Name { get { return at.called; } set { Settings.Name = at.called = value; at.tray.Text = at.Title; } }
            public string SecondName { get { return Settings.SecondName; } set { Settings.SecondName = value; if (at.second != null) at.second.called = value; } }
            public DateTime Born { get { return born; } }
            public void LookForCats() { at.LookForCats(); }
            public void OpenCatsFolder() { at.OpenCatsFolder(); }
            public void Feed() { at.Throw(Toss.Fish); }
            public void Show(int find) { at.PutDown(Toss.Gift, find); }

            public bool this[string name]
            {
                get
                {
                    switch (name)
                    {
                        case "SecondCat": return Settings.SecondCat;
                        case "Bed": return bed != null && !box;
                        case "Box": return bed != null && box;
                        case "StayOnTaskbar": return stay;
                        case "Pounce": return pounce;
                        case "Sounds": return sounds;
                        case "BreakReminder": return breaks;
                        case "AutoUpdate": return autoUpdate;
                        case "StartUp": return Settings.StartWithWindows;
                        default: return false;
                    }
                }
                set
                {
                    switch (name)
                    {
                        case "SecondCat": Settings.SecondCat = value; at.Invite(value); break;
                        case "Bed": at.Furnish(value, false); break;
                        case "Box": at.Furnish(value, true); break;
                        case "StayOnTaskbar": Settings.StayOnTaskbar = stay = value; break;
                        case "Pounce": Settings.Pounce = pounce = value; break;
                        case "Sounds": Settings.Sounds = sounds = value; break;
                        case "BreakReminder": Settings.BreakReminder = breaks = value; break;
                        case "AutoUpdate": Settings.AutoUpdate = autoUpdate = value; break;
                        case "StartUp": Settings.StartWithWindows = value; break;
                    }
                }
            }
        }

        // ---- run with --test-app ----

        public async void TestApp()
        {
            string said;
            try { said = await Test(); }
            catch (Exception e) { said = e.ToString(); }
            File.WriteAllText("test-app.txt", said ?? "ok");
            if (said == null) await Task.Delay(8000);           // time for a picture of the screen
            Environment.Exit(said == null ? 0 : 1);
        }

        async Task<string> Test()
        {
            async Task<bool> Until(Func<bool> done) { for (int i = 0; i < 300 && !done(); i++) await Task.Delay(100); return done(); }
            string wrong = await OpenWindow();
            if (wrong != null) return wrong;
            if (!await Until(() => window.Panel.Ready)) return "the page never got ready";
            window.Run(Panel.Visit);
            if (!await Until(() => window.Panel.Said != null)) return "the page doesn't answer";
            if (window.Panel.Said != "visited") return window.Panel.Said;
            if (!await Until(() => mind.Study.Subjects.Contains("Maths <b>"))) return "the subject didn't arrive";
            await Task.Delay(1000);
            window.Run(Panel.Begin);
            return await Until(() => mind.Focus.Running && mind.Focus.Subject == "Maths <b>") ? null : "it didn't start: " + window.Panel.Said;
        }
    }
}

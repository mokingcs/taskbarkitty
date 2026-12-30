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
        /// <summary>Set by a second start of the exe, which then leaves: it only wants her window. The second cat has none.</summary>
        public System.Threading.EventWaitHandle OpenedAgain;
        double nextNews;
        bool AppOpen { get { return window != null; } }

        // ---- friends' cats, asleep next to the clock while their people study ----

        readonly System.Collections.Generic.List<VisitorWindow> visitors = new System.Collections.Generic.List<VisitorWindow>();

        System.Collections.Generic.List<Friend> pretend;         // for the test

        void Welcome(System.Collections.Generic.List<Box> windows)
        {
            var on = Screen.PrimaryScreen;
            var here = SentAway || FullscreenOn(on.Bounds, windows) ? new System.Collections.Generic.List<Friend>() : pretend ?? mind.Room.Visiting(DateTime.UtcNow);
            while (visitors.Count < here.Count) { var v = new VisitorWindow(); v.Clicked += () => BeginInvoke((Action)OpenFriends); visitors.Add(v); }
            double k = CatArt.Scale(CatArt.VisitorSize(size), Native.Zoom(on.Bounds));
            for (int i = 0; i < visitors.Count; i++)
            {
                if (i >= here.Count) { visitors[i].Hide(); continue; }
                visitors[i].Say(here[i].Name + (here[i].Subject == "" ? " is studying" : " is studying " + here[i].Subject));
                visitors[i].Draw(art.Render(here[i], i, clock.Elapsed.TotalSeconds, k), k, on.Bounds.Right - (CatArt.W / 2 + CatArt.Spot(here, i)) * k, Native.TaskbarTop(on));
                visitors[i].Visible = true;
            }
        }

        async void OpenFriends() { await OpenWindow("friends"); }

        /// <summary>The first time she is here, her window opens by itself to say hello.</summary>
        public void Meet() { if (mind.New) OpenApp(); }

        async void OpenApp() { await OpenWindow(); }

        /// <returns>What went wrong, or null.</returns>
        async Task<string> OpenWindow(string view = null)
        {
            if (window != null)
            {
                if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
                window.Activate();
                if (view != null) window.Panel.Show(view);
                return null;
            }
            var panel = new Panel(mind, new Home(this));
            if (view != null) panel.Show(view);
            var opening = window = new AppWindow(panel, mind, Icon);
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

        /// <summary>What you can do with her without a mouse. Everything lands next to her.</summary>
        void Play(string game)
        {
            var desk = SystemInformation.VirtualScreen;
            switch (game)
            {
                case "pet": brain.Pet(); break;
                case "treat": PutDown(Toss.Treat, -1); break;
                case "yarn": PutDown(Toss.Yarn, -1); mind.Did(Deed.Played); break;
                case "mouse": PutDown(Toss.Mouse, -1); mind.Did(Deed.Played); break;
                case "walk": brain.Stroll(desk.Left + desk.Width * (brain.X > desk.Left + desk.Width / 2.0 ? 0.15 : 0.75)); break;
                case "meow": brain.Meow(); break;
                case "nap": brain.Nap(true, scale); break;
            }
        }

        void Save(string name, string text)
        {
            using (var ask = new SaveFileDialog { FileName = name, Filter = "Spreadsheet (*.csv)|*.csv", DefaultExt = "csv" })
            {
                if (ask.ShowDialog(window) != DialogResult.OK) return;
                try { File.WriteAllText(ask.FileName, text, new System.Text.UTF8Encoding(true)); }      // Excel needs the mark at the start to see the accents
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("I couldn't save that. " + e.Message); }
            }
        }

        void SavePicture(string name, byte[] png)
        {
            using (var ask = new SaveFileDialog { FileName = name, Filter = "Picture (*.png)|*.png", DefaultExt = "png" })
            {
                if (ask.ShowDialog(window) != DialogResult.OK) return;
                try { File.WriteAllBytes(ask.FileName, png); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("I couldn't save that. " + e.Message); }
            }
        }

        static bool CopyPicture(byte[] png)
        {
            try
            {
                using (var bytes = new MemoryStream(png))
                using (var picture = new Bitmap(bytes))
                using (var plain = new MemoryStream(png))
                {
                    var data = new DataObject();
                    data.SetData("PNG", false, plain);              // some programs take only this one, others only a bitmap
                    data.SetImage(picture);
                    Clipboard.SetDataObject(data, true, 5, 100);
                }
                return true;
            }
            catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException || e is ArgumentException) { return false; }
        }

        // ---- the keys that work in any program ----

        Shortcut keys;
        const int KeysId = 1;

        /// <summary>The ones you chose, when she starts.</summary>
        void TakeKeys()
        {
            var kept = Shortcut.Read(Settings.Get("Shortcut"), false);
            if (kept != null && !Register(kept)) Say("Another program uses " + kept.Title(false) + ". Choose other keys under Settings.");
        }

        bool Register(Shortcut wanted)
        {
            const int norepeat = 0x4000;
            int held = ((wanted.Held & Shortcut.Alt) != 0 ? 1 : 0) | ((wanted.Held & Shortcut.Ctrl) != 0 ? 2 : 0) | ((wanted.Held & Shortcut.Shift) != 0 ? 4 : 0);
            if (!Native.RegisterHotKey(Handle, KeysId, held | norepeat, wanted.Key)) return false;
            keys = wanted;
            return true;
        }

        string UseKeys(Shortcut wanted)
        {
            var was = keys;
            if (was != null) { Native.UnregisterHotKey(Handle, KeysId); keys = null; }
            if (wanted != null && !Register(wanted))
            {
                if (was != null) Register(was);
                return "Another program already uses " + wanted.Title(false) + ". Choose other keys.";
            }
            Settings.Set("Shortcut", wanted?.Kept ?? "");
            return null;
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

            string IHome.System { get { return "Windows"; } }
            public int Cat { get { return cat; } set { Settings.Cat = cat = value; cat2 = Settings.SecondLook; } }
            public int SecondLook { get { return cat2; } set { Settings.SecondLook = cat2 = value; } }
            public int Hat { get { return hat; } set { Settings.Hat = hat = value; hat2 = Settings.SecondHat; } }
            public int SecondHat { get { return hat2; } set { Settings.SecondHat = hat2 = value; } }
            public int Size { get { return size; } set { Settings.Size = size = value; } }
            public string Name { get { return at.called; } set { Settings.Name = at.called = value; at.tray.Text = at.Title; } }
            public string SecondName { get { return Settings.SecondName; } set { Settings.SecondName = value; if (at.second != null) at.second.called = value; } }
            public DateTime Born { get { return born; } }
            public void LookForCats() { at.LookForCats(); }
            public void OpenCatsFolder() { at.OpenCatsFolder(); }
            public void CheckForUpdate() { if (!at.checking) at.askedForUpdate = true; }
            public void Feed() { at.Throw(Toss.Fish); }
            public void Show(int find) { at.PutDown(Toss.Gift, find); }
            public void Play(string game) { at.Play(game); }
            public bool DecimalComma { get { return System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator == ","; } }
            // Not from inside the page's own message: it would wait for the answer.
            public void SavePicture(string name, byte[] png) { at.BeginInvoke((Action)(() => at.SavePicture(name, png))); }
            public bool CopyPicture(byte[] png) { return CatWindow.CopyPicture(png); }
            public void Save(string name, string text) { at.BeginInvoke((Action)(() => at.Save(name, text))); }
            public Shortcut Keys { get { return at.keys; } }
            public string UseKeys(Shortcut keys) { return at.UseKeys(keys); }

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
                        case "Calm": return calm;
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
                        case "Calm": Settings.Calm = calm = value; break;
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
            var some = Shortcut.Read("7,F9,120", false);
            wrong = UseKeys(some);
            if (wrong != null) return wrong;
            Native.PostMessage(Handle, Native.WM_HOTKEY, (IntPtr)KeysId, IntPtr.Zero);
            mind.Study.AddSubject("Keys");
            if (!await Until(() => mind.Focus.Running && mind.Focus.Subject == "Keys")) return "the shortcut didn't start the timer";
            mind.StopFocus(DateTime.UtcNow); UseKeys(null); mind.Study.RemoveSubject("Keys");
            // A machine without speakers plays nothing, and that must do no harm either.
            for (int kind = 1; kind < Ambience.Kinds.Length; kind++) { StudySound.Tick(kind, 1, false); await Task.Delay(300); StudySound.Tick(kind, 1, true); }
            StudySound.Tick(0, 1, false);
            if (StudySound.Playing) return "the rain didn't stop";
            window.Close();
            if (AppOpen) return "the window didn't close";
            using (System.Diagnostics.Process.Start(Application.ExecutablePath, "--test-app")) { }
            if (!await Until(() => window != null)) return "starting her again didn't open the window";
            if (!await Until(() => window != null && window.Panel.Ready)) return "the page never got ready again";
            window.Run(Panel.Visit);
            if (!await Until(() => window.Panel.Said != null)) return "the page doesn't answer";
            if (window.Panel.Said != "visited") return window.Panel.Said;
            if (!await Until(() => mind.Study.Subjects.Contains("Maths <b>"))) return "the subject didn't arrive";
            await Task.Delay(1000);
            window.Run(Panel.Begin);
            if (!await Until(() => mind.Focus.Running && mind.Focus.Subject == "Maths <b>")) return "it didn't start: " + window.Panel.Said;
            pretend = new System.Collections.Generic.List<Friend>();
            foreach (string look in new[] { "Ginger", "Grey", "Black", "Cream" }) pretend.Add(new Friend { Login = "sam", Look = look, Hat = pretend.Count, Subject = "Maths" });
            var bar = Native.TaskbarTop(Screen.PrimaryScreen);
            if (!await Until(() => visitors.Count == 4 && visitors.TrueForAll(v => v.Visible))) return "nobody came to visit";
            foreach (var v in visitors) if (v.Bounds.Bottom != bar || v.Bounds.Right > Screen.PrimaryScreen.Bounds.Right) return "a visitor is at " + v.Bounds + ", and the taskbar at " + bar;
            OpenFriends();
            return await Until(() => mind.Room.Watched) ? null : "the page with friends didn't open";
        }
    }
}

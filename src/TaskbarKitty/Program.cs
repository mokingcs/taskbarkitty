using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace TaskbarKitty
{
    static class Program
    {
        /// <summary>Run with --test-app: opens her window, clicks through it, and says how that went in test-app.txt. Leaves what is yours alone.</summary>
        public static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "--test-app") > 0;

        [STAThread]
        static void Main()
        {
            WebParts.Register();
            bool restart = false;
            using (var only = new Mutex(true, Testing ? "TaskbarKitty.Test" : "TaskbarKitty.OnlyOneCat", out bool first))
            using (var again = new EventWaitHandle(false, EventResetMode.AutoReset, Testing ? "TaskbarKitty.Test.Open" : "TaskbarKitty.Open"))
            {
                if (!first)
                {
                    Native.AllowSetForegroundWindow(-1);        // you started this one, so only it can let the other come to the front
                    again.Set();
                    return;
                }
                bool updated = File.Exists(Application.ExecutablePath + ".old");       // the updater leaves the previous exe behind
                Updater.CleanUp(Application.ExecutablePath);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var cat = new CatWindow())
                {
                    cat.OpenedAgain = again;
                    cat.Show();
                    if (updated) cat.TellWhatsNew();
                    if (Testing) cat.TestApp(); else cat.Meet();
                    Application.Run(cat);
                    restart = cat.Restart;
                }
                GC.KeepAlive(only);
            }
            if (restart) Process.Start(Application.ExecutablePath);      // only now is she "the only cat" again
        }
    }
}

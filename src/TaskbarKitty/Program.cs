using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace TaskbarKitty
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool restart = false;
            using (var only = new Mutex(true, "TaskbarKitty.OnlyOneCat", out bool first))
            {
                if (!first) return;
                bool updated = File.Exists(Application.ExecutablePath + ".old");       // the updater leaves the previous exe behind
                Updater.CleanUp(Application.ExecutablePath);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var cat = new CatWindow())
                {
                    cat.Show();
                    if (updated) cat.TellWhatsNew();
                    Application.Run(cat);
                    restart = cat.Restart;
                }
                GC.KeepAlive(only);
            }
            if (restart) Process.Start(Application.ExecutablePath);      // only now is she "the only cat" again
        }
    }
}

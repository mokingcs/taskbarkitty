using System;
using System.Threading;
using System.Windows.Forms;

namespace TaskbarKitty
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            using (var only = new Mutex(true, "TaskbarKitty.OnlyOneCat", out bool first))
            {
                if (!first) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var cat = new CatWindow())
                {
                    cat.Show();
                    Application.Run(cat);
                }
                GC.KeepAlive(only);
            }
        }
    }
}

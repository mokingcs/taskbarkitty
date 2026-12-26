using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace TaskbarKitty
{
    /// <summary>The ball of yarn on screen. Clicks go straight through it.</summary>
    sealed class ToyWindow : Form
    {
        public ToyWindow()
        {
            Text = "Taskbar Kitty yarn";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                const int clickThrough = 0x20;
                var p = base.CreateParams;
                p.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | clickThrough;
                return p;
            }
        }

        public void Draw(Yarn yarn, int scale)
        {
            int d = 12 * scale;
            using (var bmp = new Bitmap(d, d, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                using (var wool = new SolidBrush(Color.FromArgb(197, 64, 60)))
                using (var strand = new Pen(Color.FromArgb(240, 140, 130), Math.Max(1, scale / 2f)))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillEllipse(wool, 0, 0, d - 1, d - 1);
                    g.TranslateTransform(d / 2f, d / 2f);
                    g.RotateTransform((float)(yarn.X / scale * 9 % 360));          // it rolls as it goes
                    for (int i = -1; i <= 1; i++) g.DrawBezier(strand, -d * .4f, i * d * .2f, -d * .1f, i * d * .2f - d * .3f, d * .1f, i * d * .2f - d * .3f, d * .4f, i * d * .2f);
                }
                Native.Paint(Handle, bmp, (int)yarn.X - d / 2, (int)yarn.Y - d);
            }
        }
    }
}

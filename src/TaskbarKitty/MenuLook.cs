using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarKitty
{
    /// <summary>A flat, roomy menu in the colours Windows is set to, light or dark.</summary>
    sealed class MenuLook : ToolStripRenderer
    {
        static readonly Font Face = new Font("Segoe UI", 9.75f);
        readonly Color back, text, faint, hover, line, accent;

        MenuLook(bool dark)
        {
            back = dark ? Color.FromArgb(43, 43, 43) : Color.FromArgb(249, 249, 249);
            text = dark ? Color.White : Color.FromArgb(27, 27, 27);
            faint = dark ? Color.FromArgb(170, 170, 170) : Color.FromArgb(100, 100, 100);
            hover = dark ? Color.FromArgb(61, 61, 61) : Color.FromArgb(234, 234, 234);
            line = dark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(222, 222, 222);
            accent = dark ? Color.FromArgb(240, 150, 140) : Color.FromArgb(190, 60, 56);       // the red of her basket
        }

        /// <summary>Dresses a menu and everything that opens from it. Called each time, as the theme may have changed.</summary>
        public static void Apply(ContextMenuStrip menu)
        {
            // Somebody who needs high contrast has chosen colours already.
            var look = SystemInformation.HighContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() : new MenuLook(Dark());
            Dress(menu, look, false);
        }

        internal static bool Dark()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k?.GetValue("AppsUseLightTheme") is int light && light == 0;
        }

        static void Dress(ToolStripDropDownMenu menu, ToolStripRenderer look, bool ticks)
        {
            menu.Renderer = look;
            menu.Font = Face;
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = ticks;
            menu.Padding = new Padding(4, 5, 4, 5);
            if (menu.IsHandleCreated) Native.RoundCorners(menu.Handle);
            menu.HandleCreated -= Round;
            menu.HandleCreated += Round;
            foreach (ToolStripItem item in menu.Items)
            {
                item.Padding = item is ToolStripSeparator ? new Padding(0, 2, 0, 2) : new Padding(4, 5, 4, 5);
                if (item is ToolStripMenuItem m && m.HasDropDownItems)
                {
                    bool any = false;
                    foreach (ToolStripItem i in m.DropDownItems) any |= Equals(i.Tag, "tick");
                    Dress((ToolStripDropDownMenu)m.DropDown, look, any);
                }
            }
        }

        static void Round(object sender, EventArgs e) { Native.RoundCorners(((Control)sender).Handle); }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(back); }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(line)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected && !(e.Item is ToolStripMenuItem m && m.DropDown.Visible)) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(2, 1, e.Item.Width - 5, e.Item.Height - 3);
            const int d = 8;
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(hover))
            {
                path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? text : faint;
            e.TextRectangle = new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height - 1);     // level with the ticks and arrows
            e.TextFormat |= TextFormatFlags.VerticalCenter;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = e.ArrowRectangle.Height / 9f, x = e.ArrowRectangle.Left + e.ArrowRectangle.Width / 2f, y = e.ArrowRectangle.Top + e.ArrowRectangle.Height / 2f;
            using (var pen = new Pen(faint, Math.Max(1.3f, s * .45f))) g.DrawLines(pen, new[] { new PointF(x - s * .6f, y - s * 1.3f), new PointF(x + s * .7f, y), new PointF(x - s * .6f, y + s * 1.3f) });
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = e.Item.Height / 28f, x = e.ImageRectangle.Left + e.ImageRectangle.Width / 2f, y = e.Item.Height / 2f;
            using (var pen = new Pen(accent, 2 * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(x - 5 * s, y), new PointF(x - 1.5f * s, y + 3.8f * s), new PointF(x + 5 * s, y - 3.8f * s) });
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(line)) e.Graphics.DrawLine(pen, 8, e.Item.Height / 2, e.Item.Width - 9, e.Item.Height / 2);
        }
    }
}

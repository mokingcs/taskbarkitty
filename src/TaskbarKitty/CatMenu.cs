using System;
using System.Drawing;
using System.Windows.Forms;

namespace TaskbarKitty
{
    // Her right-click menu. What you do with her is at the top, everything you set once is a level down.
    sealed partial class CatWindow
    {
        void BuildMenu()
        {
            var owner = first ?? this;

            var pet = Add(menu.Items, "Pet her", brain.Pet);
            menu.Opening += (s, e) => pet.Text = "Pet " + (called == "" ? "her" : called.Replace("&", "&&"));
            Add(menu.Items, "Give a treat", () => owner.Throw(true));

            var play = Group(menu.Items, "Play");
            Add(play, "Throw yarn", () => owner.Throw(false));
            Add(play, "Laser pointer", owner.StartLaser);
            Add(play, "Go for a walk", () =>
            {
                // Towards the far end of the whole desktop, across every screen on the way.
                var desk = SystemInformation.VirtualScreen;
                double middle = desk.Left + desk.Width / 2.0;
                brain.WalkTo(desk.Left + desk.Width * (brain.X > middle ? 0.15 : 0.75));
            });
            Add(play, "Meow", () => brain.Meow());

            var nap = Group(menu.Items, "Nap");
            Add(nap, "Short nap", () => brain.Nap(false, scale));
            Add(nap, "Long nap", () => brain.Nap(true, scale));

            menu.Items.Add(new ToolStripSeparator());

            var looks = Group(menu.Items, "Looks");
            AddCats(looks);
            Choices(looks, "Hat", new[] { "By season", "No hat", "Winter", "Summer", "Autumn", "Witch", "Party" }, () => hat, i => Settings.Hat = hat = i);
            Choices(looks, "Size", new[] { "Small", "Normal", "Big" }, () => size, i => Settings.Size = size = i);
            looks.Add(new ToolStripSeparator());
            Add(looks, "Name her...", Rename);

            var settings = new ToolStripMenuItem("Settings");
            menu.Items.Add(settings);
            var set = settings.DropDownItems;
            Toggle(set, "Second cat", () => Settings.SecondCat, on =>
            {
                Settings.SecondCat = on;
                // Not from inside the click: sending her home closes the menu that was clicked.
                owner.BeginInvoke((Action)(() => owner.Invite(on)));
            });
            Toggle(set, "Bed", () => bed != null, on => PutBed(on ? new Point((int)brain.X + CatArt.W * scale / 2, (int)brain.Feet - 1) : (Point?)null));
            set.Add(new ToolStripSeparator());
            Toggle(set, "Stay on the taskbar", () => stay, on => Settings.StayOnTaskbar = stay = on);
            Toggle(set, "Pounce on the mouse", () => pounce, on => Settings.Pounce = pounce = on);
            Toggle(set, "Sounds", () => sounds, on => Settings.Sounds = sounds = on);
            Toggle(set, "Break reminder", () => breaks, on => Settings.BreakReminder = breaks = on);
            set.Add(new ToolStripSeparator());
            Toggle(set, "Update automatically", () => autoUpdate, on => Settings.AutoUpdate = autoUpdate = on);
            Toggle(set, "Start with Windows", () => Settings.StartWithWindows, on => Settings.StartWithWindows = on);
            // Several can be ticked in one go.
            settings.DropDown.Closing += (s, e) => e.Cancel = e.CloseReason == ToolStripDropDownCloseReason.ItemClicked;
            menu.Closing += (s, e) => e.Cancel = e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && settings.DropDown.Visible;

            menu.Items.Add(new ToolStripSeparator());

            var away = new ToolStripMenuItem("Hide");
            menu.Items.Add(away);
            Add(away.DropDownItems, "For an hour", () => HideUntil(DateTime.Now.AddHours(1)));
            // "Tomorrow" is six in the morning, so that a late night doesn't end it at once.
            Add(away.DropDownItems, "Until tomorrow", () => HideUntil(DateTime.Now.AddHours(-6).Date.AddHours(30)));
            var back = Add(menu.Items, "Come back", () => HideUntil(DateTime.MinValue));
            menu.Opening += (s, e) => { away.Visible = !SentAway; back.Visible = SentAway; };
            Add(menu.Items, "Quit", owner.Close);

            menu.Opening += (s, e) => MenuLook.Apply(menu);         // last, when everything is in it
        }

        static ToolStripItem Add(ToolStripItemCollection to, string title, Action click) { return to.Add(title, null, (s, e) => click()); }

        static ToolStripItemCollection Group(ToolStripItemCollection to, string title)
        {
            var item = new ToolStripMenuItem(title);
            to.Add(item);
            return item.DropDownItems;
        }

        void AddCats(ToolStripItemCollection to)
        {
            var cats = Group(to, "Cat");
            menu.Opening += (s, e) =>
            {
                (first ?? this).LookForCats();
                while (cats.Count > 0) cats[0].Dispose();
                for (int i = 0; i < CatArt.Cats.Length; i++)
                {
                    int n = i;
                    cats.Add(new ToolStripMenuItem(CatArt.Cats[i].Replace("&", "&&"), null, (s2, e2) => Settings.Cat = cat = n) { Checked = i == cat, Tag = "tick" });
                }
                cats.Add(new ToolStripSeparator());
                Add(cats, "Open cats folder", (first ?? this).OpenCatsFolder);
            };
        }

        void Toggle(ToolStripItemCollection to, string title, Func<bool> get, Action<bool> set)
        {
            var item = new ToolStripMenuItem(title) { Tag = "tick" };
            item.Click += (s, e) => { bool on = !get(); set(on); item.Checked = on; };
            to.Add(item);
            menu.Opening += (s, e) => item.Checked = get();
        }

        static void Choices(ToolStripItemCollection to, string title, string[] names, Func<int> get, Action<int> set)
        {
            var parent = new ToolStripMenuItem(title);
            to.Add(parent);
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                parent.DropDownItems.Add(new ToolStripMenuItem(names[i], null, (s, e) => set(n)) { Tag = "tick" });
            }
            parent.DropDownOpening += (s, e) =>
            {
                for (int i = 0; i < names.Length; i++) ((ToolStripMenuItem)parent.DropDownItems[i]).Checked = i == get();
            };
        }
    }
}

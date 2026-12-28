using System;
using System.Drawing;
using System.Linq;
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
            var question = Add(menu.Items, "", owner.Reply);
            Add(menu.Items, "Give a treat", () => owner.Throw(Toss.Treat));
            var golden = Add(menu.Items, "Give a golden fish", () => owner.Throw(Toss.Fish));
            menu.Opening += (s, e) =>
            {
                question.Available = mind.Question != null;
                question.Text = (mind.Question ?? "").Replace("&", "&&");
                golden.Available = mind.Study.Fish > 0;
                golden.Text = "Give a golden fish (" + mind.Study.Fish + ")";
            };

            var play = Group(menu.Items, "Play");
            Add(play, "Throw yarn", () => owner.Throw(Toss.Yarn));
            Add(play, "Wind-up mouse", () => owner.Throw(Toss.Mouse));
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

            Refill(Group(menu.Items, "Focus"), focus =>
            {
                var now = DateTime.UtcNow;
                if (mind.Focus.Running)
                {
                    if (mind.Focus.Goal != "") Note(focus, Study.Short(mind.Focus.Goal));
                    Add(focus, "Stop (" + (mind.Focus.Open ? mind.Focus.MinutesDone(now) + " min so far)" : mind.Focus.MinutesLeft(now) + " min left)"), () => mind.StopFocus(DateTime.UtcNow));
                }
                else
                {
                    if (mind.Focus.OnBreak) Add(focus, "End the break (" + mind.Focus.MinutesLeft(now) + " min left)", mind.Focus.EndRest);
                    foreach (int m in new[] { 25, 50 }) Add(focus, m + " minutes...", () => owner.AskFocus(m));
                    Add(focus, "Another time...", () => owner.AskFocus(-1));
                    Add(focus, "Until I stop...", () => owner.AskFocus(0));
                }
                focus.Add(new ToolStripSeparator());
                var week = Group(focus, "Plan for the week");
                foreach (int d in new[] { 0, 2, 3, 4, 5, 6, 7 }) week.Add(new ToolStripMenuItem(d == 0 ? "No plan" : "Study on " + d + " days", null, (s, e) => mind.Study.Target = d) { Checked = d == mind.Study.Target, Tag = "tick" });
            });
            Refill(Group(menu.Items, "Remind me"), remind =>
            {
                foreach (int m in new[] { 5, 10, 20, 30, 60, 120 }) Add(remind, m < 60 ? "In " + m + " minutes..." : m == 60 ? "In an hour..." : "In " + m / 60 + " hours...", () => owner.AskReminder(m));
                if (mind.Reminders.Waiting.Count > 0) remind.Add(new ToolStripSeparator());
                foreach (var item in mind.Reminders.Waiting) Add(remind, Companion.Title(item).Replace("&", "&&"), () => mind.Reminders.Remove(item));
            });

            menu.Items.Add(new ToolStripSeparator());

            var looks = Group(menu.Items, "Looks");
            AddCats(looks);
            Refill(Group(looks, "Hat"), hats =>
            {
                for (int i = 0; i < mind.Hats.Length; i++) { int n = i; hats.Add(new ToolStripMenuItem(mind.Hats[i], null, (s, e) => Settings.Hat = hat = n) { Checked = i == hat, Tag = "tick" }); }
            });
            Choices(looks, "Size", new[] { "Small", "Normal", "Big" }, () => size, i => Settings.Size = size = i);
            looks.Add(new ToolStripSeparator());
            var weather = Add(looks, "Dress for the weather...", owner.AskPlace);
            menu.Opening += (s, e) => weather.Text = mind.Weather.Place == "" ? "Dress for the weather..." : "Weather in " + mind.Weather.Place.Replace("&", "&&") + "...";
            Add(looks, "Name her...", Rename);
            Refill(Group(menu.Items, "Diary"), diary =>
            {
                foreach (string line in mind.Diary.Lines(DateTime.Now, born)) Note(diary, line);
                var studied = mind.Study.Lines(DateTime.Now);
                if (studied.Length > 0) diary.Add(new ToolStripSeparator());
                foreach (string line in studied) Note(diary, line);
            });
            Refill(Group(menu.Items, "Her finds"), finds =>
            {
                var counts = mind.Collection.Counts;
                Note(finds, counts.Count(n => n > 0) + " of " + counts.Length + (counts.Sum() == 0 ? ". She looks for them while you focus." : ""));
                finds.Add(new ToolStripSeparator());
                for (int i = 0; i < counts.Length; i++)
                {
                    int n = i;
                    if (counts[i] == 0) Note(finds, "???"); else Add(finds, Collection.Line(i, counts[i]), () => owner.PutDown(Toss.Gift, n));
                }
            });

            var settings = new ToolStripMenuItem("Settings");
            menu.Items.Add(settings);
            var set = settings.DropDownItems;
            Toggle(set, "Second cat", () => Settings.SecondCat, on =>
            {
                Settings.SecondCat = on;
                // Not from inside the click: sending her home closes the menu that was clicked.
                owner.BeginInvoke((Action)(() => owner.Invite(on)));
            });
            Action<bool, bool> furnish = (on, cardboard) =>
            {
                Settings.Box = box = cardboard;
                PutBed(on ? bed?.At ?? new Point((int)brain.X + CatArt.W * scale / 2, (int)brain.Feet - 1) : (Point?)null);
            };
            var basket = Toggle(set, "Bed", () => bed != null && !box, on => furnish(on, false));
            var carton = Toggle(set, "Cardboard box", () => bed != null && box, on => furnish(on, true));
            basket.Click += (s, e) => carton.Checked = false;       // there is room for one of them
            carton.Click += (s, e) => basket.Checked = false;
            set.Add(new ToolStripSeparator());
            Toggle(set, "Stay on the taskbar", () => stay, on => Settings.StayOnTaskbar = stay = on);
            Toggle(set, "Pounce on the mouse", () => pounce, on => Settings.Pounce = pounce = on);
            Toggle(set, "Paw along when I type", () => mind.Paws, on => mind.Paws = on);
            Toggle(set, "Sounds", () => sounds, on => Settings.Sounds = sounds = on);
            Toggle(set, "Break reminder", () => breaks, on => Settings.BreakReminder = breaks = on);
            var quiet = Group(set, "Quiet times");
            for (int i = 0; i < 3; i++)
            {
                var kind = (QuietTimes.Kind)i;
                Toggle(quiet, new[] { "Off", "Make no sound", "Hide" }[i], () => mind.Quiet.Mode == kind, on => mind.Quiet.Mode = kind, true);
            }
            quiet.Add(new ToolStripSeparator());
            var hours = Enumerable.Range(0, 24).Select(h => h.ToString("00") + ":00").ToArray();
            Choices(quiet, "From", hours, () => mind.Quiet.From, i => mind.Quiet.From = i);
            Choices(quiet, "Until", hours, () => mind.Quiet.Until, i => mind.Quiet.Until = i);
            Toggle(quiet, "Only on weekdays", () => mind.Quiet.Weekdays, on => mind.Quiet.Weekdays = on);
            set.Add(new ToolStripSeparator());
            var sync = Add(set, "Sync between PCs...", owner.AskServer);
            menu.Opening += (s, e) => sync.Text = mind.Sync.Address == "" ? "Sync between PCs..." : mind.Sync.Status + "...";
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

        /// <summary>A line of text, not something to choose.</summary>
        static void Note(ToolStripItemCollection to, string text) { to.Add(new ToolStripMenuItem(text.Replace("&", "&&")) { Enabled = false }); }

        static ToolStripItemCollection Group(ToolStripItemCollection to, string title)
        {
            var item = new ToolStripMenuItem(title);
            to.Add(item);
            return item.DropDownItems;
        }

        /// <summary>Fills a group anew each time the menu opens, for what changes in between.</summary>
        void Refill(ToolStripItemCollection group, Action<ToolStripItemCollection> fill)
        {
            fill(group);
            menu.Opening += (s, e) => { while (group.Count > 0) group[0].Dispose(); fill(group); };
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

        /// <param name="oneOf">It is one of a few: the others in the group look again when this one is chosen.</param>
        ToolStripMenuItem Toggle(ToolStripItemCollection to, string title, Func<bool> get, Action<bool> set, bool oneOf = false)
        {
            var item = new ToolStripMenuItem(title) { Tag = "tick" };
            item.Click += (s, e) => { set(!get()); item.Checked = get(); };
            to.Add(item);
            menu.Opening += (s, e) => item.Checked = get();
            if (oneOf) ((ToolStripMenuItem)item.OwnerItem).DropDownOpening += (s, e) => item.Checked = get();
            return item;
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

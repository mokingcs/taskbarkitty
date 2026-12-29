using System;
using System.Windows.Forms;

namespace TaskbarKitty
{
    // Her right-click menu. Only what you do often: everything else is in her window.
    sealed partial class CatWindow
    {
        void BuildMenu()
        {
            var owner = first ?? this;

            var question = Add(menu.Items, "", owner.Reply);
            var study = Add(menu.Items, "", owner.StartOrStop);
            var rest = Add(menu.Items, "", mind.EndBreak);
            Add(menu.Items, "Open Taskbar Kitty", () => owner.BeginInvoke((Action)owner.OpenApp));
            menu.Items.Add(new ToolStripSeparator());
            Add(menu.Items, "Give a treat", () => owner.Throw(Toss.Treat));
            var golden = Add(menu.Items, "Give a golden fish", () => owner.Throw(Toss.Fish));
            menu.Opening += (s, e) =>
            {
                question.Available = mind.Question != null;
                question.Text = (mind.Question ?? "").Replace("&", "&&");
                study.Text = mind.StudyTitle(DateTime.UtcNow).Replace("&", "&&");
                rest.Available = mind.Focus.OnBreak;
                if (mind.Focus.OnBreak) rest.Text = (mind.Focus.More ? "Start the next round (" : "End the break (") + mind.Focus.MinutesLeft(DateTime.UtcNow) + " min left)";
                golden.Available = mind.Study.Fish > 0;
                golden.Text = "Give a golden fish (" + mind.Study.Fish + ")";
            };

            var play = Group(menu.Items, "Play");
            int games = play.Count;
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
            int wild = play.Count;
            menu.Opening += (s, e) => { for (int i = games; i < wild; i++) play[i].Available = !calm; };
            Add(play, "Meow", () => brain.Meow());
            Add(play, "Short nap", () => brain.Nap(false, scale));
            Add(play, "Long nap", () => brain.Nap(true, scale));

            Refill(Group(menu.Items, "Remind me"), remind =>
            {
                foreach (int m in new[] { 5, 10, 20, 30, 60, 120 }) Add(remind, m < 60 ? "In " + m + " minutes..." : m == 60 ? "In an hour..." : "In " + m / 60 + " hours...", () => owner.AskReminder(m));
                if (mind.Reminders.Waiting.Count > 0) remind.Add(new ToolStripSeparator());
                foreach (var item in mind.Reminders.Waiting) Add(remind, Companion.Title(item).Replace("&", "&&"), () => mind.Reminders.Remove(item));
            });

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

        /// <summary>Fills a group anew each time the menu opens, for what changes in between.</summary>
        void Refill(ToolStripItemCollection group, Action<ToolStripItemCollection> fill)
        {
            fill(group);
            menu.Opening += (s, e) => { while (group.Count > 0) group[0].Dispose(); fill(group); };
        }
    }
}

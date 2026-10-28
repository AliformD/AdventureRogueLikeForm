using System;
using System.IO;
using System.Windows.Forms;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// A developer check for "something is drawn over a button". When the environment variable
    /// ARL_LAYOUT_AUDIT is 1, every screen that is shown is checked, and each control that
    /// sits on top of a button's area is written to layout_audit.txt next to the game.
    /// Off by default, so players never see it.
    /// </summary>
    internal static class LayoutAudit
    {
        public static readonly bool Enabled = Environment.GetEnvironmentVariable("ARL_LAYOUT_AUDIT") == "1";
        private static readonly string Path_ = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "layout_audit.txt");

        /// <summary>Checks <paramref name="screen"/> a moment later, so lists and cards are filled in first.</summary>
        public static void CheckSoon(Control screen, string name)
        {
            if (!Enabled) return;
            var t = new System.Windows.Forms.Timer { Interval = 700 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); Check(screen, name); };
            t.Start();
        }

        public static void Check(Control screen, string name)
        {
            if (!Enabled) return;
            int found = 0;
            foreach (Control c in screen.Controls)
                if (c is Label l && l.Text.Length > 3) { name = l.Text.Trim(); break; }   // the screen's title
            Walk(screen, name, ref found);
            File.AppendAllText(Path_, $"[{DateTime.Now:HH:mm:ss}] {name}: {found} overlap(s)\r\n");
        }

        private static void Walk(Control parent, string name, ref int found)
        {
            var kids = parent.Controls;
            for (int i = 0; i < kids.Count; i++)
            {
                var button = kids[i];
                if (button is Button && button.Visible)
                {
                    // Controls with a lower index sit on top of this button.
                    for (int j = 0; j < i; j++)
                    {
                        var over = kids[j];
                        if (!over.Visible || over.Dock != DockStyle.None) continue;
                        if (!over.Bounds.IntersectsWith(button.Bounds)) continue;
                        found++;
                        File.AppendAllText(Path_,
                            $"  {name}: {over.GetType().Name} '{Short(over)}' {over.Bounds} is on top of button '{Short(button)}' {button.Bounds}\r\n");
                    }
                }
                if (button.HasChildren) Walk(button, name, ref found);
            }
        }

        private static string Short(Control c)
        {
            string t = (c.Text ?? "").Replace("\r", " ").Replace("\n", " ");
            return t.Length > 28 ? t[..28] : t;
        }
    }
}

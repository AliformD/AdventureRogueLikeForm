using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The main game hub, laid out like a WoW game menu and quest log:
    ///   • Left: your hero's unit frame, then the Game Menu window (Stats, Inventory, Save, Settings,
    ///     Main Menu, and the Dev Mode tick box).
    ///   • Right: a painted picture of the current zone with your progress as pips, and the three
    ///     big choices (Adventure, Rest at Camp, Boss Battle) listed like quests.
    /// </summary>
    internal class MainMenuScreen
    {
        public event Action? OnAdventure;
        public event Action? OnRest;
        public event Action? OnBoss;
        public event Action? OnStats;
        public event Action? OnInventory;
        public event Action? OnSave;
        public event Action? OnReturnToStartup;
        public event Action? OnOpenSettings;
        public event Action? OnToggleDevMode;

        private HeroCard _heroCard = null!;
        private ZoneBanner _zone = null!;
        private QuestRow _rowAdventure = null!, _rowRest = null!, _rowBoss = null!;
        private MmoCheckBox _chkDevMode = null!;
        private Label _lblRunInfo = null!;
        private Panel _panel = null!;

        public Panel Build(int screenWidth, int screenHeight)
        {
            DebugLogger.Log();
            _panel = ScreenHelpers.MakeScreenPanel();
            var pnl = _panel;
            const int margin = 40, sideW = 500, gap = 40;

            // ── Left: hero frame and the game menu ─────────────────────────
            _heroCard = new HeroCard { Location = new Point(margin, margin) };
            pnl.Controls.Add(_heroCard);

            int menuY = _heroCard.Bottom + 26;
            var menu = new MmoWindow("Game Menu") { Location = new Point(margin, menuY), Size = new Size(sideW, screenHeight - menuY - margin) };
            pnl.Controls.Add(menu);

            int bx = 40, bw = sideW - 80, bh = 70, y = menu.ContentTop + 16;
            MenuButton(menu, "Character Stats", "chart", bx, y, bw, bh, () => OnStats?.Invoke());
            MenuButton(menu, "Inventory", "bag", bx, y += bh + 16, bw, bh, () => OnInventory?.Invoke());
            MenuButton(menu, "Save Run", "save", bx, y += bh + 40, bw, bh, () => OnSave?.Invoke());
            MenuButton(menu, "Settings", "gear", bx, y += bh + 16, bw, bh, () => OnOpenSettings?.Invoke());
            MenuButton(menu, "Return to Main Menu", "home", bx, y += bh + 40, bw, bh, () => OnReturnToStartup?.Invoke());

            _chkDevMode = new MmoCheckBox
            {
                Text = "Dev Mode",
                Font = UiFonts.Ui(15f),
                Location = new Point((sideW - 170) / 2, y += bh + 32),
                Size = new Size(170, 40),
            };
            _chkDevMode.Click += (s, e) => OnToggleDevMode?.Invoke();
            menu.Controls.Add(_chkDevMode);

            _lblRunInfo = UITheme.MakeLabel("", 30, menu.Height - 110, sideW - 60, 80,
                new Font("Segoe UI", 12f), UITheme.COL_TEXT_DIM, ContentAlignment.BottomCenter);
            menu.Controls.Add(_lblRunInfo);

            // ── Right: the zone and the three big choices ──────────────────
            int zoneX = margin + sideW + gap;
            var zoneWin = new MmoWindow { Location = new Point(zoneX, margin), Size = new Size(screenWidth - zoneX - margin, screenHeight - 2 * margin) };
            pnl.Controls.Add(zoneWin);

            _zone = new ZoneBanner { Location = new Point(4, 4), Size = new Size(zoneWin.Width - 8, 340) };
            zoneWin.Controls.Add(_zone);

            var rowSize = new Size(zoneWin.Width - 80, 160);
            int rowY = _zone.Bottom + 36, rowGap = 24;

            _rowAdventure = new QuestRow("Adventure", "Open the zone map and choose your path to the world boss.", "swords",
                Color.FromArgb(138, 42, 28), Color.FromArgb(255, 176, 74), "Venture Forth", MmoButtonStyle.Red, rowSize)
            { Location = new Point(40, rowY), Highlight = true };
            _rowAdventure.Button.Click += (s, e) => OnAdventure?.Invoke();
            zoneWin.Controls.Add(_rowAdventure);

            _rowRest = new QuestRow("Rest at Camp", "Change spells, spend talent points, trade and craft. Always open.", "fire",
                Color.FromArgb(42, 90, 42), Color.FromArgb(122, 255, 138), "Make Camp", MmoButtonStyle.Red, rowSize)
            { Location = new Point(40, rowY + rowSize.Height + rowGap) };
            _rowRest.Button.Click += (s, e) => OnRest?.Invoke();
            zoneWin.Controls.Add(_rowRest);

            _rowBoss = new QuestRow("Boss Battle", "Walk a whole path on the map to reach the world boss.", "skull",
                Color.FromArgb(90, 26, 58), Color.FromArgb(255, 106, 138), "Challenge", MmoButtonStyle.Slate, rowSize)
            { Location = new Point(40, rowY + 2 * (rowSize.Height + rowGap)) };
            _rowBoss.Button.Click += (s, e) => OnBoss?.Invoke();
            zoneWin.Controls.Add(_rowBoss);

            // ── Event message (loot found, game saved, ...) ────────────────
            int eventY = _rowBoss.Bottom + 12;
            var lblEvent = UITheme.MakeLabel("", 40, eventY, rowSize.Width, zoneWin.Height - eventY - 14,
                new Font("Segoe UI", 15f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            lblEvent.Name = "lblEvent";
            zoneWin.Controls.Add(lblEvent);

            return pnl;
        }

        private static void MenuButton(Control parent, string text, string icon, int x, int y, int w, int h, Action click)
        {
            var btn = new MmoButton
            {
                Text = text,
                IconName = icon,
                Style = MmoButtonStyle.Red,
                Font = UiFonts.Ui(17f),
                Location = new Point(x, y),
                Size = new Size(w, h),
            };
            btn.Click += (s, e) => click();
            parent.Controls.Add(btn);
        }

        public void Refresh(GameRun run, bool debugModeEnabled)
        {
            DebugLogger.Log();
            if (run == null) return;

            _heroCard.SetRun(run);
            _zone.SetRun(run);

            // Camp is always open. The bar shows how close a rest here is to healing you.
            int wins = Math.Min(GameRun.FightsPerCampHeal, run.KillCounter);
            _rowRest.Locked = false;
            _rowRest.Highlight = run.CampHealReady;
            _rowRest.SetProgress(wins / (float)GameRun.FightsPerCampHeal,
                run.CampHealReady ? "Resting here will heal you" : $"{wins} / {GameRun.FightsPerCampHeal} wins until resting here heals you");

            // Same rules as the boss screen: after three world bosses comes the final boss.
            bool final = run.WorldBossesDefeated >= 3;
            int tier = run.WorldBossesDefeated + 1;
            int req = final ? BossRegistry.GetLevelRequirement(BiomeType.Forest, 0)
                            : BossRegistry.GetLevelRequirement(run.CurrentBiome.Type, tier);
            _rowBoss.SetLevel(req, run.Player.Level >= req);
            bool atGate = run.Map?.AtBossGate == true;
            _rowBoss.Highlight = atGate;
            _rowBoss.Description = final
                ? (atGate ? "Face the Void Sovereign, the final boss of this run." : "Walk a whole path on the map to reach the Void Sovereign.")
                : atGate ? $"Challenge the {run.CurrentBiome.Name} world boss ({tier} of 3)."
                         : $"Walk a whole path on the map to reach the {run.CurrentBiome.Name} world boss ({tier} of 3).";

            _chkDevMode.Checked = debugModeEnabled;
            _lblRunInfo.Text = $"Total kills: {run.TotalKills}" + (string.IsNullOrEmpty(run.RunSeed) ? "" : $"\nRun seed: {run.RunSeed}");
        }

        public void ShowEventMessage(string msg)
        {
            DebugLogger.Log();
            var lbl = _panel?.Controls.Find("lblEvent", true).FirstOrDefault() as Label;
            if (lbl != null) lbl.Text = msg;
        }
    }
}

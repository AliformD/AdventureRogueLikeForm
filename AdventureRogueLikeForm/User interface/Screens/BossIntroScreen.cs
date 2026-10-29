using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The boss warning screen before a boss fight, in the Ironforge window style:
    /// which boss waits, the level it needs, and Fight Boss / Back.
    /// </summary>
    internal class BossIntroScreen
    {
        /// <summary>Fired when the player clicks Fight Boss.</summary>
        public event Action? OnStartFight;

        /// <summary>Fired when the player clicks Back.</summary>
        public event Action? OnBack;

        private Label _lblTitle = null!;
        private Label _lblBossInfo = null!;
        private Label _lblLevel = null!;
        private MmoButton _btnBossFight = null!;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            var win = new MmoWindow("Boss Battle") { Location = new Point(460, 200), Size = new Size(1000, 640), Band = Color.FromArgb(200, 70, 60) };
            pnl.Controls.Add(win);

            _lblTitle = UITheme.MakeLabel("", 40, win.ContentTop + 30, 920, 60,
                UiFonts.Title(26f), Color.FromArgb(255, 106, 106), ContentAlignment.MiddleCenter);
            win.Controls.Add(_lblTitle);

            _lblBossInfo = UITheme.MakeLabel("", 60, win.ContentTop + 110, 880, 90,
                new Font("Segoe UI", 15f), UITheme.COL_TEXT, ContentAlignment.TopCenter);
            win.Controls.Add(_lblBossInfo);

            _lblLevel = UITheme.MakeLabel("", 60, win.ContentTop + 220, 880, 80,
                new Font("Segoe UI", 15f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            win.Controls.Add(_lblLevel);

            int by = win.Height - 64 - 50;
            var btnBack = new MmoButton
            {
                Text = "Back",
                IconName = "back",
                Style = MmoButtonStyle.Slate,
                Font = UiFonts.Ui(17f),
                Location = new Point(500 - 20 - 280, by),
                Size = new Size(280, 64),
            };
            btnBack.Click += (s, e) => OnBack?.Invoke();
            win.Controls.Add(btnBack);

            _btnBossFight = new MmoButton
            {
                Text = "Fight Boss",
                IconName = "skull",
                Style = MmoButtonStyle.Red,
                Font = UiFonts.Ui(17f),
                Location = new Point(500 + 20, by),
                Size = new Size(280, 64),
            };
            _btnBossFight.Click += (s, e) => { if (_btnBossFight.Enabled) OnStartFight?.Invoke(); };
            win.Controls.Add(_btnBossFight);

            return pnl;
        }

        public void Show(GameRun run)
        {
            DebugLogger.Log();
            if (run == null) return;

            bool isFinal = run.WorldBossesDefeated >= 3;
            int req;
            if (isFinal)
            {
                req = BossRegistry.GetLevelRequirement(BiomeType.Forest, 0);
                _lblTitle.Text = "The Void Sovereign";
                _lblBossInfo.Text = "The final boss of this run.\nDefeat it to win.";
            }
            else
            {
                var biome = run.CurrentBiome;
                int tier = run.WorldBossesDefeated + 1;
                req = BossRegistry.GetLevelRequirement(biome.Type, tier);
                _lblTitle.Text = string.Join("  or  ", biome.BossPool);
                _lblBossInfo.Text = $"{biome.Name}  ·  World Boss {tier} of 3\nOne of these bosses waits for you, chosen at random.";
            }

            bool ready = run.Player.Level >= req;
            _lblLevel.Text = ready
                ? $"Needs level {req}. You are level {run.Player.Level}. You are ready."
                : $"Needs level {req}. You are level {run.Player.Level}.\nFarm more maps to level up, then come back.";
            _lblLevel.ForeColor = ready ? Color.FromArgb(122, 230, 138) : UITheme.COL_RED_LIGHT;
            _btnBossFight.Enabled = ready;
        }
    }
}

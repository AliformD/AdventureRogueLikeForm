using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// Displays the boss introduction / warning screen before a boss fight.
    /// </summary>
    internal class BossIntroScreen
    {
        /// <summary>Fired when the player clicks Fight Boss.</summary>
        public event Action? OnStartFight;

        /// <summary>Fired when the player clicks Done / Back.</summary>
        public event Action? OnBack;

        private Label _lblBossInfo = null!;
        private Button _btnBossFight = null!;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "💀  BOSS BATTLE", 40);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 88), Size = new Size(1100, 1) };
            pnl.Controls.Add(sep);

            _lblBossInfo = UITheme.MakeLabel("", 0, 140, 1100, 120,
                new Font("Segoe UI", 13f), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(_lblBossInfo);

            _btnBossFight = UITheme.MakeActionButton("⚔  Fight Boss", 430, 320, 240, 52,
                UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
            _btnBossFight.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            _btnBossFight.Click += (s, e) => OnStartFight?.Invoke();
            pnl.Controls.Add(_btnBossFight);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => OnBack?.Invoke();
            footer.Controls.Add(btnDone);

            return pnl;
        }

        public void Show(GameRun run)
        {
            DebugLogger.Log();
            if (run == null) return;

            bool isFinal = run.WorldBossesDefeated >= 3;

            if (isFinal)
            {
                int req = BossRegistry.GetLevelRequirement(BiomeType.Forest, 0);
                _lblBossInfo.Text = $"THE FINAL BOSS\n\n\"The Void Sovereign\"\n\nLevel Requirement: {req}   Your Level: {run.Player.Level}";
                _btnBossFight.Enabled = run.Player.Level >= req;
                _btnBossFight.ForeColor = run.Player.Level >= req ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM;
            }
            else
            {
                var biome = run.CurrentBiome;
                int tier = run.WorldBossesDefeated + 1;
                int req = BossRegistry.GetLevelRequirement(biome.Type, tier);
                string bossNames = string.Join(" / ", biome.BossPool);

                _lblBossInfo.Text = $"Biome: {biome.Name}  |  World Boss {tier} of 3\n\n" +
                                    $"Boss: {bossNames}  (one chosen at random)\n\n" +
                                    $"Level Requirement: {req}   Your Level: {run.Player.Level}";
                _btnBossFight.Enabled = run.Player.Level >= req;
                _btnBossFight.ForeColor = run.Player.Level >= req ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM;
            }
        }
    }
}

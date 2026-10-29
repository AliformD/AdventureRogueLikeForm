using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The Victory screen after a won fight, in the Ironforge window style. The inside is a
    /// <see cref="VictorySheet"/>: rewards, XP bar, a before → after table on a level up, and
    /// a card per dropped item with its gear icon and stats. Continue (or Space) goes back.
    /// </summary>
    internal class PostCombatScreen
    {
        /// <summary>Fired when the player clicks Continue to return to the map or the hub.</summary>
        public event Action? OnContinue;

        private VictorySheet _sheet = null!;
        private RichTextBox _log = null!;
        private MmoButton _btnLog = null!;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            var win = new MmoWindow("Victory") { Location = new Point(140, 56), Size = new Size(1640, 960) };
            pnl.Controls.Add(win);

            _sheet = new VictorySheet { Location = new Point(20, win.ContentTop - 4) };
            win.Controls.Add(_sheet);

            int buttonsY = VictorySheet.ColumnsArea.Bottom + 24;
            var btnContinue = new MmoButton
            {
                Text = "Continue",
                Style = MmoButtonStyle.Red,
                Font = UiFonts.Ui(20f),
                Location = new Point((VictorySheet.DesignW - 360) / 2, buttonsY),
                Size = new Size(360, 72),
            };
            btnContinue.Click += (s, e) => OnContinue?.Invoke();
            _sheet.Controls.Add(btnContinue);

            _btnLog = new MmoButton
            {
                Text = "Show Combat Log",
                Style = MmoButtonStyle.Slate,
                Font = UiFonts.Ui(15f),
                Location = new Point(0, buttonsY + 8),
                Size = new Size(280, 58),
            };
            _btnLog.Click += (s, e) => ToggleLog();
            _sheet.Controls.Add(_btnLog);

            _log = new RichTextBox
            {
                Location = VictorySheet.ColumnsArea.Location,
                Size = VictorySheet.ColumnsArea.Size,
                ReadOnly = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                BackColor = Color.FromArgb(14, 11, 8),
                ForeColor = UITheme.COL_TEXT,
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false,
            };
            _sheet.Controls.Add(_log);

            return pnl;
        }

        private void ToggleLog()
        {
            _log.Visible = !_log.Visible;
            if (_log.Visible) _log.BringToFront();
            _btnLog.Text = _log.Visible ? "Hide Combat Log" : "Show Combat Log";
        }

        public void Show(GameRun run, List<Spell> allSpells, Enemy enemy, LootResult loot, int levelBefore, int levelAfter, string combatLogRtf = "")
        {
            DebugLogger.Log();
            if (levelAfter > levelBefore && AudioManager.IsInitialized)
                AudioManager.Instance.PlayMusic(SoundRole.PlayerLevelUpSong);

            _sheet.SetResult(run.Player, enemy.Name, loot, levelBefore, levelAfter, allSpells);

            _log.Visible = false;
            _btnLog.Text = "Show Combat Log";
            _btnLog.Visible = !string.IsNullOrEmpty(combatLogRtf);
            // The log box was added when the screen was built, so its font is already fixed; setting
            // Rtf now is safe (changing the font of a RichTextBox that holds text crashed Windows).
            try { _log.Rtf = string.IsNullOrEmpty(combatLogRtf) ? "" : combatLogRtf; }
            catch { _log.Text = "(Combat log unavailable)"; }
        }
    }
}

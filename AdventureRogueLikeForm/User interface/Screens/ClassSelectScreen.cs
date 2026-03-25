using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The class selection screen shown at the start of each new run.
    /// Presents two randomly chosen classes and fires OnClassSelected when the player picks one.
    /// </summary>
    internal class ClassSelectScreen
    {
        /// <summary>Fired with the chosen class name when the player clicks a class button.</summary>
        public event Action<string>? OnClassSelected;

        private readonly Random _rng;
        private Button _btnClassA = null!;
        private Button _btnClassB = null!;
        private string _classChoiceA = null!;
        private string _classChoiceB = null!;

        public ClassSelectScreen(Random rng)
        {
            _rng = rng;
        }

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            ScreenHelpers.AddTitle(pnl, "⚔  CHOOSE YOUR CLASS", 15);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 100), Size = new Size(1920, 4) };
            pnl.Controls.Add(sep);

            var lblSub = UITheme.MakeLabel(
                "Two classes have been revealed. Choose wisely — your choice is permanent.",
                1920 - 1600, 125, 1250, 40, new Font("Segoe UI", 18f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(lblSub);

            _btnClassA = ScreenHelpers.MakeClassButton(pnl, 180 - 5, 250, 700, 600, "???", "");
            _btnClassB = ScreenHelpers.MakeClassButton(pnl, 800 + 180 + 5, 250, 700, 600, "???", "");

            _btnClassA.Click += (s, e) => OnClassSelected?.Invoke(_classChoiceA);
            _btnClassB.Click += (s, e) => OnClassSelected?.Invoke(_classChoiceB);

            return pnl;
        }

        /// <summary>Re-rolls the class choices. Call each time the screen is shown.</summary>
        public void RollChoices()
        {
            DebugLogger.Log();
            var choices = GameRun.PickClassChoices(_rng);
            _classChoiceA = choices.Count > 0 ? choices[0] : "Monk";
            _classChoiceB = choices.Count > 1 ? choices[1] : "Warrior";

            _btnClassA.Text = _classChoiceA + "\n\n" + GameRun.ClassDescription(_classChoiceA);
            _btnClassB.Text = _classChoiceB + "\n\n" + GameRun.ClassDescription(_classChoiceB);
        }
    }
}

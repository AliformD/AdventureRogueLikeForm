using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The Create Your Hero screen shown at the start of each new run.
    /// Two randomly chosen classes are shown as cards. The player picks one, types a name
    /// (or rolls a random one with the dice), and presses Begin Adventure.
    /// </summary>
    internal class ClassSelectScreen
    {
        /// <summary>Fired with the chosen class name when the player presses Begin Adventure.</summary>
        public event Action<string>? OnClassSelected;

        /// <summary>Fired when the player presses Back.</summary>
        public event Action? OnBack;

        private const int MaxNameLength = 18;

        // Random hero names for the dice button.
        private static readonly string[] RandomNames =
        {
            "Thrandor", "Aelwyn", "Brakka", "Seraphine", "Durgan", "Lyra", "Korvash", "Elowen", "Garrick", "Mirelle",
            "Torvald", "Isolde", "Raghar", "Sylvana", "Baelor", "Kaida", "Orrin", "Velka", "Hrothgar", "Nymeria",
            "Caelum", "Brenna", "Zul'tar", "Aurelia", "Fenwick", "Talindra", "Grimbold", "Rowan", "Morwen", "Kaelith",
        };

        private readonly Random _rng;
        private ClassCard _cardA = null!, _cardB = null!;
        private TextBox _txtName = null!;

        public ClassSelectScreen(Random rng)
        {
            _rng = rng;
        }

        /// <summary>The name the player typed, or a random one if the box is empty.</summary>
        public string HeroName
        {
            get
            {
                var name = _txtName.Text.Trim();
                return name.Length > 0 ? name : RandomName();
            }
        }

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            var win = new MmoWindow("Create Your Hero") { Location = new Point(80, 40), Size = new Size(1760, 1000) };
            pnl.Controls.Add(win);

            var lblSub = UITheme.MakeLabel("Two classes have answered the call. Choose one and give your hero a name.",
                40, 84, win.Width - 80, 40, new Font("Segoe UI", 15f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            win.Controls.Add(lblSub);

            int cardW = (win.Width - 80 - 40) / 2;
            _cardA = new ClassCard { Location = new Point(40, 140), Size = new Size(cardW, 660) };
            _cardB = new ClassCard { Location = new Point(40 + cardW + 40, 140), Size = new Size(cardW, 660) };
            _cardA.Click += (s, e) => Choose(_cardA);
            _cardB.Click += (s, e) => Choose(_cardB);
            win.Controls.Add(_cardA);
            win.Controls.Add(_cardB);

            // ── Bottom row: Back, the name box with its dice, Begin Adventure ──
            int rowY = 846, rowH = 76;
            var btnBack = new MmoButton
            {
                Text = "Back", IconName = "back", Style = MmoButtonStyle.Slate, Font = UiFonts.Ui(17f),
                Location = new Point(40, rowY), Size = new Size(200, rowH),
            };
            btnBack.Click += (s, e) => OnBack?.Invoke();
            win.Controls.Add(btnBack);

            var lblName = UITheme.MakeLabel("Name", 320, rowY, 110, rowH, UiFonts.Ui(22f), UiArt.WowYellow, ContentAlignment.MiddleRight);
            win.Controls.Add(lblName);

            // The text box sits in a dark, framed well so it looks like part of the window.
            var well = new Panel { Location = new Point(450, rowY), Size = new Size(560, rowH), BackColor = Color.FromArgb(12, 10, 8) };
            well.Paint += (s, e) => MmoSkin.DrawFrame(e.Graphics, well.ClientRectangle, MmoSkin.Gold, Math.Max(2, UiFit.S(2)));
            _txtName = new TextBox
            {
                Location = new Point(20, 18),
                Size = new Size(520, 40),
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(12, 10, 8),
                ForeColor = Color.FromArgb(245, 236, 210),
                Font = UiFonts.Ui(22f),
                MaxLength = MaxNameLength,
            };
            _txtName.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                Begin();
            };
            well.Controls.Add(_txtName);
            win.Controls.Add(well);

            var btnDice = new MmoButton
            {
                Text = "", IconName = "dice", Style = MmoButtonStyle.Slate, Font = UiFonts.Ui(26f),
                Location = new Point(1026, rowY), Size = new Size(rowH, rowH),
            };
            btnDice.Click += (s, e) => { _txtName.Text = RandomName(); _txtName.Focus(); _txtName.SelectionStart = _txtName.Text.Length; };
            win.Controls.Add(btnDice);
            var tips = new GameTooltip(4000);
            tips.SetToolTip(btnDice, "Random name\nRoll a random hero name.");

            var btnBegin = new MmoButton
            {
                Text = "Begin Adventure", IconName = "swords", Style = MmoButtonStyle.Red, Font = UiFonts.Ui(22f),
                Location = new Point(win.Width - 40 - 560, rowY - 4), Size = new Size(560, rowH + 8),
            };
            btnBegin.Click += (s, e) => Begin();
            win.Controls.Add(btnBegin);

            return pnl;
        }

        private void Choose(ClassCard card)
        {
            _cardA.Selected = card == _cardA;
            _cardB.Selected = card == _cardB;
        }

        private void Begin()
        {
            var chosen = _cardB.Selected ? _cardB : _cardA;
            OnClassSelected?.Invoke(chosen.ClassName);
        }

        private string RandomName() => RandomNames[_rng.Next(RandomNames.Length)];

        /// <summary>Re-rolls the class choices and suggests a fresh name. Call each time the screen is shown.</summary>
        public void RollChoices()
        {
            DebugLogger.Log();
            var choices = GameRun.PickClassChoices(_rng);
            _cardA.SetClass(choices.Count > 0 ? choices[0] : "Monk");
            _cardB.SetClass(choices.Count > 1 ? choices[1] : "Warrior");
            Choose(_cardA);
            _txtName.Text = RandomName();
        }
    }
}

using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The Create Your Hero screen shown at the start of each new run.
    /// Two randomly chosen classes are shown as cards. The player picks one, types a name
    /// (or rolls a random one with the dice), can type a seed to replay a run, and presses Begin Adventure.
    /// </summary>
    internal class ClassSelectScreen
    {
        /// <summary>Fired with the chosen class name when the player presses Begin Adventure.</summary>
        public event Action<string>? OnClassSelected;

        /// <summary>Fired when the player presses Back.</summary>
        public event Action? OnBack;

        private const int MaxNameLength = 18;
        private const int MaxSeedLength = 24;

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
        private TextBox _txtSeed = null!;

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

        /// <summary>The seed the player typed, or null for a random run.</summary>
        public string? Seed
        {
            get
            {
                var seed = _txtSeed.Text.Trim();
                return seed.Length > 0 ? seed : null;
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
            _cardA = new ClassCard { Location = new Point(40, 140), Size = new Size(cardW, 620) };
            _cardB = new ClassCard { Location = new Point(40 + cardW + 40, 140), Size = new Size(cardW, 620) };
            _cardA.Click += (s, e) => Choose(_cardA);
            _cardB.Click += (s, e) => Choose(_cardB);
            win.Controls.Add(_cardA);
            win.Controls.Add(_cardB);

            // ── Seed row: type a seed to replay a run, or leave it empty for a random one ──
            int seedY = 774, seedH = 56;
            var lblSeed = UITheme.MakeLabel("Seed", 320, seedY, 110, seedH, UiFonts.Ui(18f), UiArt.WowYellow, ContentAlignment.MiddleRight);
            win.Controls.Add(lblSeed);
            var (seedWell, seedBox) = MakeTextWell(new Point(450, seedY), new Size(560, seedH), UiFonts.Ui(17f), MaxSeedLength);
            _txtSeed = seedBox;
            win.Controls.Add(seedWell);
            var lblSeedHint = UITheme.MakeLabel("Optional. Leave it empty for a random run, or type a seed to play the same run again.",
                1026, seedY, win.Width - 40 - 1026, seedH, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            win.Controls.Add(lblSeedHint);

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

            var (well, nameBox) = MakeTextWell(new Point(450, rowY), new Size(560, rowH), UiFonts.Ui(22f), MaxNameLength);
            _txtName = nameBox;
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

        /// <summary>A text box in a dark, framed well so it looks like part of the window. Enter starts the run.</summary>
        private (Panel well, TextBox box) MakeTextWell(Point location, Size size, Font font, int maxLength)
        {
            var well = new Panel { Location = location, Size = size, BackColor = Color.FromArgb(12, 10, 8) };
            well.Paint += (s, e) => MmoSkin.DrawFrame(e.Graphics, well.ClientRectangle, MmoSkin.Gold, Math.Max(2, UiFit.S(2)));
            var box = new TextBox
            {
                Location = new Point(20, (size.Height - 40) / 2),
                Size = new Size(size.Width - 40, 40),
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(12, 10, 8),
                ForeColor = Color.FromArgb(245, 236, 210),
                Font = font,
                MaxLength = maxLength,
            };
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                Begin();
            };
            well.Controls.Add(box);
            return (well, box);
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
            _txtSeed.Text = "";
        }
    }
}

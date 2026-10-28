using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// Settings screen: volume sliders for Master, Music, Combat and UI sounds, display options
    /// (full screen, borderless or a window, and fit to screen) and the fight text speed.
    /// </summary>
    internal class SettingsScreen
    {
        public event Action? OnBack;

        public Panel Build(int screenWidth)
        {
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "SETTINGS", 15);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 100), Size = new Size(screenWidth, 4) };
            pnl.Controls.Add(sep);

            int sliderX = 350, sliderW = 600, labelW = 250, pctW = 80;
            int startY = 180, rowH = 80;

            var settings = AudioManager.IsInitialized
                ? AudioManager.Instance.GetCurrentSettings()
                : new AudioSettingsDto();

            AddVolumeRow(pnl, "Master Volume", sliderX, startY, sliderW, labelW, pctW,
                (int)(settings.MasterVolume * 100), v =>
                {
                    if (AudioManager.IsInitialized) AudioManager.Instance.SetMasterVolume(v / 100f);
                });

            AddVolumeRow(pnl, "Music", sliderX, startY + rowH, sliderW, labelW, pctW,
                (int)(settings.MusicVolume * 100), v =>
                {
                    if (AudioManager.IsInitialized) AudioManager.Instance.SetChannelVolume(AudioChannel.Music, v / 100f);
                });

            AddVolumeRow(pnl, "Combat Sounds", sliderX, startY + rowH * 2, sliderW, labelW, pctW,
                (int)(settings.CombatVolume * 100), v =>
                {
                    if (AudioManager.IsInitialized) AudioManager.Instance.SetChannelVolume(AudioChannel.Combat, v / 100f);
                });

            AddVolumeRow(pnl, "UI Sounds", sliderX, startY + rowH * 3, sliderW, labelW, pctW,
                (int)(settings.UIVolume * 100), v =>
                {
                    if (AudioManager.IsInitialized) AudioManager.Instance.SetChannelVolume(AudioChannel.UI, v / 100f);
                });

            AddDisplayRows(pnl, sliderX, startY + rowH * 4 + 20, labelW);
            AddTextSpeedRow(pnl, sliderX, startY + rowH * 4 + 260);

            var btnBack = UITheme.MakeActionButton("Back", (screenWidth - 200) / 2, startY + rowH * 4 + 380, 200, 50,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnBack.Click += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioSettingsStore.Save(AudioManager.Instance.GetCurrentSettings());
                OnBack?.Invoke();
            };
            pnl.Controls.Add(btnBack);

            return pnl;
        }

        // How fast the fight narration box types (Work Notes 4). Applies straight away.
        private static void AddTextSpeedRow(Panel parent, int x, int y)
        {
            var font = new Font("Segoe UI", 14f);
            parent.Controls.Add(UITheme.MakeLabel("Text speed", x - 220, y + 4, 200, 34,
                font, UITheme.COL_TEXT, ContentAlignment.MiddleRight));
            var cmb = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(x, y + 4), Size = new Size(220, 34),
                Font = font, BackColor = UITheme.COL_PANEL2, ForeColor = UITheme.COL_TEXT, FlatStyle = FlatStyle.Flat,
            };
            var speeds = (TextSpeed[])Enum.GetValues(typeof(TextSpeed));
            cmb.Items.AddRange(Array.ConvertAll(speeds, sp => (object)sp.ToString()));
            cmb.SelectedIndex = Array.IndexOf(speeds, GameplaySettingsStore.Current.TextSpeed);
            cmb.SelectedIndexChanged += (s, e) =>
            {
                GameplaySettingsStore.Current.TextSpeed = speeds[cmb.SelectedIndex];
                GameplaySettingsStore.Save();
            };
            parent.Controls.Add(cmb);
            parent.Controls.Add(UITheme.MakeLabel("How fast fight messages appear.\nClick the message box to skip ahead.",
                x - 220, y + 48, 460, 50, new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
        }

        // Display options. They are saved straight away but only used the next time the
        // game starts, because every screen is built once at one size.
        private static void AddDisplayRows(Panel parent, int x, int y, int labelW)
        {
            var dto = DisplaySettingsStore.Load();
            var font = new Font("Segoe UI", 14f);

            parent.Controls.Add(UITheme.MakeLabel("DISPLAY", x - labelW - 20, y, labelW, 30,
                new Font("Segoe UI", 14f, FontStyle.Bold), UITheme.COL_GOLD, ContentAlignment.MiddleRight));

            var note = UITheme.MakeLabel("", x, y + 200, 700, 30, font, UITheme.COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            void Saved()
            {
                DisplaySettingsStore.Save(dto);
                note.Text = "Saved. Restart the game to use the new display settings.";
            }

            string[] modeNames = { "Borderless full screen", "Full screen (always on top)", "Window" };
            var modes = new[] { DisplayMode.BorderlessFullscreen, DisplayMode.Fullscreen, DisplayMode.Windowed };
            var cmbMode = MakeDropDown(parent, "Screen mode", x, y + 40, labelW, font, modeNames,
                Math.Max(0, Array.IndexOf(modes, dto.Mode)));

            var sizes = DisplaySettingsStore.WindowSizes;
            int sizeIndex = Array.FindIndex(sizes, s => s.w == dto.WindowWidth && s.h == dto.WindowHeight);
            var cmbSize = MakeDropDown(parent, "Window size", x, y + 90, labelW, font,
                Array.ConvertAll(sizes, s => $"{s.w} x {s.h}"), sizeIndex < 0 ? 1 : sizeIndex);
            cmbSize.Enabled = dto.Mode == DisplayMode.Windowed;

            cmbMode.SelectedIndexChanged += (s, e) =>
            {
                dto.Mode = modes[cmbMode.SelectedIndex];
                cmbSize.Enabled = dto.Mode == DisplayMode.Windowed;
                Saved();
            };
            cmbSize.SelectedIndexChanged += (s, e) =>
            {
                (dto.WindowWidth, dto.WindowHeight) = sizes[cmbSize.SelectedIndex];
                Saved();
            };

            var chkFit = new CheckBox
            {
                Text = "Fit the game to the screen (bigger text on big screens, everything fits on small ones)",
                Checked = dto.FitToScreen, Location = new Point(x, y + 145), Size = new Size(900, 34),
                Font = font, ForeColor = UITheme.COL_TEXT, BackColor = Color.Transparent,
            };
            chkFit.CheckedChanged += (s, e) => { dto.FitToScreen = chkFit.Checked; Saved(); };
            parent.Controls.Add(chkFit);
            parent.Controls.Add(note);
        }

        private static ComboBox MakeDropDown(Panel parent, string label, int x, int y, int labelW,
            Font font, string[] items, int selected)
        {
            parent.Controls.Add(UITheme.MakeLabel(label, x - labelW - 20, y, labelW, 34,
                font, UITheme.COL_TEXT, ContentAlignment.MiddleRight));
            var cmb = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(x, y), Size = new Size(360, 34),
                Font = font, BackColor = UITheme.COL_PANEL2, ForeColor = UITheme.COL_TEXT, FlatStyle = FlatStyle.Flat,
            };
            cmb.Items.AddRange(items);
            cmb.SelectedIndex = selected;
            parent.Controls.Add(cmb);
            return cmb;
        }

        private static void AddVolumeRow(Panel parent, string label, int sliderX, int y,
            int sliderW, int labelW, int pctW, int initialValue, Action<int> onValueChanged)
        {
            var lbl = UITheme.MakeLabel(label, sliderX - labelW - 20, y + 8, labelW, 30,
                new Font("Segoe UI", 14f), UITheme.COL_TEXT, ContentAlignment.MiddleRight);
            parent.Controls.Add(lbl);

            var pctLabel = UITheme.MakeLabel($"{initialValue}%", sliderX + sliderW + 10, y + 8, pctW, 30,
                new Font("Segoe UI", 14f), UITheme.COL_GOLD, ContentAlignment.MiddleLeft);
            parent.Controls.Add(pctLabel);

            var slider = new TrackBar
            {
                Minimum = 0, Maximum = 100, Value = initialValue,
                TickFrequency = 10, SmallChange = 1, LargeChange = 10,
                Location = new Point(sliderX, y),
                Size = new Size(sliderW, 45),
                BackColor = UITheme.COL_BG,
            };
            slider.Scroll += (s, e) =>
            {
                int val = slider.Value;
                pctLabel.Text = $"{val}%";
                onValueChanged(val);
            };
            parent.Controls.Add(slider);
        }
    }
}

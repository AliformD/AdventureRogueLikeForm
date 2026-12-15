using System;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// Settings: full screen, the four volume sliders, round speed and quick-time presses.
/// Every change is saved right away (same files as before: audio_settings.json, gameplay_settings.json).
/// </summary>
public partial class SettingsScreen : Screen
{
    private readonly Func<Screen> _back;
    private AudioSettingsDto _audio = null!;
    private CheckButton? _full;

    /// <summary>Keeps the switch in step when F11 changes the window.</summary>
    public override void _Process(double delta)
    {
        if (_full == null) return;
        bool isFull = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        if (_full.ButtonPressed != isFull) _full.SetPressedNoSignal(isFull);
    }

    public SettingsScreen(Func<Screen> back) => _back = back;

    public override void Build()
    {
        AddBackdrop();
        Platform.GameAudio.Instance?.Play(SoundRole.OpenSettingsMenu);
        _audio = AudioSettingsStore.Load();

        var (panel, box) = Look.Window(16, 36);
        panel.CustomMinimumSize = new Vector2(900, 0);
        box.AddChild(Title("Settings"));

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 30);
        grid.AddThemeConstantOverride("v_separation", 18);
        box.AddChild(grid);

        // Display
        var full = new CheckButton { ButtonPressed = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen, FocusMode = FocusModeEnum.All };
        full.Toggled += on => DisplayServer.WindowSetMode(on ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        Add(grid, "Full screen (F11)", full);
        _full = full;

        // Volumes
        Add(grid, "Master volume", Slider(_audio.MasterVolume, v => _audio.MasterVolume = v));
        Add(grid, "Music volume", Slider(_audio.MusicVolume, v => _audio.MusicVolume = v));
        Add(grid, "Combat volume", Slider(_audio.CombatVolume, v => _audio.CombatVolume = v));
        Add(grid, "Menu volume", Slider(_audio.UIVolume, v => _audio.UIVolume = v));

        // Gameplay
        Add(grid, "Round speed", Choice(Enum.GetNames<TextSpeed>(), (int)GameplaySettingsStore.Current.TextSpeed, i =>
        {
            GameplaySettingsStore.Current.TextSpeed = (TextSpeed)i;
            GameplaySettingsStore.Save();
        }));
        Add(grid, "Quick-time presses", Choice(Enum.GetNames<QteMode>(), (int)GameplaySettingsStore.Current.Qte, i =>
        {
            GameplaySettingsStore.Current.Qte = (QteMode)i;
            GameplaySettingsStore.Save();
        }));
        box.AddChild(Look.Label("Quick-time presses: Off = none, Assist = wide timing, Normal, Hard = tight timing. Missing never hurts.",
            17, Look.TextDim, wrap: true));

        var bottom = Look.Row(0, BoxContainer.AlignmentMode.Center);
        bottom.AddChild(Look.Button("Done", () => Game.ShowScreen(_back()), 300, 56));
        box.AddChild(bottom);
        AddChild(Look.Centered(panel));
    }

    private static void Add(GridContainer grid, string name, Control control)
    {
        var l = Look.Label(name, 22, Look.Text);
        l.VerticalAlignment = VerticalAlignment.Center;
        grid.AddChild(l);
        control.CustomMinimumSize = new Vector2(420, 40);
        grid.AddChild(control);
    }

    /// <summary>A slider with its number next to it (the empty part of the track is hard to see).</summary>
    private Control Slider(float value, Action<float> set)
    {
        var row = Look.Row(14);
        var s = new HSlider { MinValue = 0, MaxValue = 100, Step = 5, Value = Math.Round(value * 100), SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var track = Look.Box(Look.Bg, Look.Border.Darkened(0.3f), 1, 4, 0);
        track.ContentMarginTop = track.ContentMarginBottom = 4;
        s.AddThemeStyleboxOverride("slider", track);
        var number = Look.Label($"{(int)s.Value}%", 20, Look.GoldLight);
        number.CustomMinimumSize = new Vector2(64, 0);
        row.AddChild(s);
        row.AddChild(number);
        s.ValueChanged += v =>
        {
            number.Text = $"{(int)v}%";
            set((float)(v / 100.0));
            AudioSettingsStore.Save(_audio);
            Platform.GameAudio.Instance?.ReloadSettings();
        };
        // A click sound when you let go, so you can hear the new menu volume.
        s.DragEnded += _ => Platform.GameAudio.Instance?.Play(SoundRole.MenuButtonClick);
        return row;
    }

    private static OptionButton Choice(string[] names, int selected, Action<int> picked)
    {
        var o = new OptionButton();
        o.AddThemeFontSizeOverride("font_size", 20);
        foreach (var n in names) o.AddItem(n);
        o.Selected = selected;
        o.ItemSelected += i => picked((int)i);
        return o;
    }
}

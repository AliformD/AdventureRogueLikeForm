using System;
using System.IO;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Session;
using AdventureRogueLikeGodot.Platform;
using AdventureRogueLikeGodot.Screens;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot;

/// <summary>
/// The root node. It sets up the shared rules code (data folder, save folder), holds the
/// <see cref="GameSession"/>, and swaps one screen in at a time.
/// </summary>
public partial class Main : Control
{
    public GameSession Session { get; } = new();
    private Screen? _current;

    public override void _Ready()
    {
        Theme = Look.Theme;
        SetAnchorsPreset(LayoutPreset.FullRect);

        SetUpPaths();
        Session.Initialize();
        GD.Print($"[Main] Data from {GamePaths.DataDir}, saves in {GamePaths.SaveDir}. {Session.AllSpells.Count} spells loaded.");

        AddChild(new GameAudio());
        ShowScreen(new StartScreen());
    }

    /// <summary>
    /// Data files: next to the game's code (the build copies Core's Data folder there), or straight from
    /// the Core project while working in the editor. Saves and settings: Godot's user folder.
    /// </summary>
    private static void SetUpPaths()
    {
        string? asmDir = Path.GetDirectoryName(typeof(GameData).Assembly.Location);
        string besideCode = string.IsNullOrEmpty(asmDir) ? "" : Path.Combine(asmDir, "Data");
        string inRepo = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "AdventureRogueLike.Core", "Data"));
        GamePaths.DataDir = File.Exists(Path.Combine(besideCode, "spells.json")) ? besideCode : inRepo;
        GamePaths.UserDir = ProjectSettings.GlobalizePath("user://");
    }

    /// <summary>Replaces the current screen.</summary>
    public void ShowScreen(Screen screen)
    {
        _current?.QueueFree();
        _current = screen;
        screen.Game = this;
        screen.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(screen);
        screen.Build();
    }

    /// <summary>A short message box over the current screen.</summary>
    public void Notify(string text, string title = "Adventure Rogue-Like")
    {
        var dlg = new AcceptDialog { Title = title, DialogText = text, Exclusive = true };
        AddChild(dlg);
        dlg.Confirmed += dlg.QueueFree;
        dlg.Canceled += dlg.QueueFree;
        dlg.PopupCentered();
    }

    /// <summary>Asks yes/no; runs <paramref name="onYes"/> only on yes.</summary>
    public void Confirm(string text, Action onYes, string title = "Are you sure?")
    {
        var dlg = new ConfirmationDialog { Title = title, DialogText = text, Exclusive = true, OkButtonText = "Yes", CancelButtonText = "No" };
        AddChild(dlg);
        dlg.Confirmed += () => { onYes(); dlg.QueueFree(); };
        dlg.Canceled += dlg.QueueFree;
        dlg.PopupCentered();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } key && key.Keycode == Key.F11)
        {
            var mode = DisplayServer.WindowGetMode();
            DisplayServer.WindowSetMode(mode == DisplayServer.WindowMode.Fullscreen
                ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        }
    }
}

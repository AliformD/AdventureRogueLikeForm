using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>The run is over: you died, or you beat The Void Sovereign.</summary>
public partial class RunEndScreen : Screen
{
    private readonly bool _victory;
    private readonly string? _unlocked;

    public RunEndScreen(bool victory, string? unlockedClass) { _victory = victory; _unlocked = unlockedClass; }

    public override void Build()
    {
        AddBackdrop();
        Platform.GameAudio.Instance?.PlayMusic(_victory ? AdventureRogueLikeForm.Logic.SoundRole.PlayerLevelUpSong : AdventureRogueLikeForm.Logic.SoundRole.PlayerDeathSong, loop: false);
        var run = Session.Run;
        var (panel, box) = Look.Window(16, 40);
        panel.CustomMinimumSize = new Vector2(900, 0);
        box.AddChild(Look.Label(_victory ? "RUN COMPLETE!" : "YOU HAVE FALLEN", 60, _victory ? Look.GoldLight : Look.RedLight, title: true, align: HorizontalAlignment.Center));
        if (run != null)
        {
            var p = run.Player;
            box.AddChild(Look.Label(
                $"{p.Name}, level {p.Level} {p.ClassType}\nKills: {run.TotalKills}\nZones cleared: {run.WorldBossesDefeated} / 3\nGold: {p.GoldCoins}\nSeed: {run.RunSeed}",
                26, Look.Text, align: HorizontalAlignment.Center));
        }
        box.AddChild(Look.Label(_victory
            ? (_unlocked != null ? $"The Void Sovereign has been defeated. New class unlocked: {_unlocked}!"
                                 : "The Void Sovereign has been defeated. All available classes are already unlocked.")
            : "Better luck next run.", 24, _victory ? Look.WowYellow : Look.TextDim, align: HorizontalAlignment.Center, wrap: true));
        int slot = Session.ActiveSlot;
        var row = Look.Row(20, BoxContainer.AlignmentMode.Center);
        row.AddChild(Look.Button("Start a New Run", () => { Session.EndRun(); Game.ShowScreen(new ClassSelectScreen(slot)); }, 360, 64, 24));
        row.AddChild(Look.Button("Main Menu", () => { Session.EndRun(); Game.ShowScreen(new StartScreen()); }, 300, 64));
        box.AddChild(row);
        AddChild(Look.Centered(panel));
    }
}

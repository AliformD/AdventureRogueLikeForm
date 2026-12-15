using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>The first screen: continue, new game, load game, dev mode, quit.</summary>
public partial class StartScreen : Screen
{
    public override void Build()
    {
        AddBackdrop();
        Platform.GameAudio.Instance?.PlayMusic(AdventureRogueLikeForm.Logic.SoundRole.GameStartSong);
        var col = Look.Column(18, BoxContainer.AlignmentMode.Center);
        col.CustomMinimumSize = new Vector2(560, 0);

        col.AddChild(Title("Adventure Rogue-Like", 72));
        col.AddChild(Look.Label("A turn-based roguelike  ·  Godot edition (early build)", 22, Look.TextDim, align: HorizontalAlignment.Center));
        col.AddChild(Look.Spacer(30));

        if (Session.Run != null)
            col.AddChild(Look.Button("Continue Run", () => Game.ShowScreen(new HubScreen()), 460, 66, 26));
        col.AddChild(Look.Button("New Game", () => Game.ShowScreen(new SaveSlotsScreen(forNewGame: true)), 460, 66, 26));
        col.AddChild(Look.Button("Load Game", () => Game.ShowScreen(new SaveSlotsScreen(forNewGame: false)), 460, 66, 26));

        // Dev Mode sits in its own row under the buttons, so it can never overlap the title.
        var dev = new CheckButton { Text = "Dev Mode (F8: walk to boss)", ButtonPressed = Session.DevMode };
        dev.AddThemeColorOverride("font_color", Look.TextDim);
        dev.Toggled += on => Session.DevMode = on;
        var devRow = Look.Row(0, BoxContainer.AlignmentMode.Center);
        devRow.AddChild(dev);
        col.AddChild(devRow);

        col.AddChild(Look.Button("Quit", () => GetTree().Quit(), 460, 56));
        col.AddChild(Look.Spacer(20));
        col.AddChild(Look.Label("F11: full screen / window", 18, Look.TextDim, align: HorizontalAlignment.Center));
        AddChild(Look.Centered(col));
    }
}

using AdventureRogueLikeForm.Logic.Session;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>One full screen (main menu, map, fight...). Built in code when it is shown.</summary>
public abstract partial class Screen : Control
{
    /// <summary>The root node: switch screens and show messages through it.</summary>
    public Main Game { get; set; } = null!;
    protected GameSession Session => Game.Session;

    /// <summary>Builds the screen's nodes. Called once, right after the screen is added.</summary>
    public abstract void Build();

    /// <summary>Adds the stone backdrop and returns this screen, for chaining.</summary>
    protected void AddBackdrop() => AddChild(Look.Backdrop());

    /// <summary>"Talents", or "Talents (3)" when there are unspent Talent Points.</summary>
    protected string TalentButtonText()
    {
        int points = Session.Run?.Player.TalentPoints ?? 0;
        return points > 0 ? $"Talents ({points})" : "Talents";
    }

    /// <summary>A screen title in Cinzel gold.</summary>
    protected static Label Title(string text, int size = 54) =>
        Look.Label(text, size, Look.GoldLight, title: true, align: HorizontalAlignment.Center);
}

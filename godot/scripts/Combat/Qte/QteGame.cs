using System;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>
/// One quick-time mini-game (Ring, Mash, Draw Rune...). Each kind is a small class in this folder.
///
/// How it works: the <see cref="QteHost"/> (an invisible layer over the fight screen) makes one of these,
/// calls <see cref="Start"/>, then every frame calls <see cref="Tick"/> and <see cref="Draw"/>, and passes
/// every key press and mouse move to <see cref="Input"/>. When the player has won or lost, the game calls
/// <see cref="Finish"/> with Perfect, Good or Miss.
///
/// To add a new kind: copy a small one (QuickKeyGame is a good start), add a name to QtePrompt and a line to
/// QteCatalog.All (in Core), then one line to <see cref="QteGames.Create"/>.
/// </summary>
public abstract class QteGame
{
    /// <summary>The layer this game draws on (DrawCircle, DrawLine... are called on it).</summary>
    protected QteHost Host { get; private set; } = null!;
    protected QteMode Mode { get; private set; }
    protected ReactionKind Kind { get; private set; }
    protected bool BigHit { get; private set; }
    /// <summary>
    /// Where the prompt is drawn: the middle of the portrait it belongs to (enemy for attacks, hero for heals
    /// and defense), or the stage for prompts that need room (see <see cref="NeedsRoom"/>).
    /// </summary>
    protected Vector2 Center { get; set; }
    /// <summary>The prompt's colour: gold attack, green heal, blue defense, red boss hit.</summary>
    protected Color Tint { get; private set; }
    protected Random Rng { get; private set; } = null!;
    /// <summary>Seconds since the prompt appeared.</summary>
    protected double T { get; private set; }
    /// <summary>
    /// True for prompts that need room (drawing, clicking targets, wide bars). They are drawn on the "stage"
    /// instead of right on the portrait: for the enemy that is its picture, for the hero the open space
    /// beside the hero's frame (the hero frame sits at the screen edge).
    /// </summary>
    public virtual bool NeedsRoom => false;
    /// <summary>Where the "how to" line sits, measured from <see cref="Center"/> (its left edge is 300 to the left).</summary>
    public virtual float PromptOffsetY => 82;

    internal void Begin(QteHost host, QteMode mode, ReactionKind kind, bool bigHit, Vector2 portrait, Vector2 stage, Color tint, Random rng)
    {
        Host = host; Mode = mode; Kind = kind; BigHit = bigHit; Center = NeedsRoom ? stage : portrait; Tint = tint; Rng = rng; T = 0;
    }

    internal void Advance(double delta) { T += delta; Tick(delta); }

    /// <summary>Sets things up. Returns the short "how to" line shown under the action word.</summary>
    public abstract string Start();

    /// <summary>A key press, a click or a mouse move. Return true when the game used it.</summary>
    public abstract bool Input(InputEvent e);

    /// <summary>Called every frame. Use it to end the prompt when time runs out.</summary>
    public virtual void Tick(double delta) { }

    /// <summary>Draws the prompt (called every frame).</summary>
    public abstract void Draw();

    /// <summary>Ends the prompt. missReason is shown when it's a Miss ("Too late", "Wrong key"...).</summary>
    protected void Finish(ReactionResult result, string missReason = "Missed") => Host.Finish(result, missReason);

    /// <summary>Changes the "how to" line while the prompt runs (e.g. "NOW!").</summary>
    protected void SetHowTo(string text) => Host.SetHowTo(text);

    protected static void Sound(SoundRole role) => Platform.GameAudio.Instance?.Play(role);

    // ── Input helpers ──

    protected static bool SpaceDown(InputEvent e) => e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space };
    protected static bool SpaceUp(InputEvent e) => e is InputEventKey { Pressed: false, Keycode: Key.Space };
    protected static bool ClickDown(InputEvent e) => e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left };
    protected static bool ClickUp(InputEvent e) => e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left };
    /// <summary>Space or a left click (the "one button" of Assist mode).</summary>
    protected static bool PressDown(InputEvent e) => SpaceDown(e) || ClickDown(e);
    protected static bool PressUp(InputEvent e) => SpaceUp(e) || ClickUp(e);
    /// <summary>Swallow Space and clicks so they don't skip the round or press buttons while a prompt shows.</summary>
    protected static bool IsButton(InputEvent e) => PressDown(e) || PressUp(e);

    /// <summary>0 up, 1 right, 2 down, 3 left (arrow keys or WASD); -1 for anything else.</summary>
    protected static int ArrowOf(InputEvent e) => e is InputEventKey { Pressed: true, Echo: false } k ? k.Keycode switch
    {
        Key.Up or Key.W => 0,
        Key.Right or Key.D => 1,
        Key.Down or Key.S => 2,
        Key.Left or Key.A => 3,
        _ => -1,
    } : -1;

    /// <summary>The letter of a key press (A-Z), or '\0'.</summary>
    protected static char LetterOf(InputEvent e) =>
        e is InputEventKey { Pressed: true, Echo: false } k && k.Keycode >= Key.A && k.Keycode <= Key.Z ? (char)('A' + (k.Keycode - Key.A)) : '\0';

    /// <summary>The mouse position on the prompt layer.</summary>
    protected Vector2 Mouse => Host.GetLocalMousePosition();

    // ── Drawing helpers ──

    protected static readonly Vector2[] Dirs = { Vector2.Up, Vector2.Right, Vector2.Down, Vector2.Left };

    protected Vector2 ScreenSize => Host.GetViewportRect().Size;

    /// <summary>Moves a centre so a box of this half-size fits on screen (the hero portrait is near the edge).</summary>
    protected Vector2 FitOnScreen(Vector2 c, Vector2 half)
    {
        var s = ScreenSize;
        return new Vector2(Mathf.Clamp(c.X, half.X + 16, s.X - half.X - 16), Mathf.Clamp(c.Y, half.Y + 16, s.Y - half.Y - 16));
    }

    /// <summary>A dark rounded-ish panel so the prompt reads on any background.</summary>
    protected void Panel(Rect2 r, float alpha = 0.72f)
    {
        Host.DrawRect(r, new Color(0, 0, 0, alpha));
        Host.DrawRect(r, new Color(Tint, 0.8f), false, 2);
    }

    /// <summary>A ring outline (drawn as a polyline so it shows on every renderer).</summary>
    protected void Ring(Vector2 c, float r, Color color, float width = 5) => Host.DrawArc(c, r, 0, Mathf.Tau, 64, color, width, true);

    /// <summary>Text centred on a point.</summary>
    protected void Text(Vector2 c, string text, int size, Color color, bool title = true)
    {
        var font = title ? Look.TitleFont : Look.BodyFont;
        var w = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var pos = c + new Vector2(-w / 2, size * 0.35f);
        Host.DrawStringOutline(font, pos, text, HorizontalAlignment.Left, -1, size, 6, Colors.Black);
        Host.DrawString(font, pos, text, HorizontalAlignment.Left, -1, size, color);
    }

    /// <summary>A chunky arrow: a triangle head and a short stem.</summary>
    protected void Arrow(Vector2 c, Vector2 dir, float size, Color color)
    {
        var side = new Vector2(-dir.Y, dir.X);
        var tip = c + dir * size;
        var baseC = c + dir * (size * 0.05f);
        Host.DrawColoredPolygon(new[] { tip, baseC + side * size * 0.8f, baseC - side * size * 0.8f }, color);
        Host.DrawLine(c - dir * size * 0.85f, baseC, color, size * 0.5f);
        Host.DrawLine(tip, baseC + side * size * 0.8f, Colors.Black, 2, true);
        Host.DrawLine(baseC + side * size * 0.8f, baseC - side * size * 0.8f, Colors.Black, 2, true);
        Host.DrawLine(baseC - side * size * 0.8f, tip, Colors.Black, 2, true);
    }

    /// <summary>A thin time-left bar (gold, turning red near the end).</summary>
    protected void TimeBar(Vector2 topLeft, float width, double left)
    {
        float k = Mathf.Clamp((float)left, 0, 1);
        Host.DrawRect(new Rect2(topLeft, new Vector2(width, 10)), new Color(0.2f, 0.2f, 0.2f, 0.9f));
        Host.DrawRect(new Rect2(topLeft, new Vector2(width * k, 10)), k > 0.4f ? Look.WowYellow : Look.RedLight);
    }
}

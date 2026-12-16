using System;
using System.Threading.Tasks;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat.Qte;

/// <summary>
/// The invisible layer over the fight screen where quick-time prompts appear.
/// It runs one <see cref="QteGame"/> at a time (Ring, Mash, Draw Rune...; see QtePrompt in Core for the list),
/// shows the action word and the how-to line, and afterwards the verdict in words
/// (PERFECT / GOOD / Too late...) as well as colour.
/// All the judging numbers live in Core (QteTiming) so tests can check them.
/// </summary>
public partial class QteHost : Control
{
    private QteGame? _game;
    private Vector2 _center;
    private string _action = "";
    private bool _active;
    private TaskCompletionSource<ReactionResult>? _done;
    private string _missReason = "";
    private readonly Label _prompt = Look.Label("", 30, Look.GoldLight, title: true, align: HorizontalAlignment.Center);
    private readonly Label _result = Look.Label("", 54, Look.GoldLight, title: true, align: HorizontalAlignment.Center);
    private readonly Random _rng = new();

    public bool Active => _active;
    /// <summary>The kind of prompt showing (or last shown).</summary>
    public QtePrompt Prompt { get; private set; }

    public QteHost()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 20;
        // The how-to line sits on a dark strip so it reads over anything behind it.
        _prompt.AddThemeStyleboxOverride("normal", Look.Box(new Color(0, 0, 0, 0.78f), new Color(Look.Border, 0.8f), 1, 6, 6));
        _result.CustomMinimumSize = new Vector2(600, 0);
        foreach (var l in new[] { _prompt, _result })
        {
            l.AddThemeColorOverride("font_outline_color", Colors.Black);
            l.AddThemeConstantOverride("outline_size", 10);
            l.Visible = false;
            AddChild(l);
        }
    }

    /// <summary>Shows one prompt and waits for the verdict.</summary>
    public Task<ReactionResult> Run(QtePrompt type, ReactionKind kind, bool bigHit, QteMode mode, Vector2 center, Vector2 stage, string action, Color color)
    {
        Prompt = type;
        _action = action;
        _active = true;
        _missReason = "";
        _done = new TaskCompletionSource<ReactionResult>();
        _game = QteGames.Create(type);
        _game.Begin(this, mode, kind, bigHit, center, stage, color, _rng);
        _center = _game.NeedsRoom ? stage : center;
        string how = _game.Start();
        _prompt.AddThemeColorOverride("font_color", color);
        SetHowTo(how);
        _prompt.Visible = _active;
        _result.Visible = false;
        QueueRedraw();
        return _done.Task;
    }

    /// <summary>Changes the how-to line (the action word stays in front).</summary>
    public void SetHowTo(string how)
    {
        _prompt.Text = $"{_action}  {how}";
        // Shrink the strip to the text, then centre it under the prompt (kept on screen).
        _prompt.Size = Vector2.Zero;
        var size = _prompt.GetCombinedMinimumSize();
        var view = GetViewportRect().Size;
        float y = _center.Y + (_game?.PromptOffsetY ?? 82);
        _prompt.Position = new Vector2(Mathf.Clamp(_center.X - size.X / 2, 8, view.X - size.X - 8), Mathf.Clamp(y, 8, view.Y - size.Y - 8));
    }

    /// <summary>
    /// Feeds input to the prompt. Returns true when the event was used (the screen then swallows it).
    /// </summary>
    public bool HandleInput(InputEvent e) => _active && _game != null && _game.Input(e);

    /// <summary>Shows the verdict over the target for a moment.</summary>
    public async Task ShowResult(ReactionResult result)
    {
        if (result == ReactionResult.None) return;
        _result.Text = result switch { ReactionResult.Perfect => "PERFECT!", ReactionResult.Good => "GOOD", _ => _missReason.Length > 0 ? _missReason : "Missed" };
        _result.AddThemeColorOverride("font_color", result switch
        {
            ReactionResult.Perfect => Look.WowYellow,
            ReactionResult.Good => Look.Rgb(130, 200, 255),
            _ => Look.TextDim,
        });
        _result.AddThemeFontSizeOverride("font_size", result == ReactionResult.Miss ? 34 : 54);
        _result.Position = OnScreen(_center + new Vector2(-300, -40));
        _result.Visible = true;
        _prompt.Visible = false;
        await ToSignal(GetTree().CreateTimer(result == ReactionResult.Miss ? 0.35 : 0.45), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid(this)) _result.Visible = false;
    }

    /// <summary>Keeps a 600-wide label fully on screen (the hero portrait is near the left edge).</summary>
    private Vector2 OnScreen(Vector2 pos)
    {
        var size = GetViewportRect().Size;
        return new Vector2(Mathf.Clamp(pos.X, 8, size.X - 608), Mathf.Clamp(pos.Y, 8, size.Y - 80));
    }

    /// <summary>Called by the game when the prompt is over.</summary>
    internal void Finish(ReactionResult result, string missReason)
    {
        if (!_active) return;
        _active = false;
        _missReason = result == ReactionResult.Miss ? missReason : "";
        _prompt.Visible = false;
        QueueRedraw();
        _done?.TrySetResult(result);
    }

    public override void _Process(double delta)
    {
        if (!_active || _game == null) return;
        _game.Advance(delta);
        QueueRedraw();
    }

    public override void _ExitTree() => _done?.TrySetResult(ReactionResult.None);

    public override void _Draw()
    {
        if (_active) _game?.Draw();
    }
}

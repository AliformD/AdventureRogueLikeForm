using System;
using AdventureRogueLikeForm.Logic;
using Godot;

namespace AdventureRogueLikeGodot.Ui;

/// <summary>
/// Finds the picture for an enemy. One picture per creature type (every Yeti shows the yeti, whatever its class).
/// Real art in assets/Enemies/Art/ wins over the placeholder silhouettes in assets/Enemies/ (see the README there).
/// </summary>
public static class EnemyArt
{
    private const string Dir = "res://assets/Enemies/";

    /// <summary>The picture, and whether it is finished art (shown as it is) or a white placeholder (tinted).</summary>
    public static (Texture2D texture, bool painted) For(Enemy enemy)
    {
        string type = Key(enemy.Type);
        string family = Key(EnemyFrame.FamilyOf(enemy.Type));
        if (enemy.UsesScript || string.Equals(enemy.Class, "Boss", StringComparison.OrdinalIgnoreCase))
            type = string.Equals(enemy.Type, "FinalBoss", StringComparison.OrdinalIgnoreCase) ? "finalboss" : type.Length > 0 && Exists(type) ? type : "boss";

        foreach (var (path, painted) in new[]
                 {
                     ($"{Dir}Art/{type}.png", true), ($"{Dir}{type}.png", false),
                     ($"{Dir}Art/family-{family}.png", true), ($"{Dir}family-{family}.png", false),
                 })
            if (ResourceLoader.Exists(path)) return (GD.Load<Texture2D>(path), painted);
        return (GD.Load<Texture2D>($"res://assets/Icons/{CombatColors.EnemyIcon(enemy)}.png"), false);
    }

    private static bool Exists(string key) => ResourceLoader.Exists($"{Dir}Art/{key}.png") || ResourceLoader.Exists($"{Dir}{key}.png");

    /// <summary>"Komodo Dragon" → "komodo-dragon".</summary>
    public static string Key(string? name) => (name ?? "").Trim().ToLowerInvariant().Replace(' ', '-');
}

/// <summary>
/// The enemy's picture on the fight stage: a dark pool with a glow in the creature family's colour, the creature
/// standing on a shadow, breathing slowly. Flashes and shakes when hit.
/// </summary>
public partial class EnemyPortrait : Control
{
    private Texture2D? _tex;
    private bool _painted;
    private Color _color = Look.Gold;
    private float _time;
    private float _flash;
    private Vector2 _shake;

    public EnemyPortrait(float size = 300)
    {
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Middle of the creature (where attack prompts and spell effects land).</summary>
    public Vector2 Center => GlobalPosition + Size / 2;

    public void Show(Enemy enemy, Color familyColor)
    {
        (_tex, _painted) = EnemyArt.For(enemy);
        _color = familyColor.A > 0 ? familyColor : Look.Gold;
        // A few creatures read wrong in their family's colour (a brown yeti): give them their own.
        var own = EnemyArt.Key(enemy.Type) switch
        {
            "yeti" or "frostfang" => Look.Rgb(150, 205, 255),
            "phoenix" or "emberling" => Look.Rgb(255, 120, 40),
            _ => (Color?)null,
        };
        if (own.HasValue) _color = own.Value;
        if (enemy.UsesScript || enemy.IsElite) _color = _color.Lerp(Look.RedLight, enemy.UsesScript ? 0.6f : 0.25f);
        QueueRedraw();
    }

    public void Hit(bool crit)
    {
        _flash = crit ? 1f : 0.7f;
        float amp = crit ? 16 : 8;
        _shake = new Vector2((float)GD.RandRange(-amp, amp), (float)GD.RandRange(-amp * 0.5, amp * 0.5));
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _flash = Mathf.Max(0, _flash - (float)delta * 3.5f);
        _shake = _shake.Lerp(Vector2.Zero, Mathf.Min(1, (float)delta * 14));
        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = Size;
        var c = size / 2;
        float r = Mathf.Min(size.X, size.Y) / 2;

        // Dark pool with a soft glow of the family colour (rings drawn from the outside in).
        for (int i = 10; i >= 1; i--)
        {
            float k = i / 10f;
            DrawCircle(c, r * k, new Color(_color.Darkened(0.55f), 0.07f * (1.2f - k)));
        }
        DrawCircle(c, r * 0.72f, new Color(0, 0, 0, 0.35f));
        // The ground shadow.
        DrawSetTransform(c + new Vector2(0, r * 0.78f), 0, new Vector2(1f, 0.22f));
        DrawCircle(Vector2.Zero, r * 0.62f, new Color(0, 0, 0, 0.65f));
        DrawCircle(Vector2.Zero, r * 0.66f, new Color(_color, 0.12f));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        if (_tex == null) return;

        // Breathing: a slow 2% swell.
        float breathe = 1f + 0.02f * Mathf.Sin(_time * 1.8f);
        float side = r * 1.5f * breathe;
        var rect = new Rect2(c - new Vector2(side / 2, side * 0.56f) + _shake, new Vector2(side, side));

        if (_painted)
        {
            DrawTextureRect(_tex, rect, false, Colors.White.Lerp(new Color(2, 1.4f, 1.4f), _flash));
            return;
        }
        // Placeholder silhouette: a glowing outline (the picture drawn a few times around itself), then the body.
        var glow = new Color(_color, 0.22f);
        for (int i = 0; i < 12; i++)
        {
            var off = Vector2.FromAngle(i * Mathf.Tau / 12) * 7;
            DrawTextureRect(_tex, new Rect2(rect.Position + off, rect.Size), false, glow);
        }
        var body = _color.Lerp(new Color(0.93f, 0.88f, 0.8f), 0.35f).Lerp(Colors.White, _flash);
        DrawTextureRect(_tex, new Rect2(rect.Position + new Vector2(4, 6), rect.Size), false, new Color(0, 0, 0, 0.6f));
        DrawTextureRect(_tex, rect, false, body);
    }
}

using System;
using System.Collections.Generic;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Combat;

/// <summary>
/// Spell effects on the fight screen. For now one look per kind of damage (fire, frost, holy, shadow, curse,
/// nature, poison, lightning, arcane, and physical slashes, claws, arrows, bleeds) plus a heal glow.
///
/// Swapping in real effects later needs no code: put a scene (.tscn) in assets/SpellFx/ named after the spell
/// (<c>fireball.tscn</c>) or after the kind (<c>school-fire.tscn</c>). A spell's own scene wins over its kind's,
/// and either wins over the drawn effect below. The scene is placed on the target and should free itself.
/// </summary>
public partial class SpellFx : Node2D
{
    private const string Dir = "res://assets/SpellFx/";

    private enum Look2 { Fire, Frost, Water, Nature, Poison, Lightning, Shadow, Curse, Holy, Arcane, Slash, Claw, Blunt, Arrow, Bleed, Heal }

    private Look2 _look;
    private Vector2 _from, _to;
    private bool _crit, _projectile;
    private float _t;
    private float _travel;   // seconds the bolt flies before the impact
    private float _life;     // seconds the impact lasts
    private readonly Random _rng = new();
    private Vector2[] _bolt = Array.Empty<Vector2>();
    private float _slashAngle;

    private static Texture2D? _dot;

    /// <summary>
    /// Plays the effect for one hit (or heal). from = the attacker's picture, to = the target's.
    /// cast = the spell's name when a spell was cast this step (null for a plain attack or a DoT tick).
    /// </summary>
    public static void Play(Node parent, HitKind? kind, bool heal, bool crit, Vector2 from, Vector2 to, string? cast)
    {
        // A swapped-in effect scene, if one exists: the spell's own first, then its kind's.
        foreach (var path in new[] { cast != null ? $"{Dir}{EnemyArt.Key(cast)}.tscn" : null, $"{Dir}school-{(heal ? "heal" : (kind ?? HitKind.Generic).ToString().ToLowerInvariant())}.tscn" })
        {
            if (path == null || !ResourceLoader.Exists(path)) continue;
            if (GD.Load<PackedScene>(path).Instantiate() is Node2D scene)
            {
                scene.ZIndex = 12;
                parent.AddChild(scene);
                scene.GlobalPosition = to;
                return;
            }
        }

        var look = heal ? Look2.Heal : LookFor(kind ?? HitKind.Generic);
        var fx = new SpellFx
        {
            _look = look,
            _from = from,
            _to = to,
            _crit = crit,
            // Spells that are thrown (bolts, arrows) fly from the caster first; DoT ticks and melee land in place.
            _projectile = cast != null && look is Look2.Fire or Look2.Frost or Look2.Water or Look2.Shadow or Look2.Arcane or Look2.Nature or Look2.Poison or Look2.Arrow,
            ZIndex = 12,
        };
        fx._travel = fx._projectile ? 0.22f : 0f;
        fx._life = look switch { Look2.Lightning => 0.6f, Look2.Slash or Look2.Claw or Look2.Blunt => 0.4f, Look2.Holy or Look2.Heal => 0.9f, _ => 0.75f };
        parent.AddChild(fx);
    }

    private static Look2 LookFor(HitKind kind) => kind switch
    {
        HitKind.Fire => Look2.Fire,
        HitKind.Frost => Look2.Frost,
        HitKind.Water => Look2.Water,
        HitKind.Nature => Look2.Nature,
        HitKind.Poison => Look2.Poison,
        HitKind.Lightning => Look2.Lightning,
        HitKind.Shadow => Look2.Shadow,
        HitKind.Curse => Look2.Curse,
        HitKind.Holy => Look2.Holy,
        HitKind.Arcane => Look2.Arcane,
        HitKind.Claw => Look2.Claw,
        HitKind.Blunt or HitKind.Unarmed => Look2.Blunt,
        HitKind.Arrow => Look2.Arrow,
        HitKind.Bleed => Look2.Bleed,
        _ => Look2.Slash,
    };

    /// <summary>The main colour of each look.</summary>
    private Color Main => _look switch
    {
        Look2.Fire => new Color(1f, 0.5f, 0.1f),
        Look2.Frost => new Color(0.55f, 0.85f, 1f),
        Look2.Water => new Color(0.25f, 0.6f, 1f),
        Look2.Nature => new Color(0.45f, 0.9f, 0.3f),
        Look2.Poison => new Color(0.6f, 0.95f, 0.2f),
        Look2.Lightning => new Color(0.7f, 0.85f, 1f),
        Look2.Shadow => new Color(0.55f, 0.25f, 0.85f),
        Look2.Curse => new Color(0.45f, 0.85f, 0.25f),
        Look2.Holy => new Color(1f, 0.9f, 0.5f),
        Look2.Arcane => new Color(0.95f, 0.45f, 1f),
        Look2.Bleed => new Color(0.8f, 0.05f, 0.05f),
        Look2.Heal => new Color(0.45f, 1f, 0.5f),
        _ => new Color(1f, 1f, 1f),
    };

    public override void _Ready()
    {
        GlobalPosition = Vector2.Zero;   // draw in screen space
        _slashAngle = (float)(_rng.NextDouble() * 0.8 - 0.4);
        if (_look == Look2.Lightning) _bolt = MakeBolt(new Vector2(_to.X + (float)(_rng.NextDouble() * 120 - 60), Mathf.Max(0, _to.Y - 320)), _to);
        if (_travel <= 0) Impact();
    }

    public override void _Process(double delta)
    {
        float before = _t;
        _t += (float)delta;
        if (before < _travel && _t >= _travel) Impact();
        if (_look == Look2.Lightning && (int)(_t * 30) % 3 == 0) _bolt = MakeBolt(_bolt.Length > 0 ? _bolt[0] : _to, _to);
        if (_t > _travel + _life + 0.9f) QueueFree();   // the extra time lets the last sparks fade
        QueueRedraw();
    }

    /// <summary>The particles of the impact (sparks, embers, motes...).</summary>
    private void Impact()
    {
        float scale = _crit ? 1.5f : 1f;
        var c = Main;
        switch (_look)
        {
            case Look2.Fire:
                Burst(c, 34, 260, new Vector2(0, -260), 0.7f, 180, 9);
                Burst(new Color(1f, 0.85f, 0.3f), 18, 160, new Vector2(0, -120), 0.5f, 180, 6);
                break;
            case Look2.Frost:
                Burst(c, 26, 300, new Vector2(0, 220), 0.7f, 180, 6);
                Burst(Colors.White, 14, 120, new Vector2(0, 60), 0.9f, 180, 4);
                break;
            case Look2.Water:
                Burst(c, 30, 280, new Vector2(0, 520), 0.6f, 70, 8, up: true);
                break;
            case Look2.Nature:
                Burst(c, 24, 140, new Vector2(0, -90), 1.0f, 180, 7);
                break;
            case Look2.Poison:
                Burst(c, 22, 90, new Vector2(0, -60), 1.0f, 180, 10);
                break;
            case Look2.Lightning:
                Burst(c, 30, 420, Vector2.Zero, 0.45f, 180, 6);
                break;
            case Look2.Shadow:
                Burst(c.Darkened(0.3f), 26, 110, new Vector2(0, 40), 1.0f, 180, 14);
                break;
            case Look2.Curse:
                Burst(c, 18, 60, new Vector2(0, -40), 1.0f, 180, 8);
                Burst(new Color(0.3f, 0.1f, 0.4f), 16, 90, new Vector2(0, 40), 0.9f, 180, 13);
                break;
            case Look2.Holy:
            case Look2.Heal:
                Burst(c, 26, 70, new Vector2(0, -170), 1.1f, 180, 6);
                break;
            case Look2.Arcane:
                Burst(c, 30, 220, Vector2.Zero, 0.6f, 180, 6);
                break;
            case Look2.Bleed:
                Burst(c, 22, 240, new Vector2(0, 600), 0.7f, 90, 6, up: true);
                break;
            default:
                Burst(Colors.White, 14, 330, new Vector2(0, 300), 0.35f, 180, 4);
                break;
        }
        if (_crit) Burst(Look.WowYellow, (int)(16 * scale), 420, Vector2.Zero, 0.4f, 180, 5);
    }

    /// <summary>A one-shot spray of soft round particles at the target.</summary>
    private void Burst(Color color, int amount, float speed, Vector2 gravity, float lifetime, float spread, float size, bool up = false)
    {
        var p = new CpuParticles2D
        {
            Emitting = false,
            OneShot = true,
            Amount = amount,
            Lifetime = lifetime,
            Explosiveness = 0.92f,
            Direction = up ? Vector2.Up : Vector2.Right,
            Spread = spread,
            InitialVelocityMin = speed * 0.35f,
            InitialVelocityMax = speed,
            Gravity = gravity,
            ScaleAmountMin = size * 0.05f,
            ScaleAmountMax = size * 0.11f,
            Texture = Dot,
            Color = color,
            ColorRamp = new Gradient { Colors = new[] { color, new Color(color, 0f) }, Offsets = new[] { 0.55f, 1f } },
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 26,
            Position = _to,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(p);
        p.Emitting = true;
    }

    /// <summary>A soft white dot (made once in code, no image file needed).</summary>
    private static Texture2D Dot => _dot ??= new GradientTexture2D
    {
        Width = 64,
        Height = 64,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } },
    };

    private Vector2[] MakeBolt(Vector2 a, Vector2 b)
    {
        var pts = new List<Vector2> { a };
        int n = 9;
        var side = (b - a).Orthogonal().Normalized();
        for (int i = 1; i < n; i++)
            pts.Add(a.Lerp(b, i / (float)n) + side * (float)(_rng.NextDouble() * 50 - 25));
        pts.Add(b);
        return pts.ToArray();
    }

    public override void _Draw()
    {
        var c = Main;
        // The bolt flying from the caster.
        if (_t < _travel)
        {
            float k = _t / _travel;
            var pos = _from.Lerp(_to, k);
            var dir = (_to - _from).Normalized();
            if (_look == Look2.Arrow)
            {
                DrawLine(pos - dir * 60, pos, new Color(0.85f, 0.75f, 0.55f), 4);
                DrawLine(pos - dir * 60, pos - dir * 40, Colors.White, 6);
                return;
            }
            for (int i = 6; i >= 0; i--)
                DrawCircle(pos - dir * i * 14, (18 - i * 2) * (_crit ? 1.3f : 1f), new Color(c, 0.85f - i * 0.11f));
            DrawCircle(pos, 9, Colors.White);
            return;
        }

        float t = _t - _travel;
        float k2 = Mathf.Clamp(t / _life, 0, 1);
        float fade = 1 - k2;
        float big = _crit ? 1.4f : 1f;
        if (fade <= 0) return;

        switch (_look)
        {
            case Look2.Fire:
                DrawCircle(_to, (40 + 90 * k2) * big, new Color(1f, 0.55f, 0.1f, 0.45f * fade));
                DrawCircle(_to, (24 + 50 * k2) * big, new Color(1f, 0.9f, 0.5f, 0.55f * fade));
                break;
            case Look2.Frost:
            case Look2.Water:
                DrawCircle(_to, (30 + 70 * k2) * big, new Color(c, 0.3f * fade));
                for (int i = 0; i < 8; i++)
                {
                    var d = Vector2.FromAngle(i * Mathf.Tau / 8 + 0.2f);
                    DrawLine(_to + d * 20, _to + d * (50 + 70 * k2) * big, new Color(Colors.White, fade), 4);
                }
                break;
            case Look2.Nature:
            case Look2.Poison:
                for (int i = 0; i < 3; i++)
                    DrawArc(_to, (30 + i * 22 + 60 * k2) * big, k2 * 4 + i, k2 * 4 + i + 2.2f, 24, new Color(c, 0.7f * fade), 5, true);
                break;
            case Look2.Lightning:
                if (t < 0.25f || (int)(t * 20) % 2 == 0)
                {
                    Segments(_bolt, new Color(c, 0.45f * fade), 24 * big);
                    Segments(_bolt, new Color(Colors.White, fade), 6 * big);
                }
                DrawCircle(_to, (40 + 60 * k2) * big, new Color(c, 0.35f * fade));
                DrawArc(_to, (30 + 90 * k2) * big, 0, Mathf.Tau, 48, new Color(Colors.White, 0.8f * fade), 3, true);
                break;
            case Look2.Shadow:
                // Dark smoke closing in on the target.
                DrawCircle(_to, (110 - 60 * k2) * big, new Color(0.08f, 0.02f, 0.12f, 0.45f * fade));
                DrawArc(_to, (100 - 50 * k2) * big, 0, Mathf.Tau, 48, new Color(c, 0.8f * fade), 4, true);
                break;
            case Look2.Curse:
                // A sickly rune circle that turns and tightens.
                DrawCircle(_to, 90 * big, new Color(0.1f, 0.03f, 0.12f, 0.35f * fade));
                DrawStar(_to, (95 - 30 * k2) * big, t * 2.5f, 5, new Color(c, 0.85f * fade), 3);
                DrawArc(_to, (95 - 30 * k2) * big, 0, Mathf.Tau, 48, new Color(c, 0.6f * fade), 3, true);
                break;
            case Look2.Holy:
            case Look2.Heal:
            {
                // A shaft of light from above and a ring of gold (green for heals).
                float w = (_look == Look2.Holy ? 70 : 54) * big * (0.6f + 0.4f * fade);
                var top = new Vector2(_to.X, _to.Y - 600);
                DrawColoredPolygon(new[] { top - new Vector2(w * 0.4f, 0), top + new Vector2(w * 0.4f, 0), _to + new Vector2(w, 30), _to + new Vector2(-w, 30) },
                    new Color(c, 0.28f * fade));
                DrawArc(_to, (40 + 80 * k2) * big, 0, Mathf.Tau, 48, new Color(c, 0.9f * fade), 5, true);
                if (_look == Look2.Heal)
                    for (int i = 0; i < 3; i++)
                    {
                        var p = _to + new Vector2(-50 + i * 50, 20 - 90 * k2 - i * 18);
                        DrawRect(new Rect2(p - new Vector2(4, 12), new Vector2(8, 24)), new Color(c, fade));
                        DrawRect(new Rect2(p - new Vector2(12, 4), new Vector2(24, 8)), new Color(c, fade));
                    }
                break;
            }
            case Look2.Arcane:
                DrawStar(_to, (60 + 50 * k2) * big, -t * 3, 6, new Color(c, 0.9f * fade), 3);
                DrawArc(_to, (70 + 50 * k2) * big, 0, Mathf.Tau, 48, new Color(c, 0.6f * fade), 3, true);
                break;
            case Look2.Claw:
                for (int i = -1; i <= 1; i++) Slash(_to + new Vector2(i * 28, 0), 0.9f, k2, fade, big, 5);
                break;
            case Look2.Blunt:
                DrawArc(_to, (30 + 110 * k2) * big, 0, Mathf.Tau, 48, new Color(Colors.White, 0.9f * fade), 8 * fade + 2, true);
                break;
            case Look2.Bleed:
                Slash(_to, 0.7f, k2, fade, big, 7, new Color(0.9f, 0.1f, 0.1f));
                break;
            case Look2.Arrow:
                DrawCircle(_to, 30 * big * fade, new Color(Colors.White, 0.5f * fade));
                break;
            default:
                Slash(_to, 0.7f + _slashAngle, k2, fade, big, 6);
                Slash(_to + new Vector2(0, 18), 2.3f + _slashAngle, Mathf.Clamp(k2 * 1.4f - 0.2f, 0, 1), fade, big, 4);
                break;
        }
    }

    /// <summary>A quick white cut across the target, drawn growing then fading.</summary>
    private void Slash(Vector2 center, float angle, float k, float fade, float big, float width, Color? color = null)
    {
        var dir = Vector2.FromAngle(angle);
        float len = 150 * big;
        float grow = Mathf.Min(1, k * 3.5f);
        var a = center - dir * len / 2;
        var b = a + dir * len * grow;
        var col = color ?? Colors.White;
        DrawLine(a, b, new Color(col, 0.35f * fade), width * 3, true);
        DrawLine(a, b, new Color(col, fade), width, true);
    }

    private void DrawStar(Vector2 c, float r, float rot, int points, Color color, float width)
    {
        var pts = new Vector2[points + 1];
        int step = points == 6 ? 1 : 2;   // a pentagram for 5, a hexagon ring for 6
        for (int i = 0; i <= points; i++)
            pts[i] = c + Vector2.FromAngle(rot + (i * step % points) * Mathf.Tau / points - Mathf.Pi / 2) * r;
        Segments(pts, color, width);
    }

    /// <summary>A line through the points, drawn segment by segment (thick polylines can vanish on some GPUs).</summary>
    private void Segments(Vector2[] pts, Color color, float width)
    {
        for (int i = 1; i < pts.Length; i++) DrawLine(pts[i - 1], pts[i], color, width);
    }
}

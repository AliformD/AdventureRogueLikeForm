using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using Godot;

namespace AdventureRogueLikeGodot.Ui;

/// <summary>
/// Where item pictures come from and what colours they get.
/// Pictures: <c>assets/Items/Art/&lt;icon&gt;.png</c> (painted art, used as it is) or
/// <c>assets/Items/&lt;icon&gt;.png</c> (white silhouette, tinted here). See assets/Items/README.md.
/// </summary>
public static class ItemArt
{
    private static readonly Dictionary<string, (Texture2D tex, bool painted)> Cache = new();

    /// <summary>The picture for an icon name, and whether it is painted art (painted art is not tinted).</summary>
    public static (Texture2D tex, bool painted) Picture(string icon)
    {
        if (Cache.TryGetValue(icon, out var hit)) return hit;
        (Texture2D, bool) result;
        string art = $"res://assets/Items/Art/{icon}.png", plain = $"res://assets/Items/{icon}.png";
        if (ResourceLoader.Exists(art)) result = (GD.Load<Texture2D>(art), true);
        else if (ResourceLoader.Exists(plain)) result = (GD.Load<Texture2D>(plain), false);
        else result = (GD.Load<Texture2D>($"res://assets/Items/{ItemCatalog.UnknownIcon}.png"), false);
        Cache[icon] = result;
        return result;
    }

    /// <summary>Armor type colours: Cloth pale violet, Leather brown, Mail steel blue, Plate bright silver.</summary>
    public static Color ArmorColor(string? armorType) => (armorType ?? "").ToLowerInvariant() switch
    {
        "cloth" => Look.Rgb(200, 182, 230),
        "leather" => Look.Rgb(192, 138, 82),
        "mail" or "chainmail" => Look.Rgb(150, 178, 200),
        "plate" => Look.Rgb(238, 240, 242),
        _ => Look.Text,
    };

    /// <summary>One letter for the armor type badge (C, L, M, P), or "" when the item has none.</summary>
    public static string ArmorLetter(string? armorType) => string.IsNullOrEmpty(armorType) ? "" : armorType[..1].ToUpperInvariant();

    /// <summary>The colour a silhouette is tinted.</summary>
    public static Color Tint(ItemLook look)
    {
        if (look.ArmorType != null) return ArmorColor(look.ArmorType);
        return look.Kind switch
        {
            ItemKind.Weapon => Look.Rgb(205, 214, 222),
            ItemKind.Jewelry => Look.Rgb(240, 201, 90),
            ItemKind.Potion => look.Icon.Contains("mana") ? Look.Rgb(74, 155, 232) : Look.Rgb(224, 68, 58),
            ItemKind.Material => MaterialColor(look.Icon),
            _ => Look.Text,
        };
    }

    private static Color MaterialColor(string icon) => icon switch
    {
        "mat-essence" => Look.Rgb(212, 120, 255),
        "mat-gem" => Look.Rgb(95, 200, 255),
        "mat-herb" => Look.Rgb(111, 191, 58),
        "mat-hide" or "mat-wood" => Look.Rgb(176, 124, 74),
        "mat-cloth" => Look.Rgb(200, 182, 230),
        "mat-bone" or "mat-fang" or "mat-feather" => Look.Rgb(232, 220, 192),
        _ => Look.Rgb(185, 160, 122),   // scrap, ore, bars
    };

    /// <summary>Rarity glow strength: none for Common, a little for Uncommon, more for Rare, lots for Epic/Legendary.</summary>
    public static float Glow(string? rarity) => (rarity ?? "").ToLowerInvariant() switch
    {
        "uncommon" => 0.35f,
        "rare" => 0.6f,
        "epic" => 0.85f,
        "legendary" => 1f,
        _ => 0f,
    };
}

/// <summary>
/// One item square, like a WoW bag slot: cut corners, a border in the rarity colour (with a glow for rare and up),
/// the item's picture tinted by armor type, a C/L/M/P armor badge, a stack count, and a red wash when you can't use it.
/// With no item it draws an empty slot with an optional label ("Head").
/// </summary>
public partial class ItemIcon : Control
{
    private ItemLook? _look;
    private bool _blocked, _selected, _hover;
    private string _emptyLabel = "";

    public ItemIcon(int size = 64)
    {
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () => { _hover = true; QueueRedraw(); };
        MouseExited += () => { _hover = false; _dropHint = false; QueueRedraw(); };
    }

    public ItemLook? Item { get => _look; set { _look = value; QueueRedraw(); } }
    /// <summary>Red wash: you can't wear or use it.</summary>
    public bool Blocked { get => _blocked; set { _blocked = value; QueueRedraw(); } }
    /// <summary>Gold outline: the item you picked.</summary>
    public bool Selected { get => _selected; set { _selected = value; QueueRedraw(); } }
    /// <summary>Builds the hover box (a rich tooltip). TooltipText must also be set (any text) for it to show.</summary>
    public System.Func<Control>? TooltipBuilder { get; set; }

    // ── Clicks ──
    /// <summary>Left click (on release, and not after a drag).</summary>
    public System.Action? Clicked { get; set; }
    public System.Action? DoubleClicked { get; set; }
    public System.Action? RightClicked { get; set; }

    // ── Drag and drop ──
    // Done by hand rather than with Godot's built-in drag: that one could fail to start when the
    // mouse paused after the press, which felt broken. Here a drag starts once the mouse moves 8 px.

    /// <summary>What is being dragged right now (an item from the bag or the hero), or null.</summary>
    public static object? Dragging { get; private set; }
    /// <summary>The item you can drag out of this square (null = can't drag).</summary>
    public object? Payload { get; set; }
    /// <summary>Whether a dragged item may be dropped here.</summary>
    public System.Func<object, bool>? Accepts { get; set; }
    /// <summary>Called with the dropped item.</summary>
    public System.Action<object>? Dropped { get; set; }

    private static readonly System.Collections.Generic.List<ItemIcon> Targets = new();
    private static ItemIcon? _ghost;
    private bool _armed, _skipRelease;
    private Vector2 _pressAt;

    public override GodotObject? _MakeCustomTooltip(string forText) => TooltipBuilder?.Invoke();

    // No hover box while the button is held: a box popping up would steal the mouse and stop the drag.
    private string _savedTip = "";
    private void HideTip() { if (TooltipText.Length > 0) { _savedTip = TooltipText; TooltipText = ""; } }
    private void RestoreTip() { if (_savedTip.Length > 0) { TooltipText = _savedTip; _savedTip = ""; } }

    public override void _EnterTree() => Targets.Add(this);
    public override void _ExitTree()
    {
        Targets.Remove(this);
        if (Dragging != null && _armed && _ghost != null) { _ghost.QueueFree(); _ghost = null; Dragging = null; }   // screen closed mid-drag
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                if (mb.DoubleClick) { _armed = false; _skipRelease = true; DoubleClicked?.Invoke(); }
                else { _armed = true; _pressAt = mb.GlobalPosition; HideTip(); }
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
            {
                if (Dragging != null && _ghost != null) EndDrag(mb.GlobalPosition);
                else if (_skipRelease) _skipRelease = false;
                else if (_armed) Clicked?.Invoke();
                _armed = false;
                RestoreTip();
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
            {
                RightClicked?.Invoke();
                AcceptEvent();
            }
        }
        else if (e is InputEventMouseMotion mm && _armed && (mm.ButtonMask & MouseButtonMask.Left) != 0)
        {
            if (Dragging == null && Payload != null && _look != null && mm.GlobalPosition.DistanceTo(_pressAt) > 8)
                StartDrag();
            if (Dragging != null && _ghost != null)
            {
                _ghost.GlobalPosition = mm.GlobalPosition - _ghost.Size / 2;
                foreach (var t in Targets) t.SetDropHint(t.CanTake(mm.GlobalPosition));
            }
        }
    }

    private void StartDrag()
    {
        Dragging = Payload;
        _ghost = new ItemIcon((int)Size.X) { Item = _look, Modulate = new Color(1, 1, 1, 0.85f), MouseFilter = MouseFilterEnum.Ignore, TopLevel = true, ZIndex = 100 };
        GetViewport().AddChild(_ghost);
        Modulate = new Color(1, 1, 1, 0.4f);   // the square it came from fades while you drag
    }

    private void EndDrag(Vector2 at)
    {
        var item = Dragging!;
        Dragging = null;
        _ghost?.QueueFree();
        _ghost = null;
        Modulate = Colors.White;
        foreach (var t in Targets) t.SetDropHint(false);
        // Prefer a slot under the mouse; then a bigger drop area (like the whole hero).
        var target = Targets.FirstOrDefault(t => t != this && t.CanTake(at, item));
        if (target != null) { target.Dropped?.Invoke(item); return; }
        var zone = DropZone.All.FirstOrDefault(z => z.IsVisibleInTree() && z.GetGlobalRect().HasPoint(at) && z.Accepts?.Invoke(item) == true);
        zone?.Dropped?.Invoke(item);
    }

    private bool CanTake(Vector2 at, object? item = null)
    {
        item ??= Dragging;
        return item != null && Accepts != null && IsVisibleInTree() && GetGlobalRect().HasPoint(at) && Accepts(item);
    }

    private void SetDropHint(bool on)
    {
        if (on == _dropHint) return;
        _dropHint = on;
        QueueRedraw();
    }

    private bool _dropHint;

    /// <summary>Text shown in an empty slot.</summary>
    public string EmptyLabel { get => _emptyLabel; set { _emptyLabel = value; QueueRedraw(); } }

    public override void _Draw()
    {
        var s = Size;
        float cut = Mathf.Max(4, s.X * 0.13f);
        var shape = Corners(Vector2.Zero, s, cut);

        if (_look == null)
        {
            DrawColoredPolygon(shape, Look.Rgb(20, 16, 12));
            Outline(shape, _hover ? Look.Border : Look.Rgb(58, 50, 42), 2);
            if (_emptyLabel.Length > 0)
                DrawCentered(_emptyLabel, Look.BodyFont, (int)Mathf.Clamp(s.X * 0.19f, 11, 15), Look.Rgb(110, 96, 78), s.Y / 2 + 5);
            if (_selected) Outline(Corners(new Vector2(-3, -3), s + new Vector2(6, 6), cut + 1), Look.GoldLight, 2);
            if (_dropHint) DrawDropHint(shape);
            return;
        }

        var rarity = Look.RarityColor(_look.Rarity);
        if (string.Equals(_look.Rarity, "Common", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(_look.Rarity))
            rarity = Look.Rgb(157, 157, 157);   // grey frame for Common (white is too loud)

        // Dark inside, lighter at the top.
        DrawPolygon(shape, new[] { Look.Rgb(46, 37, 29), Look.Rgb(46, 37, 29), Look.Rgb(46, 37, 29), Look.Rgb(14, 11, 8),
                                   Look.Rgb(14, 11, 8), Look.Rgb(14, 11, 8), Look.Rgb(14, 11, 8), Look.Rgb(46, 37, 29) });

        // Rarity glow: soft rings inside the frame.
        float glow = ItemArt.Glow(_look.Rarity);
        if (glow > 0)
            for (int i = 1; i <= 6; i++)
            {
                float inset = i * s.X * 0.025f;
                var c = rarity; c.A = glow * 0.32f * (1f - i / 7f);
                Outline(Corners(new Vector2(inset, inset), s - new Vector2(inset * 2, inset * 2), Mathf.Max(2, cut - inset)), c, s.X * 0.035f);
            }

        // The picture.
        var (tex, painted) = ItemArt.Picture(_look.Icon);
        float pad = s.X * 0.14f;
        var tint = painted ? Colors.White : ItemArt.Tint(_look);
        DrawTextureRect(tex, new Rect2(pad + 1.5f, pad + 2f, s.X - pad * 2, s.Y - pad * 2), false, new Color(0, 0, 0, 0.6f));   // shadow
        DrawTextureRect(tex, new Rect2(pad, pad, s.X - pad * 2, s.Y - pad * 2), false, tint);

        if (_blocked) DrawColoredPolygon(shape, new Color(0.75f, 0.1f, 0.08f, 0.33f));

        // Frame: rarity colour, a bit brighter when the mouse is over it.
        Outline(shape, _hover ? rarity.Lightened(0.3f) : rarity, Mathf.Max(2, s.X * 0.035f));
        if (glow > 0.5f)
        {
            var outer = rarity; outer.A = 0.35f * glow;
            Outline(Corners(new Vector2(-2, -2), s + new Vector2(4, 4), cut + 1), outer, 2);
        }

        // Armor type badge, bottom left.
        string letter = ItemArt.ArmorLetter(_look.ArmorType);
        if (letter.Length > 0)
        {
            float b = Mathf.Clamp(s.X * 0.27f, 14, 22);
            var at = new Vector2(3, s.Y - b - 3);
            DrawColoredPolygon(Corners(at, new Vector2(b, b), 3), ItemArt.ArmorColor(_look.ArmorType));
            Outline(Corners(at, new Vector2(b, b), 3), new Color(0, 0, 0, 0.8f), 1);
            int fs = (int)(b * 0.72f);
            var font = Look.TitleFont;
            float w = font.GetStringSize(letter, HorizontalAlignment.Left, -1, fs).X;
            DrawString(font, new Vector2(at.X + (b - w) / 2, at.Y + b * 0.8f), letter, HorizontalAlignment.Left, -1, fs, Look.Rgb(20, 16, 12));
        }

        // Stack count, bottom right.
        if (_look.Count > 1)
        {
            int fs = (int)Mathf.Clamp(s.X * 0.26f, 12, 18);
            string n = _look.Count.ToString();
            var font = Look.BodyFont;
            float w = font.GetStringSize(n, HorizontalAlignment.Left, -1, fs).X;
            var pos = new Vector2(s.X - w - 5, s.Y - 5);
            DrawStringOutline(font, pos, n, HorizontalAlignment.Left, -1, fs, 4, Colors.Black);
            DrawString(font, pos, n, HorizontalAlignment.Left, -1, fs, Colors.White);
        }

        if (_selected) Outline(Corners(new Vector2(-3, -3), s + new Vector2(6, 6), cut + 1), Look.GoldLight, 2);
        if (_dropHint) DrawDropHint(shape);
    }

    /// <summary>"You can drop it here": a bright gold edge and a soft gold fill.</summary>
    private void DrawDropHint(Vector2[] shape)
    {
        DrawColoredPolygon(shape, new Color(1f, 0.84f, 0.45f, 0.18f));
        Outline(shape, Look.GoldLight, 3);
    }

    private void DrawCentered(string text, Font font, int size, Color color, float baseline)
    {
        float w = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        DrawString(font, new Vector2((Size.X - w) / 2, baseline), text, HorizontalAlignment.Left, -1, size, color);
    }

    /// <summary>An 8-point shape with cut corners.</summary>
    private static Vector2[] Corners(Vector2 at, Vector2 size, float c) => new[]
    {
        at + new Vector2(c, 0), at + new Vector2(size.X - c, 0), at + new Vector2(size.X, c), at + new Vector2(size.X, size.Y - c),
        at + new Vector2(size.X - c, size.Y), at + new Vector2(c, size.Y), at + new Vector2(0, size.Y - c), at + new Vector2(0, c),
    };

    // Separate lines (thick polylines can vanish on some graphics drivers).
    private void Outline(Vector2[] pts, Color color, float width)
    {
        for (int i = 0; i < pts.Length; i++) DrawLine(pts[i], pts[(i + 1) % pts.Length], color, width, true);
    }
}

/// <summary>An area you can drop a dragged item on (for example the whole hero picture).</summary>
public partial class DropZone : Control
{
    public static readonly List<DropZone> All = new();
    public System.Func<object, bool>? Accepts { get; set; }
    public System.Action<object>? Dropped { get; set; }

    public override void _EnterTree() => All.Add(this);
    public override void _ExitTree() => All.Remove(this);
}

using System;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Platform;
using Godot;

namespace AdventureRogueLikeGodot.Ui;

/// <summary>
/// The Ironforge look from the WinForms game (dark stone, gold trim, beveled buttons), as one Godot Theme
/// plus small helpers that make labels, buttons and panels. Every screen gets the look for free.
/// Colours are the same numbers as the old game's UITheme.
/// </summary>
public static class Look
{
    // ── Colours (UITheme in the WinForms game) ─────────────────────────────
    public static readonly Color Bg = Rgb(16, 13, 11);
    public static readonly Color Panel = Rgb(28, 23, 19);
    public static readonly Color Panel2 = Rgb(46, 38, 30);
    public static readonly Color Border = Rgb(138, 106, 50);
    public static readonly Color Gold = Rgb(214, 170, 80);
    public static readonly Color GoldLight = Rgb(255, 215, 122);
    public static readonly Color Text = Rgb(241, 227, 194);
    public static readonly Color TextDim = Rgb(155, 141, 112);
    public static readonly Color Red = Rgb(180, 40, 40);
    public static readonly Color RedLight = Rgb(231, 76, 60);
    public static readonly Color HpGreen = Rgb(39, 174, 96);
    public static readonly Color HpOrange = Rgb(230, 126, 34);
    public static readonly Color HpRed = Rgb(192, 57, 43);
    public static readonly Color ManaBlue = Rgb(52, 152, 219);
    public static readonly Color EnergyYellow = Rgb(243, 156, 18);
    public static readonly Color RageRed = Rgb(192, 57, 43);
    public static readonly Color WowYellow = Rgb(255, 209, 0);

    public static Color Rgb(int r, int g, int b) => Color.Color8((byte)r, (byte)g, (byte)b);

    /// <summary>WoW class colours (UiArt.ClassColor).</summary>
    public static Color ClassColor(string? className) => (className ?? "").Trim().ToLowerInvariant() switch
    {
        "warrior" => Rgb(198, 155, 109),
        "mage" => Rgb(63, 199, 235),
        "rogue" => Rgb(255, 244, 104),
        "monk" => Rgb(0, 255, 152),
        "priest" => Rgb(244, 244, 244),
        "shaman" => Rgb(42, 140, 255),
        "hunter" => Rgb(170, 211, 114),
        "warlock" => Rgb(135, 136, 238),
        "paladin" => Rgb(244, 140, 186),
        "druid" => Rgb(255, 124, 10),
        "necromancer" => Rgb(95, 211, 138),
        "berserker" => Rgb(224, 48, 60),
        "sorcerer" => Rgb(192, 96, 255),
        "cleric" => Rgb(255, 232, 160),
        "assassin" => Rgb(154, 138, 168),
        "archer" => Rgb(154, 184, 74),
        _ => Rgb(226, 174, 60),
    };

    /// <summary>Item rarity colours (Common white ... Legendary orange).</summary>
    public static Color RarityColor(string? rarity) => (rarity ?? "").ToLowerInvariant() switch
    {
        "uncommon" => Rgb(30, 255, 0),
        "rare" => Rgb(0, 112, 221),
        "epic" => Rgb(163, 53, 238),
        "legendary" => Rgb(255, 128, 0),
        _ => Colors.White,
    };

    // ── Fonts ─────────────────────────────────────────────────────────────
    private static Font? _title, _body;
    /// <summary>Cinzel: titles and headings.</summary>
    public static Font TitleFont => _title ??= GD.Load<FontFile>("res://assets/Fonts/Cinzel-Bold.ttf");
    /// <summary>Marcellus: everything else.</summary>
    public static Font BodyFont => _body ??= GD.Load<FontFile>("res://assets/Fonts/Marcellus-Regular.ttf");

    // ── Theme ─────────────────────────────────────────────────────────────
    private static Theme? _theme;

    /// <summary>The one theme set on the root node. Buttons are raised gold-trimmed stone; pressed ones sink in.</summary>
    public static Theme Theme => _theme ??= BuildTheme();

    private static Theme BuildTheme()
    {
        var t = new Theme { DefaultFont = BodyFont, DefaultFontSize = 22 };

        // Buttons: a bevel made from a lighter top/left edge and a darker bottom/right edge.
        t.SetStylebox("normal", "Button", Bevel(Panel2, raised: true));
        t.SetStylebox("hover", "Button", Bevel(Panel2.Lightened(0.12f), raised: true, border: GoldLight));
        t.SetStylebox("pressed", "Button", Bevel(Panel2.Darkened(0.25f), raised: false));
        t.SetStylebox("disabled", "Button", Bevel(Panel.Darkened(0.2f), raised: true, border: Border.Darkened(0.5f)));
        t.SetStylebox("focus", "Button", Outline(GoldLight));
        t.SetColor("font_color", "Button", Text);
        t.SetColor("font_hover_color", "Button", GoldLight);
        t.SetColor("font_pressed_color", "Button", Gold);
        t.SetColor("font_disabled_color", "Button", TextDim.Darkened(0.3f));
        t.SetColor("font_focus_color", "Button", GoldLight);
        t.SetFont("font", "Button", TitleFont);
        t.SetFontSize("font_size", "Button", 22);

        t.SetColor("font_color", "Label", Text);

        t.SetStylebox("panel", "PanelContainer", Box(Panel, Border, 2, 6));
        t.SetStylebox("panel", "Panel", Box(Panel, Border, 2, 6));

        var edit = Box(Bg, Border, 2, 4);
        edit.ContentMarginLeft = edit.ContentMarginRight = 12;
        edit.ContentMarginTop = edit.ContentMarginBottom = 6;
        t.SetStylebox("normal", "LineEdit", edit);
        t.SetStylebox("focus", "LineEdit", Outline(GoldLight));
        t.SetColor("font_color", "LineEdit", Text);
        t.SetColor("font_placeholder_color", "LineEdit", TextDim);
        t.SetColor("caret_color", "LineEdit", GoldLight);

        t.SetStylebox("normal", "RichTextLabel", Box(Bg.Lerp(Panel, 0.5f), Border.Darkened(0.3f), 1, 4, 10));
        t.SetColor("default_color", "RichTextLabel", Text);
        t.SetFontSize("normal_font_size", "RichTextLabel", 19);

        t.SetColor("font_color", "TooltipLabel", Text);
        // Small and narrow (see WrapTip), so a tip never covers half the screen.
        t.SetStylebox("panel", "TooltipPanel", Box(Bg, Gold, 1, 4, 8));
        t.SetFontSize("font_size", "TooltipLabel", 16);

        t.SetStylebox("panel", "PopupMenu", Box(Panel, Gold, 2, 4, 6));
        t.SetColor("font_color", "PopupMenu", Text);
        t.SetColor("font_hover_color", "PopupMenu", GoldLight);
        t.SetStylebox("hover", "PopupMenu", Box(Panel2, Panel2, 0, 2));

        t.SetStylebox("panel", "AcceptDialog", Box(Panel, Gold, 3, 6, 16));
        t.SetStylebox("embedded_border", "Window", Box(Panel, Gold, 3, 6));
        t.SetColor("title_color", "Window", GoldLight);

        t.SetStylebox("scroll", "VScrollBar", Box(Bg, Bg, 0, 4));
        t.SetStylebox("grabber", "VScrollBar", Box(Border, Border, 0, 4));
        return t;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderWidth, int radius, int margin = 8)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(borderWidth);
        s.SetCornerRadiusAll(radius);
        s.SetContentMarginAll(margin);
        return s;
    }

    private static StyleBoxFlat Bevel(Color bg, bool raised, Color? border = null)
    {
        var s = Box(bg, border ?? Border, 2, 5, 10);
        s.ContentMarginLeft = s.ContentMarginRight = 18;
        // Raised: light on top, shadow below. Pressed: the reverse, and nudged down.
        s.BorderWidthTop = raised ? 2 : 4;
        s.BorderWidthBottom = raised ? 5 : 2;
        s.ShadowColor = new Color(0, 0, 0, raised ? 0.55f : 0.2f);
        s.ShadowSize = raised ? 4 : 1;
        s.ShadowOffset = new Vector2(0, raised ? 3 : 1);
        return s;
    }

    private static StyleBoxFlat Outline(Color c)
    {
        var s = new StyleBoxFlat { DrawCenter = false, BorderColor = c };
        s.SetBorderWidthAll(2);
        s.SetCornerRadiusAll(5);
        return s;
    }

    // ── Widget helpers ────────────────────────────────────────────────────

    public static Label Label(string text, int size = 22, Color? color = null, bool title = false,
        HorizontalAlignment align = HorizontalAlignment.Left, bool wrap = false)
    {
        var l = new Label { Text = text, HorizontalAlignment = align };
        l.AddThemeFontSizeOverride("font_size", size);
        if (color.HasValue) l.AddThemeColorOverride("font_color", color.Value);
        if (title) l.AddThemeFontOverride("font", TitleFont);
        if (wrap) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }

    /// <summary>
    /// Breaks long tooltip lines (Godot tooltips never wrap on their own, so a long spell text made one
    /// tooltip as wide as the screen). Keeps the line breaks already in the text.
    /// </summary>
    public static string WrapTip(string? text, int maxChars = 52)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new System.Text.StringBuilder();
        foreach (var line in text.Split('\n'))
        {
            if (sb.Length > 0) sb.Append('\n');
            int lineLen = 0;
            foreach (var word in line.Split(' '))
            {
                if (lineLen > 0 && lineLen + 1 + word.Length > maxChars) { sb.Append('\n'); lineLen = 0; }
                else if (lineLen > 0) { sb.Append(' '); lineLen++; }
                sb.Append(word);
                lineLen += word.Length;
            }
        }
        return sb.ToString();
    }

    public static Button Button(string text, Action onPressed, int minWidth = 260, int height = 58, int fontSize = 22)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(minWidth, height) };
        b.AddThemeFontSizeOverride("font_size", fontSize);
        b.Pressed += () => GameAudio.Instance?.Play(SoundRole.MenuButtonClick);
        b.Pressed += onPressed;
        return b;
    }

    /// <summary>A gold-trimmed panel holding a vertical stack; returns the panel and the stack to fill.</summary>
    public static (PanelContainer panel, VBoxContainer box) Window(int separation = 14, int padding = 24)
    {
        var p = new PanelContainer();
        var style = Box(Panel, Border, 3, 8, padding);
        style.ShadowColor = new Color(0, 0, 0, 0.6f);
        style.ShadowSize = 12;
        p.AddThemeStyleboxOverride("panel", style);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", separation);
        p.AddChild(v);
        return (p, v);
    }

    public static HBoxContainer Row(int separation = 14, BoxContainer.AlignmentMode align = BoxContainer.AlignmentMode.Begin)
    {
        var h = new HBoxContainer { Alignment = align };
        h.AddThemeConstantOverride("separation", separation);
        return h;
    }

    public static VBoxContainer Column(int separation = 12, BoxContainer.AlignmentMode align = BoxContainer.AlignmentMode.Begin)
    {
        var v = new VBoxContainer { Alignment = align };
        v.AddThemeConstantOverride("separation", separation);
        return v;
    }

    /// <summary>A white line icon from assets/Icons, tinted.</summary>
    public static TextureRect Icon(string name, int size, Color tint)
    {
        var path = $"res://assets/Icons/{name}.png";
        if (!ResourceLoader.Exists(path)) path = "res://assets/Icons/swords.png";
        return new TextureRect
        {
            Texture = GD.Load<Texture2D>(path),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(size, size),
            Modulate = tint,
        };
    }

    /// <summary>The class emblem icon name (falls back to crossed swords).</summary>
    public static string ClassIcon(string? className)
    {
        var name = (className ?? "").Trim().ToLowerInvariant();
        return ResourceLoader.Exists($"res://assets/Icons/{name}.png") ? name : "swords";
    }

    /// <summary>The dark stone background every screen sits on.</summary>
    public static Control Backdrop()
    {
        var root = new Control();
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.MouseFilter = Control.MouseFilterEnum.Ignore;
        var bg = new ColorRect { Color = Bg, MouseFilter = Control.MouseFilterEnum.Ignore };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(bg);
        var stone = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://assets/Textures/stone.png"),
            StretchMode = TextureRect.StretchModeEnum.Tile,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Modulate = new Color(0.35f, 0.3f, 0.26f, 0.55f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        stone.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(stone);
        return root;
    }

    /// <summary>Wraps a control so it sits in the middle of the screen.</summary>
    public static CenterContainer Centered(Control inner)
    {
        var c = new CenterContainer();
        c.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        c.AddChild(inner);
        return c;
    }

    /// <summary>A spacer that pushes neighbours apart in a box.</summary>
    public static Control Spacer(int height = 0, bool expand = false)
    {
        var c = new Control { CustomMinimumSize = new Vector2(0, height) };
        if (expand) { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; c.SizeFlagsVertical = Control.SizeFlags.ExpandFill; }
        return c;
    }
}

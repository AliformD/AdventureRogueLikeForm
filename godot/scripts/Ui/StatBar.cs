using Godot;

namespace AdventureRogueLikeGodot.Ui;

/// <summary>
/// A health or resource bar. Changes slide smoothly (a tween), and a pale "chip" shows how much
/// was just lost before it catches up, like a fighting game.
/// </summary>
public partial class StatBar : Control
{
    private readonly ColorRect _back = new();
    private readonly ColorRect _chip = new();
    private readonly ColorRect _fill = new();
    private readonly Label _text;
    private Color _color;
    private bool _colorByHealth;
    private int _value, _max = 1;
    private string _name = "";
    private Tween? _tween;

    public StatBar(Color color, int height = 30, bool colorByHealth = false)
    {
        _color = color;
        _colorByHealth = colorByHealth;
        CustomMinimumSize = new Vector2(200, height);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _back.Color = new Color(0, 0, 0, 0.65f);
        _chip.Color = new Color(1f, 0.92f, 0.75f, 0.85f);
        foreach (var r in new[] { _back, _chip, _fill }) { r.MouseFilter = MouseFilterEnum.Ignore; AddChild(r); }
        _text = Look.Label("", height >= 28 ? 18 : 15, Colors.White, align: HorizontalAlignment.Center);
        _text.VerticalAlignment = VerticalAlignment.Center;
        _text.AddThemeColorOverride("font_outline_color", Colors.Black);
        _text.AddThemeConstantOverride("outline_size", 5);
        AddChild(_text);
        Resized += Layout;
    }

    public void SetColor(Color c) { _color = c; _fill.Color = c; }

    /// <summary>Sets the bar at once (no animation).</summary>
    public void Set(int value, int max, string name = "")
    {
        _tween?.Kill();
        _value = value; _max = System.Math.Max(1, max); _name = name;
        Layout();
        _chip.Size = _fill.Size;
    }

    /// <summary>Slides the bar to a new value over <paramref name="seconds"/>.</summary>
    public void AnimateTo(int value, int max, float seconds = 0.35f, string? name = null)
    {
        _tween?.Kill();
        if (name != null) _name = name;   // a Druid's bar changes name with its form
        int from = _value;
        _max = System.Math.Max(1, max);
        _value = value;
        UpdateText();
        float target = Width(value);
        _tween = CreateTween().SetParallel();
        _tween.TweenProperty(_fill, "size:x", target, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        if (value < from)
            _tween.TweenProperty(_chip, "size:x", target, seconds * 1.6f).SetDelay(seconds * 0.6f);   // the chip lingers
        else
            _chip.Size = new Vector2(target, Size.Y);
        if (_colorByHealth) _fill.Color = HealthColor(value, _max);
    }

    private float Width(int value) => Size.X * Mathf.Clamp((float)value / _max, 0f, 1f);

    private void Layout()
    {
        _back.Size = Size;
        _fill.Position = _chip.Position = Vector2.Zero;
        _fill.Size = new Vector2(Width(_value), Size.Y);
        _chip.Size = new Vector2(System.Math.Max(_chip.Size.X, 0), Size.Y);
        _fill.Color = _colorByHealth ? HealthColor(_value, _max) : _color;
        _text.Size = Size;
        UpdateText();
    }

    private void UpdateText() => _text.Text = string.IsNullOrEmpty(_name) ? $"{_value} / {_max}" : $"{_name}  {_value} / {_max}";

    public static Color HealthColor(int value, int max)
    {
        float pct = (float)value / System.Math.Max(1, max);
        return pct > 0.5f ? Look.HpGreen : pct > 0.25f ? Look.HpOrange : Look.HpRed;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Look.Border, filled: false, width: 2);
    }
}

using Godot;

namespace AdventureRogueLikeGodot.Ui;

/// <summary>Simple list rows for the town screens (shop, spell book...): a dark strip with cells side by side.</summary>
public static class ListRows
{
    /// <summary>A scrolling list area that fills the space; add rows to the returned box.</summary>
    public static (ScrollContainer scroll, VBoxContainer box) Scroll()
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var box = Look.Column(6);
        box.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(box);
        return (scroll, box);
    }

    /// <summary>One row. Returns the row's inner HBox to add cells to.</summary>
    public static HBoxContainer Row(VBoxContainer list, string tooltip = "")
    {
        var panel = new PanelContainer { TooltipText = Look.WrapTip(tooltip), MouseFilter = Control.MouseFilterEnum.Pass };
        panel.AddThemeStyleboxOverride("panel", Look.Box(Look.Panel2.Darkened(0.25f), Look.Border.Darkened(0.4f), 1, 4, 8));
        var row = Look.Row(12);
        row.MouseFilter = Control.MouseFilterEnum.Pass;
        panel.AddChild(row);
        list.AddChild(panel);
        return row;
    }

    /// <summary>A text cell. width 0 = take the free space.</summary>
    public static Label Cell(HBoxContainer row, string text, int width, Color color, int size = 20)
    {
        var l = Look.Label(text, size, color);
        l.VerticalAlignment = VerticalAlignment.Center;
        l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        l.MouseFilter = Control.MouseFilterEnum.Pass;
        if (width > 0) l.CustomMinimumSize = new Vector2(width, 0);
        else { l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; l.CustomMinimumSize = new Vector2(80, 0); }
        row.AddChild(l);
        return l;
    }

    /// <summary>A small item picture (rarity frame, armor type) at the start of a row.</summary>
    public static ItemIcon Item(HBoxContainer row, object item, AdventureRogueLikeForm.Logic.Character? player = null, int size = 46)
    {
        var icon = new ItemIcon(size) { Item = AdventureRogueLikeForm.Logic.ItemCatalog.LookOf(item), MouseFilter = Control.MouseFilterEnum.Pass };
        if (player != null && item is AdventureRogueLikeForm.Logic.GearItem g) icon.Blocked = g.CannotEquipReason(player) != null;
        row.AddChild(icon);
        return icon;
    }

    public static Button Button(HBoxContainer row, string text, System.Action onPressed, int width = 150, bool enabled = true)
    {
        var b = Look.Button(text, onPressed, width, 42, 17);
        b.Disabled = !enabled;
        row.AddChild(b);
        return b;
    }

    /// <summary>A small gold section header inside a list.</summary>
    public static void Header(VBoxContainer list, string text)
    {
        var l = Look.Label(text, 22, Look.Gold, title: true);
        l.CustomMinimumSize = new Vector2(0, 40);
        l.VerticalAlignment = VerticalAlignment.Bottom;
        list.AddChild(l);
    }
}

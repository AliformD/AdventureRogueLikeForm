using System.Linq;
using AdventureRogueLikeForm.Logic;
using Godot;

namespace AdventureRogueLikeGodot.Ui;

/// <summary>
/// The hover box for an item, WoW style: name in its rarity colour, type line, stats.
/// For gear in your bag it also shows what you wear in that slot now, side by side, and
/// "If you swap" with gains in green and losses in red.
/// </summary>
public static class ItemTooltip
{
    private static readonly Color Gain = Look.Rgb(95, 211, 95), Loss = Look.Rgb(224, 90, 74);

    public static Control For(object item, Character player) => item switch
    {
        GearItem g => Gear(g, player),
        ConsumableItem c => Simple(ItemCatalog.LookOf(c), c.Description, "Right-click to drink."),
        _ => Simple(ItemCatalog.LookOf(item), "", ""),
    };

    public static Control ForMaterial(string name, int count)
    {
        var look = ItemCatalog.MaterialLook(name, count);
        var d = ItemCatalog.Find(name);
        return Simple(look with { Name = $"{look.Name}  x{count}" }, d?.Description ?? "A crafting material.", "Doesn't use bag space.");
    }

    private static Control Gear(GearItem item, Character p)
    {
        bool worn = p.EquippedGear.Contains(item);
        var row = Look.Row(14);
        row.AddChild(Card(item, p, worn ? "EQUIPPED" : "IN YOUR BAG", showWhy: !worn));
        if (worn) return Wrap(row);

        var current = GearCompare.EquippedInSlot(p, item);
        row.AddChild(new VSeparator());
        var right = Look.Column(4);
        if (current != null) right.AddChild(Card(current, p, "EQUIPPED NOW", showWhy: false));
        else right.AddChild(Line($"Your {SlotName(item.Slot)} slot is empty.", 15, Look.TextDim));

        right.AddChild(new HSeparator());
        right.AddChild(Line("IF YOU SWAP", 12, Look.TextDim));
        var changes = GearCompare.Changes(item, current);
        if (changes.Count == 0) right.AddChild(Line("No change", 16, Look.TextDim));
        foreach (var (stat, change) in changes)
            right.AddChild(Line($"{(change > 0 ? "+" : "")}{change} {stat}", 16, change > 0 ? Gain : Loss));
        row.AddChild(right);
        return Wrap(row);
    }

    private static Control Card(GearItem g, Character p, string header, bool showWhy)
    {
        var look = ItemCatalog.LookOf(g);
        var col = Look.Column(2);
        col.CustomMinimumSize = new Vector2(240, 0);
        col.AddChild(Line(header, 12, Look.TextDim));
        var name = Line(g.ItemName, 17, Look.RarityColor(g.Rarity), title: true);
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        name.CustomMinimumSize = new Vector2(240, 0);
        col.AddChild(name);
        string type = look.ArmorType != null ? $"{look.ArmorType} {SlotName(g.Slot)}"
                    : g.IsWeapon ? (g.WeaponType ?? "Weapon") : SlotName(g.Slot);
        col.AddChild(Line($"{g.Rarity}  ·  {type}  ·  Level {g.LevelRequired}", 14, Look.TextDim));
        string? why = showWhy ? g.CannotEquipReason(p) : null;
        if (why != null) col.AddChild(Line($"✗ {why}", 15, Loss));
        if (g.Armor > 0) col.AddChild(Line($"Armor {g.Armor}", 16, Look.Text));
        foreach (var s in g.Stats.Where(s => !string.IsNullOrWhiteSpace(s.Stat) && s.Value is not null))
            col.AddChild(Line($"{s.Stat} +{s.Value}", 16, Look.Text));
        if (g.GemSlots > 0) col.AddChild(Line($"Gem slots: {g.GemSlots}", 14, Look.TextDim));
        return col;
    }

    private static Control Simple(ItemLook look, string description, string hint)
    {
        var col = Look.Column(2);
        col.AddChild(Line(look.Name, 17, look.Kind == ItemKind.Potion || look.Kind == ItemKind.Material ? Look.RarityColor(look.Rarity) : Look.Text, title: true));
        col.AddChild(Line($"{look.Rarity} {look.Kind}", 14, Look.TextDim));
        if (description.Length > 0)
        {
            var d = Line(description, 16, Look.Text);
            d.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            d.CustomMinimumSize = new Vector2(260, 0);
            col.AddChild(d);
        }
        if (hint.Length > 0) col.AddChild(Line(hint, 14, Look.TextDim));
        return Wrap(col);
    }

    private static Control Wrap(Control inner)
    {
        var m = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) m.AddThemeConstantOverride($"margin_{side}", 4);
        m.AddChild(inner);
        return m;
    }

    private static Label Line(string text, int size, Color color, bool title = false)
    {
        var l = Look.Label(text, size, color, title: title);
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        return l;
    }

    /// <summary>The slot name shown to the player ("Pants" reads as Legs).</summary>
    public static string SlotName(string? slot) => slot == "Pants" ? "Legs" : slot ?? "";
}

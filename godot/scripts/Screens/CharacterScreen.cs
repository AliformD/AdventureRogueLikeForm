using System;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// The character sheet (two tabs, like the WinForms game):
/// Character = what you wear and your stats (hover a stat to learn what it does);
/// Inventory = your bag (equip, use, delete; hover gear to compare).
/// </summary>
public partial class CharacterScreen : Screen
{
    private readonly Func<Screen> _back;
    private readonly bool _bag;
    private readonly string? _message;
    private readonly InventoryController _inv = new();

    public CharacterScreen(Func<Screen> back, bool bag = false, string? message = null)
    {
        _back = back; _bag = bag; _message = message;
    }

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run;
        if (run == null) { Game.ShowScreen(new StartScreen()); return; }
        var p = run.Player;

        var (panel, box) = Look.Window(10, 28);
        panel.CustomMinimumSize = new Vector2(1500, 940);

        var tabs = Look.Row(12, BoxContainer.AlignmentMode.Center);
        var tChar = Look.Button("Character", () => Game.ShowScreen(new CharacterScreen(_back, false)), 260, 50, 20);
        var tBag = Look.Button("Inventory", () => Game.ShowScreen(new CharacterScreen(_back, true)), 260, 50, 20);
        var current = _bag ? tBag : tChar;
        current.Disabled = true;   // the tab you are on: can't be pressed, but shown bright
        current.AddThemeColorOverride("font_disabled_color", Look.GoldLight);
        tabs.AddChild(tChar); tabs.AddChild(tBag);
        box.AddChild(tabs);

        var head = Look.Row(16, BoxContainer.AlignmentMode.Center);
        head.AddChild(Look.Icon(Look.ClassIcon(p.ClassType), 56, Look.ClassColor(p.ClassType)));
        head.AddChild(Look.Label($"{p.Name}  ·  Level {p.Level} {p.ClassType}", 32, Look.GoldLight, title: true));
        box.AddChild(head);
        var msg = Look.Label(_message ?? "", 19, Look.HpGreen, align: HorizontalAlignment.Center);
        msg.CustomMinimumSize = new Vector2(0, 26);
        box.AddChild(msg);

        if (_bag) BuildBag(box, p); else BuildSheet(box, run, p);

        var bottom = Look.Row(0, BoxContainer.AlignmentMode.Center);
        bottom.AddChild(Look.Button("Done", () => Game.ShowScreen(_back()), 300, 56));
        box.AddChild(bottom);
        AddChild(Look.Centered(panel));
    }

    // ── Character tab ──

    private void BuildSheet(VBoxContainer box, GameRun run, Character p)
    {
        var cols = Look.Row(30);
        cols.SizeFlagsVertical = SizeFlags.ExpandFill;
        box.AddChild(cols);

        // Worn gear
        var gearCol = Look.Column(6);
        gearCol.CustomMinimumSize = new Vector2(640, 0);
        var (scroll, list) = ListRows.Scroll();
        gearCol.AddChild(Look.Label("Equipped", 24, Look.Gold, title: true));
        gearCol.AddChild(scroll);
        cols.AddChild(gearCol);
        var worn = p.EquippedGear.OrderBy(g => g.Slot.ToString()).ToList();
        if (worn.Count == 0) list.AddChild(Look.Label("You aren't wearing any gear yet.", 19, Look.TextDim));
        foreach (var g in worn)
        {
            var row = ListRows.Row(list, ItemText.Tooltip(g, p));
            ListRows.Item(row, g);
            ListRows.Cell(row, g.Slot.ToString(), 110, Look.TextDim, 18);
            ListRows.Cell(row, g.ItemName, 0, Look.RarityColor(g.Rarity));
            ListRows.Button(row, "Unequip", () => Act(() => _inv.UnequipGear(p, g), SoundRole.EquipGear, $"Took off {g.ItemName}."), 130);
        }

        // Stats: four small panels, two by two
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 24);
        grid.AddThemeConstantOverride("v_separation", 18);
        cols.AddChild(grid);
        bool atCap = p.MaxLevel > 0 && p.Level >= p.MaxLevel;
        foreach (var (title, rows) in CharacterStats.Panels)
        {
            var col = Look.Column(4);
            col.CustomMinimumSize = new Vector2(370, 0);
            col.AddChild(Look.Label(title, 22, Look.Gold, title: true));
            foreach (var name in rows)
            {
                var (label, value, rating) = CharacterStats.Row(name, p, run, atCap);
                var r = Look.Row(8);
                r.TooltipText = Look.WrapTip(StatExplainer.Explain(name, p));
                r.MouseFilter = MouseFilterEnum.Stop;
                var l = Look.Label(label, 20, Look.Text);
                l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                l.MouseFilter = MouseFilterEnum.Pass;
                var v = Look.Label(rating.Length > 0 ? $"{value}  ({rating})" : value, 20, Look.GoldLight);
                v.MouseFilter = MouseFilterEnum.Pass;
                r.AddChild(l); r.AddChild(v);
                col.AddChild(r);
            }
            grid.AddChild(col);
        }
    }

    // ── Inventory tab ──

    private void BuildBag(VBoxContainer box, Character p)
    {
        box.AddChild(Look.Label($"Bag: {p.Bag.Count} items  ·  Gold: {p.GoldCoins}", 20, Look.TextDim, align: HorizontalAlignment.Center));
        var (scroll, list) = ListRows.Scroll();
        box.AddChild(scroll);

        var gear = p.Bag.OfType<GearItem>().ToList();
        var items = p.Bag.OfType<ConsumableItem>().ToList();
        ListRows.Header(list, "Gear");
        if (gear.Count == 0) list.AddChild(Look.Label("No spare gear.", 19, Look.TextDim));
        foreach (var g in gear)
        {
            var row = ListRows.Row(list, ItemText.Tooltip(g, p));
            ListRows.Item(row, g, p);
            ListRows.Cell(row, g.ItemName, 0, Look.RarityColor(g.Rarity));
            ListRows.Cell(row, $"{g.Rarity} {g.Slot}", 260, Look.TextDim, 18);
            string? why = g.CannotEquipReason(p);
            var equip = ListRows.Button(row, why == null ? "Equip" : "Can't wear", () => Act(() => _inv.EquipGear(p, g), SoundRole.EquipGear, $"Equipped {g.ItemName}."), 170, why == null);
            if (why != null) equip.TooltipText = Look.WrapTip(why);
            ListRows.Button(row, "Delete", () => Game.Confirm($"Delete \"{g.ItemName}\"?\nThis cannot be undone.",
                () => Act(() => { _inv.DeleteGear(p, g); return new InventoryActionResult { Success = true }; }, null, $"Deleted {g.ItemName}.")), 120);
        }
        ListRows.Header(list, "Potions and items");
        if (items.Count == 0) list.AddChild(Look.Label("No potions or items.", 19, Look.TextDim));
        foreach (var c in items)
        {
            var row = ListRows.Row(list, $"{c.ItemName}\n{c.Description}");
            ListRows.Item(row, c);
            ListRows.Cell(row, c.DisplayName, 0, c.ItemType == ConsumableType.HealthPotion ? Look.HpGreen : Look.ManaBlue);
            ListRows.Cell(row, c.Description, 420, Look.TextDim, 18);
            ListRows.Button(row, "Use", () => Act(() => _inv.UseConsumable(p, c), SoundRole.UseConsumable, $"Used {c.ItemName}."), 120);
            ListRows.Button(row, "Delete", () => Game.Confirm($"Delete \"{c.DisplayName}\"?\nThis cannot be undone.",
                () => Act(() => { _inv.DeleteConsumable(p, c); return new InventoryActionResult { Success = true }; }, null, $"Deleted {c.ItemName}.")), 120);
        }
    }

    private void Act(Func<InventoryActionResult> action, SoundRole? sound, string message)
    {
        var result = action();
        if (sound.HasValue) Platform.GameAudio.Instance?.Play(sound.Value);
        Game.ShowScreen(new CharacterScreen(_back, _bag, result.Message.Length > 0 ? result.Message : message));
    }
}

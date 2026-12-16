using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// The hero screen: character and inventory together, like WoW or Path of Exile.
/// Left: stats (hover to learn what they do). Middle: your hero with the gear slots where they go on the body.
/// Right: the backpack as a grid of item icons, and your crafting materials.
/// Click an item to pick it. Drag gear onto the hero (or double-click it) to wear it; drag worn gear back to the bag
/// (or double-click it) to take it off. Right-click or double-click a potion to drink it. Hover to compare.
/// Design: design/inventory/hero-screen.md (project files).
/// </summary>
public partial class HeroScreen : Screen
{
    /// <summary>The game's gear slots, where they sit on the hero (x, y inside the hero box), and the label for an empty slot.</summary>
    public static readonly (string Slot, string Label, Vector2 At)[] DollSlots =
    {
        ("Helm",   "Head",   new Vector2(199, 16)),
        ("Chest",  "Chest",  new Vector2(56, 150)),
        ("Weapon", "Weapon", new Vector2(342, 150)),
        ("Gloves", "Hands",  new Vector2(26, 296)),
        ("Ring",   "Ring",   new Vector2(372, 296)),
        ("Pants",  "Legs",   new Vector2(56, 442)),
        ("Boots",  "Feet",   new Vector2(342, 476)),
    };

    private const int BagColumns = 9, BagSlot = 64, DollSlot = 72;
    private enum Filter { All, Gear, Potions }

    private readonly Func<Screen> _back;
    private readonly InventoryController _inv = new();
    private string _message;
    private bool _messageBad;
    private Filter _filter = Filter.All;
    private object? _picked;
    private VBoxContainer _root = null!;

    public HeroScreen(Func<Screen> back, string? message = null)
    {
        _back = back;
        _message = message ?? "";
    }

    public override void Build()
    {
        AddBackdrop();
        if (Session.Run == null) { Game.ShowScreen(new StartScreen()); return; }
        var (panel, box) = Look.Window(10, 26);
        panel.CustomMinimumSize = new Vector2(1640, 960);
        _root = box;
        AddChild(Look.Centered(panel));
        Rebuild();
    }

    /// <summary>Builds the window again after the current input event is done (safe to call from a click on an item).</summary>
    private void Refresh() => Callable.From(Rebuild).CallDeferred();

    /// <summary>Builds everything inside the window again (after equipping, using, deleting...).</summary>
    private void Rebuild()
    {
        foreach (var c in _root.GetChildren()) { _root.RemoveChild(c); c.QueueFree(); }
        var run = Session.Run!;
        var p = run.Player;
        if (_picked != null && !p.Bag.Contains(_picked) && !p.EquippedGear.Contains(_picked)) _picked = null;

        // Title row: emblem, name, gold and bag space.
        var head = Look.Row(14);
        head.AddChild(Look.Icon(Look.ClassIcon(p.ClassType), 52, Look.ClassColor(p.ClassType)));
        head.AddChild(Look.Label($"{p.Name}  ·  Level {p.Level} {p.ClassType}", 32, Look.GoldLight, title: true));
        head.AddChild(Look.Spacer(expand: true));
        head.AddChild(Look.Label($"Gold {p.GoldCoins}   ·   Bag {p.Bag.Count} / {p.InventorySize}", 21, Look.Gold));
        _root.AddChild(head);

        var cols = Look.Row(26);
        cols.SizeFlagsVertical = SizeFlags.ExpandFill;
        _root.AddChild(cols);
        cols.AddChild(BuildStats(run, p));
        cols.AddChild(BuildHero(p));
        cols.AddChild(BuildBag(p));

        var msg = Look.Label(_message.Length > 0 ? _message
                : "Drag gear onto your hero to wear it, or back to the bag to take it off  ·  Double-click works too  ·  Right-click a potion to drink it",
            18, _message.Length == 0 ? Look.TextDim : _messageBad ? Look.RedLight : Look.HpGreen, align: HorizontalAlignment.Center);
        msg.CustomMinimumSize = new Vector2(0, 26);
        _root.AddChild(msg);

        var bottom = Look.Row(0, BoxContainer.AlignmentMode.Center);
        bottom.AddChild(Look.Button("Done", () => Game.ShowScreen(_back()), 300, 56));
        _root.AddChild(bottom);
    }

    // ── Left: stats ──

    private Control BuildStats(GameRun run, Character p)
    {
        var col = Look.Column(6);
        col.CustomMinimumSize = new Vector2(350, 0);
        col.AddChild(Look.Label("Stats", 22, Look.Gold, title: true));
        var (scroll, list) = ListRows.Scroll();
        col.AddChild(scroll);

        list.AddChild(StatRow("Health", $"{p.Hp} / {p.MaxHp}", ""));
        list.AddChild(StatRow(p.ResourceName, $"{p.Mana} / {p.MaxMana}", ""));
        bool atCap = p.MaxLevel > 0 && p.Level >= p.MaxLevel;
        foreach (var (title, rows) in CharacterStats.Panels)
        {
            var t = Look.Label(title, 18, Look.Gold, title: true);
            t.CustomMinimumSize = new Vector2(0, 32);
            t.VerticalAlignment = VerticalAlignment.Bottom;
            list.AddChild(t);
            foreach (var name in rows)
            {
                var (label, value, rating) = CharacterStats.Row(name, p, run, atCap);
                list.AddChild(StatRow(label, rating.Length > 0 ? $"{value}  ({rating})" : value, StatExplainer.Explain(name, p)));
            }
        }
        return col;
    }

    private static Control StatRow(string label, string value, string tip)
    {
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        if (tip.Length > 0) panel.TooltipText = Look.WrapTip(tip);
        var line = Look.Box(Colors.Transparent, Look.Border.Darkened(0.55f), 0, 0, 3);
        line.BorderWidthBottom = 1;
        line.ContentMarginLeft = line.ContentMarginRight = 6;
        panel.AddThemeStyleboxOverride("panel", line);
        var r = Look.Row(8);
        var l = Look.Label(label, 18, Look.Text);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.MouseFilter = MouseFilterEnum.Pass;
        var v = Look.Label(value, 18, Look.GoldLight);
        v.MouseFilter = MouseFilterEnum.Pass;
        r.AddChild(l); r.AddChild(v);
        panel.AddChild(r);
        return panel;
    }

    // ── Middle: the hero with gear slots on the body ──

    private Control BuildHero(Character p)
    {
        var col = Look.Column(8);
        col.AddChild(Look.Label("Equipped", 22, Look.Gold, title: true));

        var frame = new PanelContainer { CustomMinimumSize = new Vector2(470, 590) };
        var bg = Look.Box(Look.Rgb(24, 19, 15), Look.Rgb(74, 68, 61), 1, 0, 0);
        frame.AddThemeStyleboxOverride("panel", bg);
        // Drop bag gear anywhere on the hero to wear it.
        var stage = new DropZone
        {
            CustomMinimumSize = new Vector2(470, 590), MouseFilter = MouseFilterEnum.Pass,
            Accepts = o => o is GearItem g && p.Bag.Contains(g),
            Dropped = o => Activate(o, p),
        };
        frame.AddChild(stage);

        // Soft light behind the hero, then the hero's silhouette.
        var glow = new TextureRect
        {
            Texture = RadialGlow(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Position = new Vector2(35, 20), Size = new Vector2(400, 560), Modulate = new Color(1, 0.78f, 0.5f, 0.22f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        stage.AddChild(glow);
        var (doll, _) = ItemArt.Picture("doll");
        stage.AddChild(new TextureRect
        {
            Texture = doll, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(95, 60), Size = new Vector2(280, 510), Modulate = Look.Rgb(78, 62, 48),
            MouseFilter = MouseFilterEnum.Ignore,
        });

        foreach (var (slot, label, at) in DollSlots)
        {
            var worn = p.EquippedGear.FirstOrDefault(g => string.Equals(g.Slot, slot, StringComparison.OrdinalIgnoreCase));
            var icon = new ItemIcon(DollSlot)
            {
                Position = at,
                Accepts = o => o is GearItem g && p.Bag.Contains(g) && string.Equals(g.Slot, slot, StringComparison.OrdinalIgnoreCase),
                Dropped = o => Activate(o, p),
            };
            if (worn != null)
            {
                icon.Item = ItemCatalog.LookOf(worn);
                icon.Selected = ReferenceEquals(worn, _picked);
                icon.Payload = worn;
                icon.TooltipText = worn.ItemName;
                icon.TooltipBuilder = () => ItemTooltip.For(worn, p);
                Hook(icon, worn, p);
            }
            else icon.TooltipText = $"{label}: nothing worn. Drag {label.ToLowerInvariant()} gear here.";
            stage.AddChild(icon);
            var name = Look.Label(label, 14, Look.TextDim, align: HorizontalAlignment.Center);
            name.Position = at + new Vector2(-14, DollSlot + 1);
            name.Size = new Vector2(DollSlot + 28, 18);
            name.MouseFilter = MouseFilterEnum.Ignore;
            stage.AddChild(name);
        }
        col.AddChild(frame);

        int armor = p.EquippedGear.Sum(g => g.Armor);
        col.AddChild(Look.Label($"Armor from gear: {armor}   ·   Pieces worn: {p.EquippedGear.Count} / {DollSlots.Length}", 16, Look.TextDim, align: HorizontalAlignment.Center));
        return col;
    }

    private static Texture2D? _glow;
    private static Texture2D RadialGlow()
    {
        if (_glow != null) return _glow;
        var g = new Gradient();
        g.SetColor(0, Colors.White);
        g.SetColor(1, new Color(1, 1, 1, 0));
        return _glow = new GradientTexture2D
        {
            Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.45f), FillTo = new Vector2(0.5f, 0f),
            Width = 256, Height = 256,
        };
    }

    // ── Right: backpack and materials ──

    private Control BuildBag(Character p)
    {
        var col = Look.Column(8);
        col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(Look.Label("Backpack", 22, Look.Gold, title: true));

        var tabs = Look.Row(8);
        foreach (var f in new[] { Filter.All, Filter.Gear, Filter.Potions })
        {
            var b = Look.Button(f.ToString(), () => { _filter = f; Refresh(); }, 110, 38, 16);
            if (f == _filter)
            {
                // The tab you are on: can't be pressed, shown with a gold edge.
                b.Disabled = true;
                b.AddThemeColorOverride("font_disabled_color", Look.GoldLight);
                b.AddThemeStyleboxOverride("disabled", Look.Box(Look.Rgb(58, 44, 26), Look.GoldLight, 2, 5, 6));
            }
            tabs.AddChild(b);
        }
        col.AddChild(tabs);

        var shown = p.Bag.Where(item => _filter switch
        {
            Filter.Gear => item is GearItem,
            Filter.Potions => item is ConsumableItem,
            _ => true,
        }).ToList();

        var grid = new GridContainer { Columns = BagColumns };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        int slots = Math.Max(p.InventorySize, shown.Count);
        for (int i = 0; i < slots; i++)
        {
            // Any bag square takes worn gear back (it goes to the end of the bag).
            var icon = new ItemIcon(BagSlot)
            {
                Accepts = o => o is GearItem g && p.EquippedGear.Contains(g),
                Dropped = o => Activate(o, p),
            };
            if (i < shown.Count)
            {
                var item = shown[i];
                icon.Item = ItemCatalog.LookOf(item);
                icon.Selected = ReferenceEquals(item, _picked);
                icon.Payload = item is GearItem ? item : null;
                if (item is GearItem g) icon.Blocked = g.CannotEquipReason(p) != null;
                icon.TooltipText = icon.Item.Name;
                icon.TooltipBuilder = () => ItemTooltip.For(item, p);
                Hook(icon, item, p);
            }
            grid.AddChild(icon);
        }
        // No scroll box around the grid: it holds the whole bag, and a scroll box would swallow item drags.
        col.AddChild(grid);

        col.AddChild(BuildPicked(p));

        // Materials: not in the bag, they don't use bag space.
        var mt = Look.Label("Materials", 20, Look.Gold, title: true);
        mt.CustomMinimumSize = new Vector2(0, 34);
        mt.VerticalAlignment = VerticalAlignment.Bottom;
        col.AddChild(mt);
        var mats = Look.Row(14);
        var owned = p.Materials.Where(m => m.Value > 0).ToList();
        if (owned.Count == 0) mats.AddChild(Look.Label("None yet. Enemies drop Scrap; strong ones drop Essence.", 16, Look.TextDim));
        foreach (var (name, count) in owned)
        {
            var look = ItemCatalog.MaterialLook(name, count);
            var one = Look.Column(2);
            var icon = new ItemIcon(52) { Item = look };
            icon.TooltipText = look.Name;
            icon.TooltipBuilder = () => ItemTooltip.ForMaterial(name, count);
            one.AddChild(icon);
            one.AddChild(Look.Label(look.Name, 13, Look.TextDim, align: HorizontalAlignment.Center));
            mats.AddChild(one);
        }
        if (owned.Count > 0) mats.AddChild(Look.Label("Materials don't use bag space.\nCraft with them at camp.", 15, Look.TextDim));
        col.AddChild(mats);
        return col;
    }

    /// <summary>The picked item's name and what you can do with it.</summary>
    private Control BuildPicked(Character p)
    {
        var row = Look.Row(10);
        row.CustomMinimumSize = new Vector2(0, 48);
        if (_picked == null)
        {
            row.AddChild(Look.Label("Pick an item to see what you can do with it.", 16, Look.TextDim));
            return row;
        }
        var look = ItemCatalog.LookOf(_picked);
        var name = Look.Label(look.Name, 19, _picked is GearItem g0 ? Look.RarityColor(g0.Rarity) : Look.Text);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        name.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(name);

        if (_picked is GearItem g)
        {
            bool worn = p.EquippedGear.Contains(g);
            string? why = worn ? null : g.CannotEquipReason(p);
            var wear = Look.Button(worn ? "Take off" : why == null ? "Equip" : "Can't wear", () => Activate(g, p), 150, 42, 16);
            wear.Disabled = why != null;
            if (why != null) wear.TooltipText = why;
            row.AddChild(wear);
            row.AddChild(Look.Button("Delete", () => Delete(g, p), 120, 42, 16));
        }
        else if (_picked is ConsumableItem c)
        {
            row.AddChild(Look.Button("Use", () => Activate(c, p), 120, 42, 16));
            row.AddChild(Look.Button("Delete", () => Delete(c, p), 120, 42, 16));
        }
        return row;
    }

    // ── Clicking items ──

    private void Hook(ItemIcon icon, object item, Character p)
    {
        icon.Clicked = () => { _picked = item; Refresh(); };
        icon.DoubleClicked = () => Activate(item, p);
        icon.RightClicked = () => Activate(item, p);
    }

    /// <summary>The main thing to do with an item: wear gear, take worn gear off, drink a potion.</summary>
    private void Activate(object item, Character p)
    {
        switch (item)
        {
            case GearItem g when p.EquippedGear.Contains(g):
                Act(_inv.UnequipGear(p, g), SoundRole.EquipGear, $"Took off {g.ItemName}.");
                break;
            case GearItem g:
                Act(_inv.EquipGear(p, g), SoundRole.EquipGear, $"Equipped {g.ItemName}.");
                break;
            case ConsumableItem c:
                Act(_inv.UseConsumable(p, c), SoundRole.UseConsumable, $"Used {c.ItemName}.");
                break;
        }
    }

    private void Delete(object item, Character p)
    {
        string name = ItemCatalog.LookOf(item).Name;
        Game.Confirm($"Delete \"{name}\"?\nThis cannot be undone.", () =>
        {
            if (item is GearItem g)
            {
                if (p.EquippedGear.Contains(g)) _inv.UnequipGear(p, g);
                _inv.DeleteGear(p, g);
            }
            else if (item is ConsumableItem c) _inv.DeleteConsumable(p, c);
            _picked = null;
            Act(new InventoryActionResult { Success = true }, null, $"Deleted {name}.");
        });
    }

    private void Act(InventoryActionResult result, SoundRole? sound, string message)
    {
        if (sound.HasValue) Platform.GameAudio.Instance?.Play(result.Success ? sound.Value : SoundRole.SpellButtonUnavailable);
        _message = result.Message.Length > 0 ? result.Message : message;
        _messageBad = !result.Success;
        Refresh();
    }
}

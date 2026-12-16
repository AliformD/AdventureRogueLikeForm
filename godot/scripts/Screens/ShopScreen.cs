using System;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// The shop: buy potions and gear, or switch to Sell to sell from your bag.
/// Stock refreshes after a few wins (same rule as the WinForms game). Hover gear to compare with what you wear.
/// </summary>
public partial class ShopScreen : Screen
{
    private readonly Func<Screen> _back;
    private readonly bool _sell;
    private readonly string? _message;
    private readonly bool _messageGood;

    public ShopScreen(Func<Screen> back, bool sell = false, string? message = null, bool messageGood = true)
    {
        _back = back; _sell = sell; _message = message; _messageGood = messageGood;
    }

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run;
        if (run == null) { Game.ShowScreen(new StartScreen()); return; }
        var shop = Session.Shop;
        Session.EnsureShopStock();
        var p = run.Player;

        var (panel, box) = Look.Window(10, 28);
        panel.CustomMinimumSize = new Vector2(1300, 920);
        box.AddChild(Title(_sell ? "Shop  ·  Sell" : "Shop"));
        var top = Look.Row(20, BoxContainer.AlignmentMode.Center);
        top.AddChild(Look.Label($"Gold: {p.GoldCoins}", 26, Look.WowYellow));
        top.AddChild(Look.Button(_sell ? "Buy Items" : "Sell Items", () => Game.ShowScreen(new ShopScreen(_back, !_sell)), 220, 46, 19));
        box.AddChild(top);
        var msg = Look.Label(_message ?? (_sell ? "Click Sell to sell an item from your bag." : "Hover an item to see its stats. Gear shows how it compares to what you wear."),
            19, _message == null ? Look.TextDim : _messageGood ? Look.HpGreen : Look.RedLight, align: HorizontalAlignment.Center);
        msg.CustomMinimumSize = new Vector2(0, 28);
        box.AddChild(msg);

        var (scroll, list) = ListRows.Scroll();
        box.AddChild(scroll);
        if (_sell) FillSell(list, run); else FillBuy(list, run);

        var bottom = Look.Row(0, BoxContainer.AlignmentMode.Center);
        bottom.AddChild(Look.Button("Back", () => Game.ShowScreen(_back()), 300, 56));
        box.AddChild(bottom);
        AddChild(Look.Centered(panel));
    }

    private void FillBuy(VBoxContainer list, GameRun run)
    {
        var shop = Session.Shop;
        ListRows.Header(list, "Potions");
        foreach (var potion in shop.ShopPotions)
        {
            var row = ListRows.Row(list, $"{potion.ItemName}\n{potion.Description}");
            ListRows.Item(row, potion);
            ListRows.Cell(row, potion.ItemName, 320, Look.Text);
            ListRows.Cell(row, potion.Description, 0, Look.TextDim, 18);
            ListRows.Cell(row, $"{potion.BuyPrice} gold", 120, Look.WowYellow);
            ListRows.Button(row, "Buy", () => Done(shop.TryBuyPotion(run, potion)), 120, run.Player.GoldCoins >= potion.BuyPrice);
        }
        ListRows.Header(list, "Gear");
        if (shop.ShopGear.Count == 0) list.AddChild(Look.Label("Sold out. New stock arrives after a few more wins.", 19, Look.TextDim));
        foreach (var gear in shop.ShopGear)
        {
            var row = ListRows.Row(list, ItemText.Tooltip(gear, run.Player));
            ListRows.Item(row, gear, run.Player);
            ListRows.Cell(row, gear.ItemName, 0, Look.RarityColor(gear.Rarity));
            ListRows.Cell(row, $"{gear.Rarity} {gear.Slot}", 260, Look.TextDim, 18);
            string? why = gear.CannotEquipReason(run.Player);
            ListRows.Cell(row, why == null ? $"Level {gear.LevelRequired}" : "Can't wear", 130, why == null ? Look.TextDim : Look.RedLight, 18);
            ListRows.Cell(row, $"{gear.BuyPrice} gold", 120, Look.WowYellow);
            ListRows.Button(row, "Buy", () => Done(shop.TryBuyGear(run, gear)), 120, run.Player.GoldCoins >= gear.BuyPrice);
        }
    }

    private void FillSell(VBoxContainer list, GameRun run)
    {
        var shop = Session.Shop;
        var gearInBag = run.Player.Bag.OfType<GearItem>().ToList();
        var items = run.Player.Bag.OfType<ConsumableItem>().ToList();
        ListRows.Header(list, "Gear in your bag");
        if (gearInBag.Count == 0) list.AddChild(Look.Label("No gear in your bag.", 19, Look.TextDim));
        foreach (var gear in gearInBag)
        {
            var row = ListRows.Row(list, ItemText.Tooltip(gear, run.Player));
            ListRows.Item(row, gear, run.Player);
            ListRows.Cell(row, gear.ItemName, 0, Look.RarityColor(gear.Rarity));
            ListRows.Cell(row, $"{gear.Rarity} {gear.Slot}", 260, Look.TextDim, 18);
            ListRows.Cell(row, $"{gear.SellPrice} gold", 120, Look.WowYellow);
            ListRows.Button(row, "Sell", () => Sold(shop.SellGear(run, gear), gear.ItemName, gear.SellPrice), 120);
        }
        ListRows.Header(list, "Items");
        if (items.Count == 0) list.AddChild(Look.Label("No potions or items.", 19, Look.TextDim));
        foreach (var item in items)
        {
            var row = ListRows.Row(list, $"{item.ItemName}\n{item.Description}");
            ListRows.Item(row, item);
            ListRows.Cell(row, $"{item.ItemName}  x{item.StackCount}", 0, Look.Text);
            ListRows.Cell(row, $"{item.SellPrice} gold each", 180, Look.WowYellow);
            ListRows.Button(row, "Sell 1", () => Sold(shop.SellConsumable(run, item), item.ItemName, item.SellPrice), 120);
        }
    }

    private void Done(AdventureRogueLikeForm.Logic.Controllers.ShopActionResult result)
    {
        Platform.GameAudio.Instance?.Play(result.Success ? SoundRole.PurchaseItem : SoundRole.SpellButtonUnavailable);
        Game.ShowScreen(new ShopScreen(_back, _sell, result.Message, result.Success));
    }

    private void Sold(AdventureRogueLikeForm.Logic.Controllers.ShopActionResult result, string name, int price)
    {
        if (!result.Success) { Done(result); return; }
        Platform.GameAudio.Instance?.Play(SoundRole.SellItem);
        Game.ShowScreen(new ShopScreen(_back, _sell, $"Sold {name} for {price} gold.", true));
    }
}

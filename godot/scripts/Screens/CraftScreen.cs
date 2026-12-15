using System;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>Crafting: turn Scrap and Essence (dropped by enemies) into potions and gear.</summary>
public partial class CraftScreen : Screen
{
    private readonly Func<Screen> _back;
    private readonly string? _message;
    private readonly bool _good;

    public CraftScreen(Func<Screen> back, string? message = null, bool good = true)
    {
        _back = back; _message = message; _good = good;
    }

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run;
        if (run == null) { Game.ShowScreen(new StartScreen()); return; }
        var p = run.Player;

        var (panel, box) = Look.Window(10, 28);
        panel.CustomMinimumSize = new Vector2(1300, 920);
        box.AddChild(Title("Craft"));
        box.AddChild(Look.Label($"Scrap: {CraftingLibrary.GetMaterial(p, CraftingLibrary.Scrap)}     Essence: {CraftingLibrary.GetMaterial(p, CraftingLibrary.Essence)}",
            24, Look.WowYellow, align: HorizontalAlignment.Center));
        var msg = Look.Label(_message ?? "Enemies drop Scrap and Essence. Spend them here.", 19,
            _message == null ? Look.TextDim : _good ? Look.HpGreen : Look.RedLight, align: HorizontalAlignment.Center);
        msg.CustomMinimumSize = new Vector2(0, 28);
        box.AddChild(msg);

        var (scroll, list) = ListRows.Scroll();
        box.AddChild(scroll);
        if (CraftingLibrary.Recipes.Count == 0) list.AddChild(Look.Label("No recipes found.", 20, Look.TextDim));
        foreach (var recipe in CraftingLibrary.Recipes)
        {
            string cost = string.Join(", ", recipe.Materials.Select(m => $"{m.Value} {m.Key}"));
            var row = ListRows.Row(list, $"{recipe.Name}\n{recipe.Description}\nNeeds: {cost}");
            ListRows.Cell(row, recipe.Name, 330, Look.Text);
            ListRows.Cell(row, recipe.Description, 0, Look.TextDim, 18);
            ListRows.Cell(row, cost, 220, Look.WowYellow, 18);
            string? why = CraftingLibrary.WhyCannotCraft(p, recipe);
            if (why == null)
                ListRows.Button(row, "Craft", () =>
                {
                    var result = CraftingLibrary.Craft(p, recipe, GameRandom.Create("Craft:" + recipe.Id));
                    Platform.GameAudio.Instance?.Play(result.Success ? SoundRole.PurchaseItem : SoundRole.SpellButtonUnavailable);
                    Game.ShowScreen(new CraftScreen(_back, result.Message, result.Success));
                }, 200);
            else
                ListRows.Cell(row, why, 200, Look.TextDim, 16).HorizontalAlignment = HorizontalAlignment.Center;
        }

        var bottom = Look.Row(0, BoxContainer.AlignmentMode.Center);
        bottom.AddChild(Look.Button("Done", () => Game.ShowScreen(_back()), 300, 56));
        box.AddChild(bottom);
        AddChild(Look.Centered(panel));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// The spell book: your loadout (up to 6 spells, at least 2, in key order 1-6), the spells you own,
/// and the spells of your level you can buy with gold. Bought spells stay yours in later runs.
/// </summary>
public partial class SpellBookScreen : Screen
{
    private readonly Func<Screen> _back;
    private readonly string? _message;
    private readonly bool _good;
    private readonly SpellBookController _book = new();

    public SpellBookScreen(Func<Screen> back, string? message = null, bool good = true)
    {
        _back = back; _message = message; _good = good;
    }

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run;
        if (run == null) { Game.ShowScreen(new StartScreen()); return; }
        var p = run.Player;
        p.EquippedSpells ??= new List<Spell>();
        var loadout = p.EquippedSpells;

        var (panel, box) = Look.Window(10, 28);
        panel.CustomMinimumSize = new Vector2(1300, 920);
        box.AddChild(Title("Spell Book"));
        box.AddChild(Look.Label($"Gold: {p.GoldCoins}", 24, Look.WowYellow, align: HorizontalAlignment.Center));
        var msg = Look.Label(_message ?? "Pick up to 6 spells. Their order is the order of keys 1-6 in a fight. Hover a spell to read it.",
            19, _message == null ? Look.TextDim : _good ? Look.HpGreen : Look.RedLight, align: HorizontalAlignment.Center);
        msg.CustomMinimumSize = new Vector2(0, 28);
        box.AddChild(msg);

        var (scroll, list) = ListRows.Scroll();
        box.AddChild(scroll);

        var mine = Session.AllSpells
            .Where(s => s.SpellClass == p.ClassType && s.UnlockLevel <= p.Level)
            .OrderBy(s => s.UnlockLevel).ThenBy(s => s.SpellName).ToList();
        var owned = mine.Where(s => SaveSystem.IsSpellUsableForPlayer(s, p, Session.Profile) || loadout.Contains(s))
            .Concat(TalentSpells.Owned(p))   // spells your talents give you
            .ToList();
        var forSale = mine.Except(owned).ToList();

        ListRows.Header(list, $"Loadout ({loadout.Count}/6)");
        for (int i = 0; i < loadout.Count; i++)
        {
            int index = i;
            var spell = loadout[i];
            var row = ListRows.Row(list, Describe(spell, p));
            ListRows.Cell(row, $"{i + 1}.  {spell.SpellName}", 0, Look.Text);
            ListRows.Cell(row, Cost(spell, p), 150, Look.TextDim, 18);
            ListRows.Button(row, "Up", () => { _book.MoveSpellUp(p, index); Refresh(); }, 90, index > 0);
            ListRows.Button(row, "Down", () => { _book.MoveSpellDown(p, index); Refresh(); }, 90, index < loadout.Count - 1);
            ListRows.Button(row, "Remove", () => Refresh(_book.RemoveSpell(p, spell) ? null : "You need at least 2 spells."), 130, loadout.Count > 2);
        }

        ListRows.Header(list, "Owned spells");
        foreach (var spell in owned.Where(s => !loadout.Any(l => l.SpellName == s.SpellName)))
        {
            var row = ListRows.Row(list, Describe(spell, p));
            ListRows.Cell(row, spell.SpellName, 0, spell.TalentGranted ? Look.WowYellow : Look.Text);
            ListRows.Cell(row, spell.TalentGranted ? "Talent" : $"Level {spell.UnlockLevel}", 120, Look.TextDim, 18);
            ListRows.Cell(row, Cost(spell, p), 150, Look.TextDim, 18);
            ListRows.Button(row, "Equip", () => Refresh(_book.ToggleSpell(p, spell) ? null : "Your loadout is full (6). Remove a spell first."), 130, loadout.Count < 6);
        }
        if (owned.All(s => loadout.Any(l => l.SpellName == s.SpellName))) list.AddChild(Look.Label("All your spells are in your loadout.", 19, Look.TextDim));

        if (forSale.Count > 0)
        {
            ListRows.Header(list, "Learn new spells (kept for future runs)");
            foreach (var spell in forSale)
            {
                int price = SaveSystem.GetSpellPurchaseCost(spell);
                var row = ListRows.Row(list, Describe(spell, p));
                ListRows.Cell(row, spell.SpellName, 0, Look.Text);
                ListRows.Cell(row, $"Level {spell.UnlockLevel}", 120, Look.TextDim, 18);
                ListRows.Cell(row, $"{price} gold", 120, Look.WowYellow);
                ListRows.Button(row, "Learn", () => Learn(spell, price), 130, p.GoldCoins >= price);
            }
        }

        var bottom = Look.Row(0, BoxContainer.AlignmentMode.Center);
        bottom.AddChild(Look.Button("Back", () => Game.ShowScreen(_back()), 300, 56));
        box.AddChild(bottom);
        AddChild(Look.Centered(panel));
    }

    private static string Describe(Spell spell, Character p) => CombatInfo.DescribeSpell(spell, p.ResourceName);
    private static string Cost(Spell spell, Character p) => spell.ResourceCost > 0 ? $"{spell.ResourceCost} {CombatInfo.CostResource(spell, p.ResourceName)}" : "Free";

    private void Learn(Spell spell, int price)
    {
        var result = _book.TryPurchaseSpell(Session.Run!.Player, Session.Profile, spell);
        Platform.GameAudio.Instance?.Play(result.Success ? SoundRole.PurchaseItem : SoundRole.SpellButtonUnavailable);
        Refresh(result.Success ? $"You learned {spell.SpellName}! Equip it from Owned spells." : "You can't learn that yet.", result.Success);
    }

    private void Refresh(string? message = null, bool good = false)
        => Game.ShowScreen(new SpellBookScreen(_back, message, good || message == null));
}

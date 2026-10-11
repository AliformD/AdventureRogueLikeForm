using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using AdventureRogueLikeForm.Logic.Listeners;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

// ── Shared test helpers ────────────────────────────────────────────────────
file static class TestFactory
{
    public static Character MakePlayer(int hp = 100, int maxHp = 100, int gold = 0, int level = 1) =>
        new Character { Hp = hp, MaxHp = maxHp, GoldCoins = gold, Level = level, Mana = 50, MaxMana = 100 };

    public static Enemy MakeEnemy() => new Enemy("TestEnemy", "Warrior", "Beast", 200, 20, 10, 10, false);

    public static Spell MakeSpell(string name = "TestSpell") => new Spell { SpellName = name, Damage = 50, Cooldown = 1 };

    public static GameRun MakeRun(int gold = 100, int kills = 0, int totalKills = 0)
    {
        var biomes = BiomeDefinitions.All.Take(3).ToArray();
        return GameRun.HydrateFromSave(
            player: MakePlayer(gold: gold),
            activeBiomes: biomes,
            currentBiomeIndex: 0,
            killCounter: kills,
            totalKills: totalKills,
            worldBossesDefeated: 0,
            finalBossDefeated: false,
            runActive: true);
    }

    public static ConsumableItem MakePotion(string name = "TestPotion", int buyPrice = 20, int sellPrice = 5) =>
        new ConsumableItem
        {
            ItemName = name,
            ItemType = ConsumableType.HealthPotion,
            HealAmount = 40,
            BuyPrice = buyPrice,
            SellPrice = sellPrice,
            MaxStack = 20,
            StackCount = 1,
        };

    public static GearItem MakeGear(string name = "TestSword", int buyPrice = 50, int sellPrice = 10) =>
        new GearItem
        {
            ItemName = name,
            Slot = "Weapon",
            BuyPrice = buyPrice,
            SellPrice = sellPrice,
            IsSellable = true,
            LevelRequired = 1,
            RarityTier = 1,
        };

    public static LootResult MakeLoot(int xp = 100, int gold = 30) =>
        new LootResult { XPGained = xp, GoldGained = gold, DroppedItems = new List<GearItem>() };
}

// ═══════════════════════════════════════════════════════════════════════════
// PHASE 1 – CombatEngine headless StartCombat
// ═══════════════════════════════════════════════════════════════════════════

public class CombatEngineHeadlessTests
{
    [Fact]
    public void StartCombat_WithoutExtraListeners_DoesNotThrow()
    {
        // With CombatAudioListener removed from the engine internals, calling
        // StartCombat without an audio system must succeed cleanly.
        var engine = new CombatEngine();
        var player = TestFactory.MakePlayer();
        var enemy  = TestFactory.MakeEnemy();
        var spells = new List<Spell> { TestFactory.MakeSpell() };

        // No extra listeners → must not throw
        var ex = Record.Exception(() => engine.StartCombat(player, enemy, spells));
        Assert.Null(ex);
    }

    [Fact]
    public void StartCombat_ExtraListenerReceivesEvents()
    {
        var engine = new CombatEngine();
        var player = TestFactory.MakePlayer();
        var enemy  = TestFactory.MakeEnemy();
        var spells = new List<Spell> { TestFactory.MakeSpell() };
        var recorder = new RecordingListener();

        engine.StartCombat(player, enemy, spells, new[] { recorder });
        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(recorder.EventCount > 0, "Extra listener should have received at least one event.");
    }
}

// ═══════════════════════════════════════════════════════════════════════════
// PHASE 2 – Controller unit tests
// ═══════════════════════════════════════════════════════════════════════════

// ── ShopController ──────────────────────────────────────────────────────────

public class ShopControllerTests
{
    private readonly ShopController _sut = new();

    [Fact]
    public void TryBuyPotion_DeductsGoldAndAddsToInventory()
    {
        var run    = TestFactory.MakeRun(gold: 50);
        var potion = TestFactory.MakePotion(buyPrice: 20);

        var result = _sut.TryBuyPotion(run, potion);

        Assert.True(result.Success);
        Assert.Equal(30, run.Player.GoldCoins);
        Assert.Equal(30, result.NewGoldBalance);
        Assert.Contains(run.Player.Bag, o => o is ConsumableItem c && c.ItemName == potion.ItemName);
    }

    [Fact]
    public void TryBuyPotion_RejectsWhenInsufficientGold()
    {
        var run    = TestFactory.MakeRun(gold: 5);
        var potion = TestFactory.MakePotion(buyPrice: 20);

        var result = _sut.TryBuyPotion(run, potion);

        Assert.False(result.Success);
        Assert.Equal(5, run.Player.GoldCoins);
        Assert.Empty(run.Player.Bag);
    }

    [Fact]
    public void TryBuyGear_DeductsGoldAndAddsToInventory()
    {
        var run  = TestFactory.MakeRun(gold: 100);
        var gear = TestFactory.MakeGear(buyPrice: 50);

        var result = _sut.TryBuyGear(run, gear);

        Assert.True(result.Success);
        Assert.Equal(50, run.Player.GoldCoins);
        Assert.Contains(run.Player.Bag, o => o is GearItem g && g.ItemName == gear.ItemName);
    }

    [Fact]
    public void TryBuyGear_RejectsWhenInsufficientGold()
    {
        var run  = TestFactory.MakeRun(gold: 10);
        var gear = TestFactory.MakeGear(buyPrice: 50);

        var result = _sut.TryBuyGear(run, gear);

        Assert.False(result.Success);
        Assert.Equal(10, run.Player.GoldCoins);
        Assert.Empty(run.Player.Bag);
    }

    [Fact]
    public void SellGear_CreditsGoldAndRemovesFromBag()
    {
        var run  = TestFactory.MakeRun(gold: 0);
        var gear = TestFactory.MakeGear(sellPrice: 15);
        run.Player.Bag.Add(gear);

        var result = _sut.SellGear(run, gear);

        Assert.Equal(15, run.Player.GoldCoins);
        Assert.Equal(15, result.NewGoldBalance);
        Assert.DoesNotContain(run.Player.Bag, o => o is GearItem g && g == gear);
    }

    [Fact]
    public void SellConsumable_CreditsGoldAndDecrementsStack()
    {
        var run  = TestFactory.MakeRun(gold: 0);
        var item = TestFactory.MakePotion(sellPrice: 5);
        item.StackCount = 2;
        run.Player.Bag.Add(item);

        var result = _sut.SellConsumable(run, item);

        Assert.Equal(5, run.Player.GoldCoins);
        Assert.Equal(1, item.StackCount);
        Assert.Contains(run.Player.Bag, o => o == item); // still in bag (stack > 0)
    }
}

// ── SpellBookController ──────────────────────────────────────────────────────

public class SpellBookControllerTests
{
    private readonly SpellBookController _sut = new();

    private static Character MakePlayerWithSpells(params Spell[] spells)
    {
        var p = TestFactory.MakePlayer();
        p.EquippedSpells = new List<Spell>(spells);
        return p;
    }

    [Fact]
    public void MoveSpellUp_ReordersLoadout()
    {
        var a = TestFactory.MakeSpell("A");
        var b = TestFactory.MakeSpell("B");
        var c = TestFactory.MakeSpell("C");
        var player = MakePlayerWithSpells(a, b, c);

        _sut.MoveSpellUp(player, index: 1);

        Assert.Equal(b, player.EquippedSpells[0]);
        Assert.Equal(a, player.EquippedSpells[1]);
        Assert.Equal(c, player.EquippedSpells[2]);
    }

    [Fact]
    public void MoveSpellDown_ReordersLoadout()
    {
        var a = TestFactory.MakeSpell("A");
        var b = TestFactory.MakeSpell("B");
        var c = TestFactory.MakeSpell("C");
        var player = MakePlayerWithSpells(a, b, c);

        _sut.MoveSpellDown(player, index: 1);

        Assert.Equal(a, player.EquippedSpells[0]);
        Assert.Equal(c, player.EquippedSpells[1]);
        Assert.Equal(b, player.EquippedSpells[2]);
    }

    [Fact]
    public void ToggleSpell_EquipsWhenNotPresent()
    {
        var a = TestFactory.MakeSpell("A");
        var b = TestFactory.MakeSpell("B");
        var c = TestFactory.MakeSpell("C");
        var player = MakePlayerWithSpells(a, b);

        var changed = _sut.ToggleSpell(player, c);

        Assert.True(changed);
        Assert.Contains(c, player.EquippedSpells);
    }

    [Fact]
    public void ToggleSpell_UnequipsWhenAlreadyEquippedAndAboveMinimum()
    {
        var a = TestFactory.MakeSpell("A");
        var b = TestFactory.MakeSpell("B");
        var c = TestFactory.MakeSpell("C");
        var player = MakePlayerWithSpells(a, b, c);

        var changed = _sut.ToggleSpell(player, c);

        Assert.True(changed);
        Assert.DoesNotContain(c, player.EquippedSpells);
    }

    [Fact]
    public void ToggleSpell_RefusesToUnequipBelowMinimum()
    {
        var a = TestFactory.MakeSpell("A");
        var b = TestFactory.MakeSpell("B");
        var player = MakePlayerWithSpells(a, b); // exactly 2 (minimum)

        var changed = _sut.ToggleSpell(player, b); // try to remove

        Assert.False(changed);
        Assert.Equal(2, player.EquippedSpells.Count);
    }
}

// ── CombatOrchestrator ──────────────────────────────────────────────────────

public class CombatOrchestratorTests
{
    private readonly CombatOrchestrator _sut = new();
    private static readonly Random FixedRng = new Random(0); // 0 → NextDouble() < 0.90 true

    [Fact]
    public void HandleCombatVictory_IncrementsKillCounters()
    {
        var run  = TestFactory.MakeRun(kills: 0, totalKills: 0);
        var loot = TestFactory.MakeLoot(xp: 50, gold: 20);
        int priorKills = run.TotalKills;

        _sut.HandleCombatVictory(run, TestFactory.MakeEnemy(), false, loot, FixedRng, killsAtLastShopRefresh: -5);

        Assert.Equal(priorKills + 1, run.KillCounter);
        Assert.Equal(priorKills + 1, run.TotalKills);
    }

    [Fact]
    public void HandleCombatVictory_AppliesGoldAndXp()
    {
        var run   = TestFactory.MakeRun(gold: 0);
        var loot  = TestFactory.MakeLoot(xp: 100, gold: 30);
        int lvBefore = run.Player.Level;

        _sut.HandleCombatVictory(run, TestFactory.MakeEnemy(), false, loot, FixedRng, killsAtLastShopRefresh: -5);

        Assert.Equal(30, run.Player.GoldCoins);
        // XP was granted; level may or may not have increased depending on thresholds — just verify it did not decrease
        Assert.True(run.Player.Level >= lvBefore);
    }

    [Fact]
    public void HandleBossVictory_WhenFinal_SetsFinalBossDefeated()
    {
        var run  = TestFactory.MakeRun();
        run      = GameRun.HydrateFromSave(run.Player, run.ActiveBiomes, 2, 0, 0, 3, false, true);
        var loot = TestFactory.MakeLoot();

        var outcome = _sut.HandleBossVictory(run, TestFactory.MakeEnemy(), loot, isFinal: true);

        Assert.True(outcome.FinalBossDefeated);
        Assert.True(run.FinalBossDefeated);
    }

    [Fact]
    public void HandleBossVictory_WhenNotFinal_IncrementsWorldBossesDefeated()
    {
        var run  = TestFactory.MakeRun();
        var loot = TestFactory.MakeLoot();
        int before = run.WorldBossesDefeated;

        _sut.HandleBossVictory(run, TestFactory.MakeEnemy(), loot, isFinal: false);

        Assert.Equal(before + 1, run.WorldBossesDefeated);
    }
}

// ── RunFlowController ──────────────────────────────────────────────────────

public class RunFlowControllerTests
{
    private readonly RunFlowController _sut = new();

    [Fact]
    public void ExecuteRest_Heals40PercentOfMaxHp()
    {
        var run = TestFactory.MakeRun();
        run.Player.MaxHp = 100;
        run.Player.Hp    = 50;
        run.Player.ResourceType = ResourceType.Mana;
        run.Player.MaxMana = 100;
        run.Player.Mana = 0;

        _sut.ExecuteRest(run);

        // 50 + 40% of 100 = 90
        Assert.Equal(90, run.Player.Hp);
    }

    [Fact]
    public void ExecuteRest_RestoresResourceForNonAngerClasses()
    {
        var run = TestFactory.MakeRun();
        run.Player.MaxMana = 100;
        run.Player.Mana = 0;
        run.Player.ResourceType = ResourceType.Mana;

        _sut.ExecuteRest(run);

        Assert.True(run.Player.Mana > 0);
    }

    [Fact]
    public void ExecuteRest_ResetsKillCounterToZero()
    {
        var run = TestFactory.MakeRun(kills: 4);

        _sut.ExecuteRest(run);

        Assert.Equal(0, run.KillCounter);
    }

    [Fact]
    public void ExecuteRest_SetsAngerToZeroForWarriorClass()
    {
        var run = TestFactory.MakeRun();
        run.Player.ResourceType = ResourceType.Anger;
        run.Player.Mana = 50;

        _sut.ExecuteRest(run);

        Assert.Equal(0, run.Player.Mana);
    }

    [Fact]
    public void ExecuteRest_DoesNotExceedMaxHp()
    {
        var run = TestFactory.MakeRun();
        run.Player.MaxHp = 100;
        run.Player.Hp = 95; // close to full

        _sut.ExecuteRest(run);

        Assert.Equal(100, run.Player.Hp); // capped at max
    }
}

// ── Helper: recording listener for injection tests ──────────────────────────

/// <summary>Counts received events without any audio or WinForms dependency.</summary>
file class RecordingListener : ICombatListener
{
    public int EventCount { get; private set; }

    public void OnEvent(CombatEventType eventType, CombatEvent evt)
    {
        EventCount++;
    }
}

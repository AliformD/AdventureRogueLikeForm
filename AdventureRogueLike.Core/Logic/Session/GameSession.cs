using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AdventureRogueLikeForm.Logic.Controllers;

namespace AdventureRogueLikeForm.Logic.Session
{
    /// <summary>What happened when the player picked a stop on the map.</summary>
    public enum MapStepKind
    {
        /// <summary>A fight starts: show the combat screen with <see cref="MapStep.Enemy"/>.</summary>
        Fight,
        /// <summary>A campfire: open camp (it heals when you leave).</summary>
        Camp,
        /// <summary>Loot, gold, a stranger...: stay on the map and show <see cref="MapStep.Message"/>.</summary>
        Message,
        /// <summary>The stop can't be reached from here.</summary>
        NotReachable,
    }

    public sealed class MapStep
    {
        public MapStepKind Kind { get; init; }
        public Enemy? Enemy { get; init; }
        public bool IsElite { get; init; }
        public string Message { get; init; } = "";
    }

    /// <summary>What a won fight gave the player (for the victory sheet).</summary>
    public sealed class FightReward
    {
        public Enemy Enemy { get; init; } = null!;
        public LootResult Loot { get; init; } = null!;
        public int LevelBefore { get; init; }
        public int LevelAfter { get; init; }
        public bool IsBoss { get; init; }
        /// <summary>The final boss is down: the run is won (show the run end screen).</summary>
        public bool RunWon { get; init; }
        public string? NewlyUnlockedClass { get; init; }
    }

    /// <summary>
    /// The game's flow without any screens: save slots, new run, the map, fights and their rewards,
    /// camp and the boss. The Godot game drives this; it follows exactly what the WinForms MainForm does,
    /// so both games play the same.
    /// </summary>
    public sealed class GameSession
    {
        public const int SlotCount = 3;

        public List<Spell> AllSpells { get; private set; } = new();
        public ProfileStateDto Profile { get; private set; } = new();
        public GameRun? Run { get; private set; }
        /// <summary>The save slot the run belongs to (1-3), or 0 for none.</summary>
        public int ActiveSlot { get; private set; }
        public bool DevMode { get; set; }

        public ShopController Shop { get; } = new();
        public RunFlowController RunFlow { get; } = new();
        public CombatOrchestrator Orchestrator { get; } = new();

        private Random Rng => GameRandom.Create("UI:Main");

        // The map stop a fight was started from; it counts as visited only if the fight is won.
        private MapNode? _pendingNode;
        private bool _pendingIsElite;
        private bool _pendingBoss, _pendingFinal;

        /// <summary>Loads every data file and the profile (bought spells, unlocked classes) from slot 1.</summary>
        public void Initialize()
        {
            AllSpells = GameData.LoadAll();
            TryLoadProfile();
        }

        // ── Save slots ─────────────────────────────────────────────────

        public SaveSlotInfo SlotInfo(int slot) => SaveSystem.GetSlotInfo(GamePaths.SaveSlotFile(slot));

        /// <summary>Loads a slot. Returns an error message, or null if it worked.</summary>
        public string? LoadSlot(int slot)
        {
            try
            {
                var loaded = SaveSystem.LoadFromFile(GamePaths.SaveSlotFile(slot), AllSpells);
                if (loaded.Run == null) return "No run data found in that slot.";
                Run = loaded.Run;
                Profile = loaded.Profile;
                ActiveSlot = slot;
                Shop.Reset();   // each save slot gets its own shop stock
                return null;
            }
            catch (Exception ex)
            {
                return "Failed to load game: " + ex.Message;
            }
        }

        /// <summary>
        /// Copies a save file from the old WinForms game (Saves\saveslotN.arlsave.json next to its .exe)
        /// into a slot of this game. The file is checked first; a bad file changes nothing.
        /// Returns null on success, else a message for the player.
        /// </summary>
        public string? ImportSave(string sourceFile, int slot)
        {
            try
            {
                if (!File.Exists(sourceFile)) return "That file doesn't exist.";
                var loaded = SaveSystem.LoadFromFile(sourceFile, AllSpells);
                if (loaded.Run == null) return "That file has no run in it, so it can't be loaded.";
                Directory.CreateDirectory(GamePaths.SaveDir);
                File.Copy(sourceFile, GamePaths.SaveSlotFile(slot), overwrite: true);
                return null;
            }
            catch (Exception ex)
            {
                return "That file isn't a save this game can read: " + ex.Message;
            }
        }

        public void DeleteSlot(int slot)
        {
            string path = GamePaths.SaveSlotFile(slot);
            if (File.Exists(path)) File.Delete(path);
            if (slot == ActiveSlot)
            {
                Run = null;
                ActiveSlot = 0;
            }
        }

        /// <summary>Saves the run to its slot. Returns a message for the player.</summary>
        public string Save()
        {
            if (Run == null) return "Nothing to save.";
            if (ActiveSlot < 1 || ActiveSlot > SlotCount)
                return "No save slot selected. Start or load a game through the save slots.";
            try
            {
                SaveSystem.SaveToFile(GamePaths.SaveSlotFile(ActiveSlot), Run, AllSpells, Profile);
                return $"Game saved to slot {ActiveSlot}.";
            }
            catch (Exception ex)
            {
                return "Failed to save game: " + ex.Message;
            }
        }

        // ── New run ───────────────────────────────────────────────────

        /// <summary>The (usually two) classes offered on the Create Hero screen.</summary>
        /// <summary>Fills the shop if it is empty (first visit after loading a save).</summary>
        public void EnsureShopStock()
        {
            if (Run == null) return;
            if (Shop.ShopGear.Count == 0 && Shop.ShopPotions.Count == 0) Shop.GenerateInventory(Run, Rng);
            ShopController.PriceBagGear(Run, Rng);
        }

        public List<string> RollClassChoices() => GameRun.PickClassChoices(Rng);

        /// <summary>Starts a run in a slot. An empty seed gives a random run; a typed one replays that run.</summary>
        public GameRun StartNewRun(int slot, string className, string heroName, string? seed)
        {
            ActiveSlot = slot;
            seed = string.IsNullOrWhiteSpace(seed) ? null : seed.Trim();
            Run = RunFlow.StartNewRun(className, AllSpells, Profile, seed);
            Run.Player.Name = string.IsNullOrWhiteSpace(heroName) ? RandomHeroName() : heroName.Trim();
            Shop.GenerateInventory(Run, Rng);
            if (ActiveSlot >= 1 && ActiveSlot <= SlotCount)
            {
                try { SaveSystem.SaveToFile(GamePaths.SaveSlotFile(ActiveSlot), Run, AllSpells, Profile); }
                catch { /* non-fatal on new game start */ }
            }
            return Run;
        }

        // Same names as the WinForms Create Hero screen.
        private static readonly string[] HeroNames =
        {
            "Thrandor", "Aelwyn", "Brakka", "Seraphine", "Durgan", "Lyra", "Korvash", "Elowen", "Garrick", "Mirelle",
            "Torvald", "Isolde", "Raghar", "Sylvana", "Baelor", "Kaida", "Orrin", "Velka", "Hrothgar", "Nymeria",
            "Caelum", "Brenna", "Zul'tar", "Aurelia", "Fenwick", "Talindra", "Grimbold", "Rowan", "Morwen", "Kaelith",
        };

        public static string RandomHeroName() => HeroNames[Random.Shared.Next(HeroNames.Length)];

        // ── The map ───────────────────────────────────────────────────

        public AdventureMap Map => Run!.EnsureMap();

        /// <summary>
        /// Go to a stop on the map (MainForm.PlayMapNode). Fights start straight away and the stop
        /// counts as visited only if you win; loot, gold and strangers are handled here.
        /// </summary>
        public MapStep PlayMapNode(MapNode node)
        {
            if (Run == null) return new MapStep { Kind = MapStepKind.NotReachable };
            var map = Run.EnsureMap();
            if (!map.CanReach(node)) return new MapStep { Kind = MapStepKind.NotReachable };

            if (node.Type == MapNodeType.Campfire)
            {
                map.MoveTo(node);
                return new MapStep { Kind = MapStepKind.Camp };
            }

            var result = AdventureResolver.ResolveNode(node, Run.Player, Run.CurrentBiome);
            switch (result.OutcomeType)
            {
                case AdventureOutcomeType.StandardCombat:
                case AdventureOutcomeType.EliteCombat:
                case AdventureOutcomeType.LegendaryCombat:
                    _pendingNode = node;
                    _pendingIsElite = result.IsElite;
                    _pendingBoss = false;
                    return new MapStep { Kind = MapStepKind.Fight, Enemy = result.Enemy, IsElite = result.IsElite };

                case AdventureOutcomeType.LootFind:
                    map.MoveTo(node);
                    foreach (var item in result.FoundItems)
                        InventoryHelper.TryAddItem(Run.Player, item);
                    Run.Player.GoldCoins += result.Gold;
                    // The finder's message usually names the item and gold already; only add what it left out.
                    var unnamed = result.FoundItems.Where(i => !result.Message.Contains(i.ItemName)).Select(i => i.ItemName).ToList();
                    string extra = (unnamed.Count > 0 ? " Found: " + string.Join(", ", unnamed) + "." : "")
                                 + (result.Gold > 0 && !result.Message.Contains($"{result.Gold} gold") ? $" +{result.Gold} gold" : "");
                    return new MapStep { Kind = MapStepKind.Message, Message = result.Message + extra };

                case AdventureOutcomeType.GoldFind:
                    map.MoveTo(node);
                    Run.Player.GoldCoins += result.Gold;
                    return new MapStep { Kind = MapStepKind.Message, Message = result.Message };

                default:
                    map.MoveTo(node);
                    return new MapStep { Kind = MapStepKind.Message, Message = result.Message };
            }
        }

        /// <summary>At the end of a path, not ready for the boss: a fresh map of the same zone (camp heals first).</summary>
        public bool LoopBackToNewMap()
        {
            if (Run == null || !Run.EnsureMap().AtBossGate) return false;
            Run.NewMap();
            return true;
        }

        /// <summary>Dev tool (F8): walk the map to the boss gate.</summary>
        public void DevWalkToBoss()
        {
            var map = Map;
            while (!map.AtBossGate) map.MoveTo(map.Reachable().First());
        }

        // ── Fights ────────────────────────────────────────────────────

        /// <summary>The spells the player takes into a fight (MainForm/CombatForm rule).</summary>
        public List<Spell> Loadout()
        {
            var player = Run!.Player;
            return player.EquippedSpells != null && player.EquippedSpells.Count > 0
                ? player.EquippedSpells
                : AllSpells.Where(s => s.SpellClass == player.ClassType).Take(6).ToList();
        }

        /// <summary>Makes a fight engine for the current run and enemy, ready for round 1.</summary>
        public CombatEngine StartFight(Enemy enemy)
        {
            var engine = new CombatEngine { DevMode = DevMode };
            engine.StartCombat(Run!.Player, enemy, Loadout());
            return engine;
        }

        private Enemy? _preparedBoss;

        /// <summary>
        /// The boss for the current zone (or the final boss). Call when the map is at the boss gate.
        /// The same boss comes back until it is fought, so the intro screen can name it.
        /// </summary>
        public Enemy PrepareBossFight()
        {
            if (_preparedBoss != null && _pendingBoss) return _preparedBoss;
            var run = Run!;
            _pendingFinal = run.WorldBossesDefeated >= 3;
            _pendingBoss = true;
            _pendingNode = null;
            _preparedBoss = _pendingFinal
                ? BossRegistry.GetFinalBoss()
                : BossRegistry.GetBoss(run.CurrentBiome.Type, run.WorldBossesDefeated + 1);
            return _preparedBoss;
        }

        /// <summary>The player ran away: the map stop stays open, pick again.</summary>
        public void FightFled()
        {
            _pendingNode = null;
            _pendingBoss = false;
        }

        /// <summary>
        /// The player won (MainForm.StartCombat / StartBossFight): loot, XP, gold, shop refresh,
        /// zone progress. Returns what to show on the victory sheet.
        /// </summary>
        public FightReward FightWon(Enemy enemy)
        {
            var run = Run!;
            if (_pendingBoss)
            {
                bool isFinal = _pendingFinal;
                var loot = isFinal
                    ? LootTable.GenerateFinalBossLoot(run.Player.Level, Rng, run.Player, enemy)
                    : LootTable.GenerateBossLoot(run.Player.Level, run.WorldBossesDefeated + 1, Rng, run.Player, enemy);
                var outcome = Orchestrator.HandleBossVictory(run, enemy, loot, isFinal);
                run.Map = null;   // boss down: the next zone (or the final boss) gets a fresh map
                _pendingBoss = false;
                _preparedBoss = null;
                return new FightReward
                {
                    Enemy = enemy, Loot = outcome.Loot, LevelBefore = outcome.LevelBefore, LevelAfter = outcome.LevelAfter,
                    IsBoss = true, RunWon = outcome.FinalBossDefeated, NewlyUnlockedClass = outcome.NewlyUnlockedClass,
                };
            }
            else
            {
                var loot = LootTable.GenerateLoot(enemy, run.Player.Level, _pendingIsElite, Rng, run.Player);
                var outcome = Orchestrator.HandleCombatVictory(run, enemy, _pendingIsElite, loot, Rng, Shop.KillsAtLastRefresh);
                if (outcome.ShouldRefreshShop)
                    Shop.GenerateInventory(run, Rng);
                if (_pendingNode != null) run.EnsureMap().MoveTo(_pendingNode);
                _pendingNode = null;
                return new FightReward
                {
                    Enemy = enemy, Loot = outcome.Loot, LevelBefore = outcome.LevelBefore, LevelAfter = outcome.LevelAfter,
                };
            }
        }

        /// <summary>The player died: the run is over.</summary>
        public void FightLost()
        {
            _pendingNode = null;
            _pendingBoss = false;
        }

        /// <summary>Forget the run (after the run end screen).</summary>
        public void EndRun() => Run = null;

        // ── Camp ──────────────────────────────────────────────────────

        /// <summary>Leave camp: heal if this camp heals (campfire, new map, or 3 wins since the last rest).</summary>
        /// <returns>The HP actually gained (0 if already full), or null if this camp doesn't heal.</returns>
        public int? LeaveCamp(bool heals)
        {
            if (!heals || Run == null) return null;
            int before = Run.Player.Hp;
            RunFlow.ExecuteRest(Run);
            return Run.Player.Hp - before;
        }

        // ── Helpers ───────────────────────────────────────────────────

        /// <summary>Loads the profile from slot 1 (copying the old single save there first, like MainForm).</summary>
        private void TryLoadProfile()
        {
            try
            {
                string legacyPath = GamePaths.LegacySaveFile;
                string slot1Path = GamePaths.SaveSlotFile(1);
                if (File.Exists(legacyPath) && !File.Exists(slot1Path))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(slot1Path)!);
                    File.Copy(legacyPath, slot1Path);
                }
                if (File.Exists(slot1Path))
                    Profile = SaveSystem.LoadFromFile(slot1Path, AllSpells).Profile;
            }
            catch { /* non-fatal */ }
        }
    }
}

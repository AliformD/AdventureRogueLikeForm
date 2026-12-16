using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    public class SaveFileDto
    {
        public int SaveVersion { get; set; } = 1;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
        public ProfileStateDto Profile { get; set; } = new ProfileStateDto();
        public RunStateDto? Run { get; set; }
    }

    public class ProfileStateDto
    {
        public List<string> UnlockedClasses { get; set; } = new List<string>();
        public Dictionary<string, SpellOwnershipDto> SpellOwnership { get; set; } = new();
    }

    public class SpellOwnershipDto
    {
        public bool Purchased { get; set; }
        public int? PurchasePrice { get; set; }
        public DateTime? PurchasedUtc { get; set; }
    }

    public class RunStateDto
    {
        public bool RunActive { get; set; }
        public int CurrentBiomeIndex { get; set; }
        public List<BiomeType> ActiveBiomeTypes { get; set; } = new();
        public int KillCounter { get; set; }
        public int TotalKills { get; set; }
        public int WorldBossesDefeated { get; set; }
        public bool FinalBossDefeated { get; set; }
        /// <summary>Seed of the run, so it can be shared and replayed. Empty in older saves.</summary>
        public string RunSeed { get; set; } = string.Empty;
        public int AdventureStepIndex { get; set; }
        /// <summary>The adventure map being walked. Null in older saves (a new one is made when needed).</summary>
        public AdventureMap? Map { get; set; }
        public CharacterStateDto Player { get; set; } = new CharacterStateDto();
    }

    public class CharacterStateDto
    {
        /// <summary>Talent save format written today (see <see cref="TalentFormat"/>).</summary>
        public const int CurrentTalentFormat = 2;

        public int Level { get; set; }
        public int MaxLevel { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;

        public int XP { get; set; }
        public int XPToNextLevel { get; set; }

        public int TalentPoints { get; set; }
        /// <summary>
        /// Old saves spelled this "TalenPoints". Reading it still works; it is never written again.
        /// </summary>
        [JsonProperty("TalenPoints")]
        private int LegacyTalenPoints { set { if (value > 0 && TalentPoints == 0) TalentPoints = value; } get => 0; }
        public bool ShouldSerializeLegacyTalenPoints() => false;
        /// <summary>Talent id to rank. Talent bonuses are NOT in the stats below: they are worked out from these.</summary>
        public Dictionary<string, int> TalentRanks { get; set; } = new();
        public int TalentRespecs { get; set; }
        /// <summary>2 = stats are saved without talent bonuses (the talent trees). 0/1 = older saves.</summary>
        public int TalentFormat { get; set; }
        public Dictionary<string, int> Materials { get; set; } = new();

        public int GoldCoins { get; set; }
        public int SilverCoins { get; set; }
        public int CopperCoins { get; set; }

        public int InventorySize { get; set; }
        public List<ItemStackDto> BagItems { get; set; } = new();
        public List<string> EquippedGearItemIds { get; set; } = new();
        public List<string> EquippedSpellKeys { get; set; } = new();

        public int Hp { get; set; }
        public int MaxHp { get; set; }
        public ResourceType ResourceType { get; set; } = ResourceType.Mana;
        public int Mana { get; set; }
        public int MaxMana { get; set; }
        public int ManaRegen { get; set; }
        public int HpRegen { get; set; }
        public int Spirit { get; set; }
        public int Armor            { get; set; }
        public int DodgeRating      { get; set; }
        public int ParryRating      { get; set; }
        public int Block            { get; set; }
        public int MasteryRating    { get; set; }
        public int CritRating       { get; set; }
        public int CritEffectRating { get; set; }
        public int HitRating        { get; set; }
        public int Haste            { get; set; }
        public int Versatility      { get; set; }
        public float Speed          { get; set; }
        public int Leech            { get; set; }
        public int Intellect { get; set; }
        public int Strength { get; set; }
        public int Dexterity { get; set; }
        public int BonusSpellPower { get; set; }
        public int BonusAttackPower { get; set; }
        public int SpellPower { get; set; }
        public int AttackPower { get; set; }
    }

    public class ItemStackDto
    {
        public int SlotIndex { get; set; }
        public string ItemType { get; set; } = string.Empty;
        public string ItemId { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public int MaxStack { get; set; } = 1;
        public bool IsStackable { get; set; }
    }

    public class LoadedGameState
    {
        public ProfileStateDto Profile { get; set; } = new ProfileStateDto();
        public GameRun? Run { get; set; }
    }

    public class SaveSlotInfo
    {
        public bool HasSave { get; set; }
        public string CharacterName { get; set; } = string.Empty;
        public string ClassName { get; set; } = string.Empty;
        public int Level { get; set; }
        public int WorldBossesDefeated { get; set; }
        public DateTime LastSaved { get; set; }
    }

    /// <summary>
    /// Versioned JSON save/load service.
    /// Uses stable IDs for spells/items so saves remain resilient to future object shape changes.
    /// </summary>
    public static class SaveSystem
    {
        private const int CurrentSaveVersion = 1;

        public static SaveFileDto CaptureSave(GameRun? run, List<Spell> allSpells, ProfileStateDto? profile = null)
        {
            DebugLogger.Log();
            var dto = new SaveFileDto
            {
                SaveVersion = CurrentSaveVersion,
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
                Profile = profile ?? BuildDefaultProfile(allSpells),
                Run = run == null ? null : CaptureRun(run),
            };

            return dto;
        }

        public static SaveSlotInfo GetSlotInfo(string filePath)
        {
            if (!File.Exists(filePath))
                return new SaveSlotInfo { HasSave = false };
            try
            {
                string json = File.ReadAllText(filePath);
                var dto = JsonConvert.DeserializeObject<SaveFileDto>(json) ?? new SaveFileDto();
                bool hasRun = dto.Run != null;
                return new SaveSlotInfo
                {
                    HasSave = hasRun,
                    CharacterName = dto.Run?.Player.Name ?? string.Empty,
                    ClassName = dto.Run?.Player.ClassType ?? string.Empty,
                    Level = dto.Run?.Player.Level ?? 0,
                    WorldBossesDefeated = dto.Run?.WorldBossesDefeated ?? 0,
                    LastSaved = dto.UpdatedUtc,
                };
            }
            catch { return new SaveSlotInfo { HasSave = false }; }
        }

        public static void SaveToFile(string filePath, GameRun? run, List<Spell> allSpells, ProfileStateDto? profile = null)
        {
            DebugLogger.Log();
            var dto = CaptureSave(run, allSpells, profile);
            string json = JsonConvert.SerializeObject(dto, Formatting.Indented);
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(filePath, json);
        }

        public static LoadedGameState LoadFromFile(string filePath, List<Spell> allSpells)
        {
            DebugLogger.Log();
            if (!File.Exists(filePath))
            {
                return new LoadedGameState
                {
                    Profile = BuildDefaultProfile(allSpells),
                    Run = null
                };
            }

            string json = File.ReadAllText(filePath);
            var dto = JsonConvert.DeserializeObject<SaveFileDto>(json) ?? new SaveFileDto();

            if (dto.SaveVersion > CurrentSaveVersion)
                throw new InvalidOperationException($"Unsupported save version {dto.SaveVersion}. Current version: {CurrentSaveVersion}.");

            NormalizeProfile(dto.Profile, allSpells);

            return new LoadedGameState
            {
                Profile = dto.Profile,
                Run = dto.Run == null ? null : HydrateRun(dto.Run, allSpells)
            };
        }

        public static bool IsSpellUsableForPlayer(Spell spell, Character player, ProfileStateDto profile)
        {
            DebugLogger.Log();
            if (player.Level < spell.UnlockLevel) return false;

            string key = spell.GetStableKey();
            if (!profile.SpellOwnership.TryGetValue(key, out var ownership))
                return false;

            return ownership.Purchased;
        }

        /// <summary>
        /// Resets all purchased spell unlocks back to defaults (starter spells only).
        /// Called when the player starts a new run after death. Preserves UnlockedClasses.
        /// </summary>
        public static void ResetSpellOwnership(ProfileStateDto profile, List<Spell> allSpells)
        {
            DebugLogger.Log();
            profile.SpellOwnership = new Dictionary<string, SpellOwnershipDto>();
            foreach (var spell in allSpells)
            {
                string key = spell.GetStableKey();
                profile.SpellOwnership[key] = new SpellOwnershipDto
                {
                    Purchased = spell.UnlockLevel <= 1
                };
            }
        }

        /// <summary>Returns the gold cost to purchase a spell: 3 × its unlock level.</summary>
        public static int GetSpellPurchaseCost(Spell spell) => 3 * spell.UnlockLevel;

        /// <summary>
        /// Attempts to purchase a spell for the player. Deducts gold on success.
        /// Returns true if the purchase succeeded, false if insufficient gold or already purchased.
        /// </summary>
        public static bool TryPurchaseSpell(Spell spell, Character player, ProfileStateDto profile)
        {
            DebugLogger.Log();
            if (player.Level < spell.UnlockLevel) return false;

            string key = spell.GetStableKey();
            if (profile.SpellOwnership.TryGetValue(key, out var existing) && existing.Purchased)
                return false; // already owned

            int cost = GetSpellPurchaseCost(spell);
            if (player.GoldCoins < cost) return false;

            player.GoldCoins -= cost;

            profile.SpellOwnership[key] = new SpellOwnershipDto
            {
                Purchased = true,
                PurchasePrice = cost,
                PurchasedUtc = DateTime.UtcNow
            };
            return true;
        }

        private static ProfileStateDto BuildDefaultProfile(List<Spell> allSpells)
        {
            DebugLogger.Log();
            var profile = new ProfileStateDto
            {
                UnlockedClasses = new List<string>(GameRun.BaseUnlockedClasses)
            };

            foreach (var spell in allSpells)
            {
                string key = spell.GetStableKey();
                if (!profile.SpellOwnership.ContainsKey(key))
                {
                    // Level-1 starter spells are given for free; all others must be purchased.
                    profile.SpellOwnership[key] = new SpellOwnershipDto
                    {
                        Purchased = spell.UnlockLevel <= 1
                    };
                }
            }

            return profile;
        }

        private static void NormalizeProfile(ProfileStateDto profile, List<Spell> allSpells)
        {
            DebugLogger.Log();

            profile.UnlockedClasses ??= new List<string>();
            profile.SpellOwnership ??= new Dictionary<string, SpellOwnershipDto>();

            if (profile.UnlockedClasses.Count == 0)
                profile.UnlockedClasses = new List<string>(GameRun.BaseUnlockedClasses);
            // A class added to the starting pool later (Druid, 2026-12-16) shows up in old profiles too.
            foreach (var cls in GameRun.BaseUnlockedClasses)
                if (!profile.UnlockedClasses.Contains(cls)) profile.UnlockedClasses.Add(cls);

            foreach (var spell in allSpells)
            {
                string key = spell.GetStableKey();
                if (!profile.SpellOwnership.ContainsKey(key))
                {
                    profile.SpellOwnership[key] = new SpellOwnershipDto
                    {
                        Purchased = spell.UnlockLevel <= 1
                    };
                }
            }

            GameRun.UnlockedClasses = profile.UnlockedClasses.Distinct().ToList();
        }

        private static RunStateDto CaptureRun(GameRun run)
        {
            DebugLogger.Log();
            return new RunStateDto
            {
                RunActive = run.RunActive,
                CurrentBiomeIndex = run.CurrentBiomeIndex,
                ActiveBiomeTypes = run.ActiveBiomes.Select(b => b.Type).ToList(),
                KillCounter = run.KillCounter,
                TotalKills = run.TotalKills,
                WorldBossesDefeated = run.WorldBossesDefeated,
                FinalBossDefeated = run.FinalBossDefeated,
                RunSeed = run.RunSeed,
                AdventureStepIndex = run.AdventureStepIndex,
                Map = run.Map,
                Player = CaptureCharacter(run.Player)
            };
        }

        internal static CharacterStateDto CaptureCharacter(Character c)
        {
            DebugLogger.Log();
            var bag = new List<ItemStackDto>();
            for (int i = 0; i < c.Bag.Count; i++)
            {
                if (c.Bag[i] is GearItem g)
                {
                    bag.Add(new ItemStackDto
                    {
                        SlotIndex = i,
                        ItemType = "Gear",
                        ItemId = g.ItemId,
                        Quantity = 1,
                        MaxStack = 1,
                        IsStackable = false,
                    });
                }
                else if (c.Bag[i] is ConsumableItem potion)
                {
                    bag.Add(new ItemStackDto
                    {
                        SlotIndex = i,
                        ItemType = "Consumable",
                        ItemId = potion.ItemName,
                        Quantity = potion.StackCount,
                        MaxStack = potion.MaxStack,
                        IsStackable = true,
                    });
                }
            }

            return new CharacterStateDto
            {
                Level = c.Level,
                MaxLevel = c.MaxLevel,
                Name = c.Name,
                ClassType = c.ClassType,
                XP = c.XP,
                XPToNextLevel = c.XPToNextLevel,
                TalentPoints = c.TalentPoints,
                TalentRanks = new Dictionary<string, int>(c.TalentRanks),
                TalentRespecs = c.TalentRespecs,
                TalentFormat = CharacterStateDto.CurrentTalentFormat,
                Materials = new Dictionary<string, int>(c.Materials),
                GoldCoins = c.GoldCoins,
                SilverCoins = c.SilverCoins,
                CopperCoins = c.CopperCoins,
                InventorySize = c.InventorySize,
                BagItems = bag,
                EquippedGearItemIds = (c.EquippedGear ?? new List<GearItem>()).Select(g => g.ItemId).ToList(),
                EquippedSpellKeys = (c.EquippedSpells ?? new List<Spell>()).Select(s => s.GetStableKey()).ToList(),
                Hp = c.Hp,
                MaxHp = c.MaxHp - TalentEffects.LayerAmount(c, nameof(Character.MaxHp)),
                ResourceType = c.ResourceType,
                Mana = c.Mana,
                MaxMana = c.MaxMana - TalentEffects.LayerAmount(c, nameof(Character.MaxMana)),
                ManaRegen = c.ManaRegen,
                HpRegen = c.HpRegen,
                Spirit = c.Spirit - TalentEffects.LayerAmount(c, nameof(Character.Spirit)),
                Armor = c.Armor - TalentEffects.LayerAmount(c, nameof(Character.Armor)),
                DodgeRating      = c.DodgeRating,
                ParryRating      = c.ParryRating,
                Block            = c.Block,
                MasteryRating    = c.MasteryRating,
                CritRating       = c.CritRating,
                CritEffectRating = c.CritEffectRating,
                HitRating        = c.HitRating,
                Haste            = c.Haste,
                Versatility      = c.Versatility,
                Speed            = c.Speed,
                Leech = c.Leech,
                Intellect = c.Intellect - TalentEffects.LayerAmount(c, nameof(Character.Intellect)),
                Strength = c.Strength,
                Dexterity = c.Dexterity - TalentEffects.LayerAmount(c, nameof(Character.Dexterity)),
                BonusSpellPower = c.BonusSpellPower,
                BonusAttackPower = c.BonusAttackPower,
                SpellPower = c.SpellPower,
                AttackPower = c.AttackPower,
            };
        }

        private static GameRun HydrateRun(RunStateDto dto, List<Spell> allSpells)
        {
            DebugLogger.Log();
            var player = HydrateCharacter(dto.Player, allSpells);

            var biomes = dto.ActiveBiomeTypes
                .Select(t => BiomeDefinitions.All.FirstOrDefault(b => b.Type == t))
                .Where(b => b != null)
                .Cast<Biome>()
                .ToArray();

            if (biomes.Length == 0)
                biomes = BiomeDefinitions.All.Take(3).ToArray();

            int biomeIndex = Math.Clamp(dto.CurrentBiomeIndex, 0, biomes.Length - 1);

            var run = GameRun.HydrateFromSave(
                player,
                biomes,
                biomeIndex,
                dto.KillCounter,
                dto.TotalKills,
                dto.WorldBossesDefeated,
                dto.FinalBossDefeated,
                dto.RunActive,
                dto.RunSeed,
                dto.AdventureStepIndex);
            run.Map = dto.Map;
            return run;
        }

        internal static Character HydrateCharacter(CharacterStateDto dto, List<Spell> allSpells)
        {
            DebugLogger.Log();
            var c = new Character
            {
                Level = dto.Level,
                MaxLevel = dto.MaxLevel,
                Name = dto.Name,
                ClassType = dto.ClassType,
                // Old saves used XP numbers 10x smaller: scale them up once.
                XP = dto.XPToNextLevel > 0 && dto.XPToNextLevel < Character.XpNeededForLevel(dto.Level) / 2
                    ? dto.XP * Character.XpScale
                    : dto.XP,
                XPToNextLevel = Character.XpNeededForLevel(dto.Level),
                TalentPoints = dto.TalentPoints,
                TalentRanks = dto.TalentRanks ?? new Dictionary<string, int>(),
                TalentRespecs = dto.TalentRespecs,
                Materials = dto.Materials ?? new Dictionary<string, int>(),
                GoldCoins = dto.GoldCoins,
                SilverCoins = dto.SilverCoins,
                CopperCoins = dto.CopperCoins,
                InventorySize = dto.InventorySize,
                Hp = dto.Hp,
                MaxHp = dto.MaxHp,
                ResourceType = dto.ResourceType,
                Mana = dto.Mana,
                MaxMana = dto.MaxMana,
                ManaRegen = dto.ManaRegen,
                HpRegen = dto.HpRegen,
                Spirit = dto.Spirit,
                Armor            = dto.Armor,
                DodgeRating      = dto.DodgeRating,
                ParryRating      = dto.ParryRating,
                Block            = dto.Block,
                MasteryRating    = dto.MasteryRating,
                CritRating       = dto.CritRating,
                CritEffectRating = dto.CritEffectRating,
                HitRating        = dto.HitRating,
                Haste            = dto.Haste,
                Versatility      = dto.Versatility,
                Speed            = dto.Speed,
                Leech = dto.Leech,
                Intellect = dto.Intellect,
                Strength = dto.Strength,
                Dexterity = dto.Dexterity,
                BonusSpellPower = dto.BonusSpellPower,
                BonusAttackPower = dto.BonusAttackPower,
                SpellPower = dto.SpellPower,
                AttackPower = dto.AttackPower,
                IsAlive = dto.Hp > 0,
            };

            var def = ClassDefinitionLoader.GetDefinition(c.ClassType);
            if (def?.LevelUpGrowth != null)
                c.GrowthTemplate = def.LevelUpGrowth;

            // Restore bag items using stable IDs.
            c.Bag = new List<object>();
            foreach (var entry in dto.BagItems.OrderBy(e => e.SlotIndex))
            {
                if (entry.ItemType == "Gear")
                {
                    var gear = LootGenerator.DecodeItemId(entry.ItemId);
                    if (gear != null)
                        c.Bag.Add(gear);
                }
                else if (entry.ItemType == "Consumable")
                {
                    var potion = ConsumableDefinitions.CreateByName(entry.ItemId);
                    if (potion != null && entry.Quantity > 0)
                    {
                        potion.StackCount = entry.Quantity;
                        c.Bag.Add(potion);
                    }
                }
            }

            c.EquippedGear = new List<GearItem>();
            foreach (string id in dto.EquippedGearItemIds)
            {
                var equipped = LootGenerator.DecodeItemId(id);
                if (equipped == null) continue;
                equipped.IsEquipped = true;
                c.EquippedGear.Add(equipped);
            }

            var spellMap = allSpells.ToDictionary(s => s.GetStableKey(), s => s);
            foreach (var talentSpell in TalentSpells.All)
                spellMap.TryAdd(talentSpell.GetStableKey(), talentSpell);
            c.EquippedSpells = dto.EquippedSpellKeys
                .Where(spellMap.ContainsKey)
                .Select(key => spellMap[key])
                .ToList();

            c.ClassSpells = allSpells.Where(s => s.SpellClass == c.ClassType).ToList();

            // Old saves (before the talent trees) had talent bonuses inside the stats:
            // take them out and refund the points. Ranks for talents that no longer exist are refunded too.
            if (TalentLibrary.IsLoaded)
                TalentLibrary.MigrateOldRanks(c, oldFormat: dto.TalentFormat < CharacterStateDto.CurrentTalentFormat);

            // Recompute Attack/Spell Power so saves made before a formula change
            // (e.g. Dexterity → Attack Power) pick up the current rules. This also puts the
            // talent stat bonuses back on (they are worked out from the ranks, never saved).
            c.UpdateCombatStats();
            TalentSpells.SyncLoadout(c);   // drop talent spells whose talent is gone
            // Loading must not heal you: keep the saved HP and resource (capped at the max).
            c.Hp = Math.Clamp(dto.Hp, 0, c.MaxHp);
            c.Mana = Math.Clamp(dto.Mana, 0, c.MaxMana);

            return c;
        }
    }
}

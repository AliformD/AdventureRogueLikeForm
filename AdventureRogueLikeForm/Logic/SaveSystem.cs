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
        public CharacterStateDto Player { get; set; } = new CharacterStateDto();
    }

    public class CharacterStateDto
    {
        public int StartLevel { get; set; }
        public int Level { get; set; }
        public int MaxLevel { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string UnspentTalentPoints { get; set; } = string.Empty;
        public int TalentPoints { get; set; }
        public string ClassType { get; set; } = string.Empty;

        public int XP { get; set; }
        public int XPToNextLevel { get; set; }

        public int GoldCoins { get; set; }
        public int SilverCoins { get; set; }
        public int CopperCoins { get; set; }

        public int InventorySize { get; set; }
        public List<ItemStackDto> BagItems { get; set; } = new();
        public List<string> EquippedGearItemIds { get; set; } = new();
        public List<string> EquippedSpellKeys { get; set; } = new();

        public int Hp { get; set; }
        public int MaxHp { get; set; }
        public int Mana { get; set; }
        public int MaxMana { get; set; }
        public int ManaRegen { get; set; }
        public int HpRegen { get; set; }
        public int Spirit { get; set; }
        public int Armor { get; set; }
        public float Dodge { get; set; }
        public float Parry { get; set; }
        public int Block { get; set; }
        public float Mastery { get; set; }
        public float Crit { get; set; }
        public float CritEffect { get; set; }
        public int Haste { get; set; }
        public float Versatility { get; set; }
        public float Speed { get; set; }
        public int Leech { get; set; }
        public int Intellect { get; set; }
        public int Strength { get; set; }
        public int Dexterity { get; set; }
        public int BonusSpellPower { get; set; }
        public int BonusAttackPower { get; set; }
        public int SpellPower { get; set; }
        public int AttackPower { get; set; }

        public bool IsInCombat { get; set; }
        public bool HasDebuff { get; set; }
        public bool HasBuff { get; set; }
        public List<string> Buffs { get; set; } = new();
        public List<string> Debuffs { get; set; } = new();
        public bool IsStunned { get; set; }
        public bool IsFeared { get; set; }
        public bool IsIncapacitated { get; set; }
        public bool IsAlive { get; set; }

        public int PlayerCraftingLevel { get; set; }
        public bool CanEquipPrimaryWeapon { get; set; }
        public bool PrimaryWeaponIsEquipped { get; set; }
        public bool CanEquipOffHand { get; set; }
        public bool OffHandIsEquipped { get; set; }
        public bool FeetAreEquipped { get; set; }
        public bool CanEquipFeet { get; set; }
        public bool LegsAreEquipped { get; set; }
        public bool CanEquipLegs { get; set; }
        public bool PantsAreEquipped { get; set; }
        public bool CanEquipPants { get; set; }
        public bool BeltIsEquipped { get; set; }
        public bool CanEquipBelt { get; set; }
        public bool ChestIsEquipped { get; set; }
        public bool CanEquipChest { get; set; }
        public bool ShouldersAreEquipped { get; set; }
        public bool CanEquipShoulders { get; set; }
        public bool HeadIsEquipped { get; set; }
        public bool CanEquipHead { get; set; }
        public bool WristIsEquipped { get; set; }
        public bool CanEquipWrist { get; set; }
        public bool HandsAreEquipped { get; set; }
        public bool CanEquipHands { get; set; }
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

        private static ProfileStateDto BuildDefaultProfile(List<Spell> allSpells)
        {
            DebugLogger.Log();
            var profile = new ProfileStateDto
            {
                UnlockedClasses = new List<string>(GameRun.UnlockedClasses)
            };

            foreach (var spell in allSpells)
            {
                string key = spell.GetStableKey();
                if (!profile.SpellOwnership.ContainsKey(key))
                {
                    profile.SpellOwnership[key] = new SpellOwnershipDto
                    {
                        // preserve existing behavior for now; you can flip this false when shop launches
                        Purchased = true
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

            foreach (var spell in allSpells)
            {
                string key = spell.GetStableKey();
                if (!profile.SpellOwnership.ContainsKey(key))
                {
                    profile.SpellOwnership[key] = new SpellOwnershipDto { Purchased = true };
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
                Player = CaptureCharacter(run.Player)
            };
        }

        private static CharacterStateDto CaptureCharacter(Character c)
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
            }

            return new CharacterStateDto
            {
                StartLevel = c.startinglevel,
                Level = c.Level,
                MaxLevel = c.MaxLevel,
                Name = c.Name,
                Description = c.Description,
                UnspentTalentPoints = c.UnspentTalenPoints,
                TalentPoints = c.TalenPoints,
                ClassType = c.ClassType,
                XP = c.XP,
                XPToNextLevel = c.XPToNextLevel,
                GoldCoins = c.GoldCoins,
                SilverCoins = c.SilverCoins,
                CopperCoins = c.CopperCoins,
                InventorySize = c.InventorySize,
                BagItems = bag,
                EquippedGearItemIds = (c.EquippedGear ?? new List<GearItem>()).Select(g => g.ItemId).ToList(),
                EquippedSpellKeys = (c.EquippedSpells ?? new List<Spell>()).Select(s => s.GetStableKey()).ToList(),
                Hp = c.Hp,
                MaxHp = c.MaxHp,
                Mana = c.Mana,
                MaxMana = c.MaxMana,
                ManaRegen = c.ManaRegen,
                HpRegen = c.HpRegen,
                Spirit = c.Spirit,
                Armor = c.Armor,
                Dodge = c.Dodge,
                Parry = c.Parry,
                Block = c.Block,
                Mastery = c.Mastery,
                Crit = c.Crit,
                CritEffect = c.CritEffect,
                Haste = c.Haste,
                Versatility = c.Versatility,
                Speed = c.Speed,
                Leech = c.Leech,
                Intellect = c.Intellect,
                Strength = c.Strength,
                Dexterity = c.Dexterity,
                BonusSpellPower = c.BonusSpellPower,
                BonusAttackPower = c.BonusAttackPower,
                SpellPower = c.SpellPower,
                AttackPower = c.AttackPower,
                IsInCombat = c.IsInCombat,
                HasDebuff = c.HasDebuff,
                HasBuff = c.HasBuff,
                Buffs = c.Buffs?.ToList() ?? new List<string>(),
                Debuffs = c.Debuffs?.ToList() ?? new List<string>(),
                IsStunned = c.IsStunned,
                IsFeared = c.IsFeared,
                IsIncapacitated = c.IsIncapacitated,
                IsAlive = c.IsAlive,
                PlayerCraftingLevel = c.PlayerCraftingLevel,
                CanEquipPrimaryWeapon = c.CanEquipPrimaryWeapon,
                PrimaryWeaponIsEquipped = c.PrimaryWeaponIsEquipped,
                CanEquipOffHand = c.CanEquipOffHand,
                OffHandIsEquipped = c.OffHandIsEquipped,
                FeetAreEquipped = c.FeetAreEquipped,
                CanEquipFeet = c.CanEquipFeet,
                LegsAreEquipped = c.LegsAreEquipped,
                CanEquipLegs = c.CanEquipLegs,
                PantsAreEquipped = c.PantsAreEquipped,
                CanEquipPants = c.CanEquipPants,
                BeltIsEquipped = c.BeltIsEquipped,
                CanEquipBelt = c.CanEquipBelt,
                ChestIsEquipped = c.ChestIsEquipped,
                CanEquipChest = c.CanEquipChest,
                ShouldersAreEquipped = c.ShouldersAreEquipped,
                CanEquipShoulders = c.CanEquipShoulders,
                HeadIsEquipped = c.HeadIsEquipped,
                CanEquipHead = c.CanEquipHead,
                WristIsEquipped = c.WristIsEquipped,
                CanEquipWrist = c.CanEquipWrist,
                HandsAreEquipped = c.HandsAreEquipped,
                CanEquipHands = c.CanEquipHands,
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

            return GameRun.HydrateFromSave(
                player,
                biomes,
                biomeIndex,
                dto.KillCounter,
                dto.TotalKills,
                dto.WorldBossesDefeated,
                dto.FinalBossDefeated,
                dto.RunActive);
        }

        private static Character HydrateCharacter(CharacterStateDto dto, List<Spell> allSpells)
        {
            DebugLogger.Log();
            var c = new Character
            {
                startinglevel = dto.StartLevel,
                Level = dto.Level,
                MaxLevel = dto.MaxLevel,
                Name = dto.Name,
                Description = dto.Description,
                UnspentTalenPoints = dto.UnspentTalentPoints,
                TalenPoints = dto.TalentPoints,
                ClassType = dto.ClassType,
                XP = dto.XP,
                XPToNextLevel = dto.XPToNextLevel,
                GoldCoins = dto.GoldCoins,
                SilverCoins = dto.SilverCoins,
                CopperCoins = dto.CopperCoins,
                InventorySize = dto.InventorySize,
                Hp = dto.Hp,
                MaxHp = dto.MaxHp,
                Mana = dto.Mana,
                MaxMana = dto.MaxMana,
                ManaRegen = dto.ManaRegen,
                HpRegen = dto.HpRegen,
                Spirit = dto.Spirit,
                Armor = dto.Armor,
                Dodge = dto.Dodge,
                Parry = dto.Parry,
                Block = dto.Block,
                Mastery = dto.Mastery,
                Crit = dto.Crit,
                CritEffect = dto.CritEffect,
                Haste = dto.Haste,
                Versatility = dto.Versatility,
                Speed = dto.Speed,
                Leech = dto.Leech,
                Intellect = dto.Intellect,
                Strength = dto.Strength,
                Dexterity = dto.Dexterity,
                BonusSpellPower = dto.BonusSpellPower,
                BonusAttackPower = dto.BonusAttackPower,
                SpellPower = dto.SpellPower,
                AttackPower = dto.AttackPower,
                IsInCombat = dto.IsInCombat,
                HasDebuff = dto.HasDebuff,
                HasBuff = dto.HasBuff,
                Buffs = dto.Buffs?.ToList() ?? new List<string>(),
                Debuffs = dto.Debuffs?.ToList() ?? new List<string>(),
                IsStunned = dto.IsStunned,
                IsFeared = dto.IsFeared,
                IsIncapacitated = dto.IsIncapacitated,
                IsAlive = dto.IsAlive || dto.Hp > 0,
                PlayerCraftingLevel = dto.PlayerCraftingLevel,
                CanEquipPrimaryWeapon = dto.CanEquipPrimaryWeapon,
                PrimaryWeaponIsEquipped = dto.PrimaryWeaponIsEquipped,
                CanEquipOffHand = dto.CanEquipOffHand,
                OffHandIsEquipped = dto.OffHandIsEquipped,
                FeetAreEquipped = dto.FeetAreEquipped,
                CanEquipFeet = dto.CanEquipFeet,
                LegsAreEquipped = dto.LegsAreEquipped,
                CanEquipLegs = dto.CanEquipLegs,
                PantsAreEquipped = dto.PantsAreEquipped,
                CanEquipPants = dto.CanEquipPants,
                BeltIsEquipped = dto.BeltIsEquipped,
                CanEquipBelt = dto.CanEquipBelt,
                ChestIsEquipped = dto.ChestIsEquipped,
                CanEquipChest = dto.CanEquipChest,
                ShouldersAreEquipped = dto.ShouldersAreEquipped,
                CanEquipShoulders = dto.CanEquipShoulders,
                HeadIsEquipped = dto.HeadIsEquipped,
                CanEquipHead = dto.CanEquipHead,
                WristIsEquipped = dto.WristIsEquipped,
                CanEquipWrist = dto.CanEquipWrist,
                HandsAreEquipped = dto.HandsAreEquipped,
                CanEquipHands = dto.CanEquipHands,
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
            c.EquippedSpells = dto.EquippedSpellKeys
                .Where(spellMap.ContainsKey)
                .Select(key => spellMap[key])
                .ToList();

            c.ClassSpells = allSpells.Where(s => s.SpellClass == c.ClassType).ToList();

            return c;
        }
    }
}

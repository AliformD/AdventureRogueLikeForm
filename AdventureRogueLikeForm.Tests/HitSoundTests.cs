using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Work Notes 6: every school and weapon gets its own hit sound.</summary>
public class HitSoundTests
{
    private static Spell S(string name, SpellSchool school) => new() { SpellName = name, School = school };

    [Theory]
    [InlineData("Fireball", SpellSchool.Fire, HitKind.Fire)]
    [InlineData("Frostbolt", SpellSchool.Frost, HitKind.Frost)]
    [InlineData("Lightning Bolt", SpellSchool.Nature, HitKind.Lightning)]
    [InlineData("Poison Spit", SpellSchool.Nature, HitKind.Poison)]
    [InlineData("Wrath", SpellSchool.Nature, HitKind.Nature)]
    [InlineData("Shadow Bolt", SpellSchool.Shadow, HitKind.Shadow)]
    [InlineData("Curse of Agony", SpellSchool.Shadow, HitKind.Curse)]
    [InlineData("Smite", SpellSchool.Holy, HitKind.Holy)]
    [InlineData("Arcane Missiles", SpellSchool.Arcane, HitKind.Arcane)]
    public void Spells_UseTheirSchool(string name, SpellSchool school, HitKind expected)
        => Assert.Equal(expected, HitSounds.ForSpell(S(name, school), "Mage", null));

    [Theory]
    [InlineData("Dagger", HitKind.Dagger)]
    [InlineData("Mace", HitKind.Blunt)]
    [InlineData("Two-Handed Axe", HitKind.Axe)]
    [InlineData("Two-Handed Sword", HitKind.Sword)]
    [InlineData("Bow", HitKind.Arrow)]
    public void WeaponSwings_UseTheWeapon(string weapon, HitKind expected)
        => Assert.Equal(expected, HitSounds.ForWeapon("Warrior", weapon));

    [Fact]
    public void Monk_PunchesUnarmed_AndBeastsClaw()
    {
        Assert.Equal(HitKind.Unarmed, HitSounds.ForWeapon("Monk", null));
        Assert.Equal(HitKind.Claw, HitSounds.ForEnemyAttack(new Enemy("Wolf", "Warrior", "Beast", 100, 1, 0, 1, false)));
    }

    [Fact]
    public void CastName_ReadsWhoeverCast_AndIsNullForPlainHits()
    {
        var enemy = new Enemy("Goblin", "Shaman", "Humanoid", 100, 1, 0, 1, false);
        Assert.Equal("Fireball", HitSounds.CastName(new[] { new LogEntry("  ⚡ You cast Fireball!  [-20 mana]", LogLevel.Damage) }, enemy));
        Assert.Equal("Lightning Bolt", HitSounds.CastName(new[] { new LogEntry("Goblin casts Lightning Bolt!", LogLevel.EnemyAttack) }, enemy));
        Assert.Null(HitSounds.CastName(new[] { new LogEntry("Goblin attacks for 5 damage.", LogLevel.EnemyAttack) }, enemy));
    }

    [Fact]
    public void FromLog_FindsTheSpellYouCast()
    {
        var player = new Character { Name = "Hero", ClassType = "Mage" };
        var enemy = new Enemy("Goblin", "Warrior", "Humanoid", 100, 1, 0, 1, false);
        var loadout = new List<Spell> { S("Fireball", SpellSchool.Fire) };
        var log = new[] { new LogEntry("  ⚡ You cast Fireball!  [-20 mana]", LogLevel.Damage) };
        Assert.Equal(HitKind.Fire, HitSounds.FromLog(log, player, loadout, enemy));
    }

    [Fact]
    public void EverySound_HasAFile()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "Data");
        var config = AudioConfigLoader.Load(Path.Combine(dir, "audio_config.json"));
        foreach (HitKind kind in Enum.GetValues<HitKind>())
        {
            if (kind == HitKind.Generic) continue;
            var role = HitSounds.SoundFor(kind);
            Assert.True(config.ContainsKey(role), $"{role} not in audio_config.json");
            Assert.True(File.Exists(config[role]), $"missing file {config[role]}");
            Assert.Equal(AudioChannel.Combat, role.GetChannel());
        }
    }
}

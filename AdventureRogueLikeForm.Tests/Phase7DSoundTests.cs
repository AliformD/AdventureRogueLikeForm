using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Tests for Phase 7D-3: the sound list in audio_config.json.</summary>
public class Phase7DSoundTests
{
    // Sounds the game is ready for but which still need a file (see the PR).
    private static readonly string[] WaitingForFiles = { "PlayerHealed", "EnemyDefeated" };

    private static Dictionary<string, string> Config()
        => JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(FightSimulator.FindDataFile("audio_config.json")))!;

    [Fact]
    public void EveryEntry_IsARealSoundRole()
    {
        foreach (var key in Config().Keys)
            Assert.True(Enum.TryParse<SoundRole>(key, out _), $"'{key}' is not a SoundRole");
    }

    [Fact]
    public void EveryConfiguredFile_Exists_ExceptTheOnesWaitingForFiles()
    {
        string dataDir = Path.GetDirectoryName(FightSimulator.FindDataFile("audio_config.json"))!;
        foreach (var (role, file) in Config())
        {
            if (WaitingForFiles.Contains(role)) continue;
            Assert.True(File.Exists(Path.Combine(dataDir, file)), $"{role}: {file} is missing");
        }
    }

    [Fact]
    public void LeavingCamp_HasItsOwnSound()
        => Assert.Equal("Audio/UI/LeaveRest.mp3", Config()["LeaveRestMenu"]);

    [Theory]
    [InlineData(SoundRole.PlayerHit)]
    [InlineData(SoundRole.EnemyHitsPlayer)]
    [InlineData(SoundRole.PlayerHealed)]
    [InlineData(SoundRole.EnemyDefeated)]
    public void NewCombatSounds_UseTheCombatVolume(SoundRole role)
        => Assert.Equal(AudioChannel.Combat, role.GetChannel());
}

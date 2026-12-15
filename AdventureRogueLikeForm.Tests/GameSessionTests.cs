using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Session;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// GameSession is the game flow the Godot game drives (slots, new run, map, fights, rewards, saving).
/// These tests play it the way a player would, with the real data files.
/// </summary>
[Collection("Enemy spell library")]   // loads the shared data libraries and changes GamePaths
public class GameSessionTests : IDisposable
{
    private readonly string _userDir = Path.Combine(Path.GetTempPath(), "arl-session-" + Guid.NewGuid().ToString("N"));
    private readonly string _oldUserDir = GamePaths.UserDir;
    private readonly string _oldDataDir = GamePaths.DataDir;

    public GameSessionTests()
    {
        Directory.CreateDirectory(_userDir);
        GamePaths.UserDir = _userDir;
        GamePaths.DataDir = Path.GetDirectoryName(FightSimulator.FindDataFile("spells.json"))!;
    }

    public void Dispose()
    {
        GamePaths.UserDir = _oldUserDir;
        GamePaths.DataDir = _oldDataDir;
        GameRandom.End();
        try { Directory.Delete(_userDir, true); } catch { }
    }

    private static GameSession NewSession()
    {
        var s = new GameSession();
        s.Initialize();
        return s;
    }

    /// <summary>Fights until it ends, choosing moves like the simulator. True = won.</summary>
    private static bool PlayFight(GameSession session, Enemy enemy)
    {
        var engine = session.StartFight(enemy);
        for (int i = 0; i < 200; i++)
        {
            var action = FightSimulator.ChooseAction(engine, engine.Player, engine.PlayerLoadout);
            var round = engine.ExecuteRound(action);
            if (round.NotEnoughResource) round = engine.ExecuteRound(PlayerAction.Wait());
            if (round.CombatEnded) return round.Victory;
        }
        return false;
    }

    [Fact]
    public void NewRun_IsSavedToItsSlot()
    {
        var session = NewSession();
        var run = session.StartNewRun(2, "Warrior", "Tess", "abc123");

        Assert.Equal("Tess", run.Player.Name);
        Assert.Equal(2, session.ActiveSlot);
        Assert.True(File.Exists(GamePaths.SaveSlotFile(2)));
        var info = session.SlotInfo(2);
        Assert.True(info.HasSave);
        Assert.Equal("Warrior", info.ClassName);
        Assert.False(session.SlotInfo(1).HasSave);
    }

    [Fact]
    public void SameSeed_GivesTheSameMapAndFirstEnemy()
    {
        string Describe()
        {
            var s = NewSession();
            s.StartNewRun(1, "Mage", "A", "same-seed");
            var map = s.Map;
            var first = map.Reachable().First();
            var step = s.PlayMapNode(first);
            return string.Join(",", map.Nodes.Select(n => $"{n.Id}{n.Type}")) + "|" + step.Kind + step.Enemy?.Name + step.Enemy?.HP;
        }

        Assert.Equal(Describe(), Describe());
    }

    [Fact]
    public void PlayingTheMap_FightsGiveRewards_AndSaveLoadKeepsProgress()
    {
        var session = NewSession();
        session.StartNewRun(1, "Warrior", "Tess", "walk-the-map");
        int fightsWon = 0;

        for (int step = 0; step < 6 && !session.Map.AtBossGate; step++)
        {
            var node = session.Map.Reachable().OrderBy(n => n.Type == MapNodeType.Fight ? 0 : 1).First();
            var result = session.PlayMapNode(node);
            Assert.NotEqual(MapStepKind.NotReachable, result.Kind);
            if (result.Kind == MapStepKind.Fight)
            {
                session.Run!.Player.Hp = session.Run.Player.MaxHp;   // keep the hero alive for the test
                Assert.True(PlayFight(session, result.Enemy!), "a level-1 warrior should beat a level-1 fight");
                int goldBefore = session.Run.Player.GoldCoins;
                var reward = session.FightWon(result.Enemy!);
                Assert.True(reward.Loot.XPGained > 0);
                Assert.Equal(goldBefore + reward.Loot.GoldGained, session.Run.Player.GoldCoins);
                Assert.Equal(node.Id, session.Map.CurrentNodeId);   // a won fight moves you onto the stop
                fightsWon++;
            }
            else if (result.Kind == MapStepKind.Camp)
            {
                session.LeaveCamp(heals: true);
            }
        }
        Assert.True(fightsWon > 0);

        Assert.StartsWith("Game saved", session.Save());
        var player = session.Run!.Player;

        var reloaded = NewSession();
        Assert.Null(reloaded.LoadSlot(1));
        Assert.Equal(player.Level, reloaded.Run!.Player.Level);
        Assert.Equal(player.GoldCoins, reloaded.Run.Player.GoldCoins);
        Assert.Equal(player.Experience, reloaded.Run.Player.Experience);
        Assert.Equal(session.Map.CurrentNodeId, reloaded.Map.CurrentNodeId);
    }

    [Fact]
    public void Fleeing_LeavesTheStopOpen()
    {
        var session = NewSession();
        session.StartNewRun(1, "Rogue", "Ash", "flee-test");
        var fight = session.Map.Reachable().FirstOrDefault(n => n.Type == MapNodeType.Fight);
        if (fight == null) return;   // this seed starts with no fight

        var result = session.PlayMapNode(fight);
        session.FightFled();

        Assert.True(session.Map.CanReach(fight));
        Assert.Null(session.Map.CurrentNodeId);
    }

    [Fact]
    public void DeleteSlot_ForgetsTheActiveRun()
    {
        var session = NewSession();
        session.StartNewRun(3, "Mage", "Kai", null);
        session.DeleteSlot(3);

        Assert.Null(session.Run);
        Assert.False(session.SlotInfo(3).HasSave);
    }

    [Fact]
    public void Boss_IsReadyAtTheGate_AndWinningMovesToTheNextZone()
    {
        var session = NewSession();
        session.StartNewRun(1, "Warrior", "Tess", "boss-test");
        session.DevWalkToBoss();
        Assert.True(session.Map.AtBossGate);

        var boss = session.PrepareBossFight();
        Assert.True(boss.UsesScript);
        int zone = session.Run!.CurrentBiomeIndex;
        var reward = session.FightWon(boss);

        Assert.True(reward.IsBoss);
        Assert.False(reward.RunWon);
        Assert.Equal(1, session.Run.WorldBossesDefeated);
        Assert.Equal(zone + 1, session.Run.CurrentBiomeIndex);
        Assert.Null(session.Run.Map);   // fresh map for the new zone
    }

    [Fact]
    public void OldWinFormsSave_ImportsIntoASlot_AndLoads()
    {
        var session = NewSession();
        session.StartNewRun(1, "Mage", "Old Hero", "imp1");
        string oldGameSave = Path.Combine(_userDir, "old-game-saveslot1.arlsave.json");
        File.Copy(GamePaths.SaveSlotFile(1), oldGameSave);

        var fresh = NewSession();
        Assert.Null(fresh.ImportSave(oldGameSave, 3));
        Assert.Null(fresh.LoadSlot(3));
        Assert.Equal("Old Hero", fresh.Run!.Player.Name);
    }

    [Fact]
    public void BadFile_IsNotImported()
    {
        var session = NewSession();
        string junk = Path.Combine(_userDir, "junk.json");
        File.WriteAllText(junk, "not a save");
        Assert.NotNull(session.ImportSave(junk, 2));
        Assert.False(File.Exists(GamePaths.SaveSlotFile(2)));
    }
}

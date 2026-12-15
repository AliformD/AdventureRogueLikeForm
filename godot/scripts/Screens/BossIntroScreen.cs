using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>Before a boss: who waits, the level it expects, and a last chance to turn back.</summary>
public partial class BossIntroScreen : Screen
{
    private readonly bool _fromMap;
    public BossIntroScreen(bool fromMap) => _fromMap = fromMap;

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run!;
        bool final = run.WorldBossesDefeated >= 3;
        int req = final ? BossRegistry.GetLevelRequirement(BiomeType.Forest, 0)
                        : BossRegistry.GetLevelRequirement(run.CurrentBiome.Type, run.WorldBossesDefeated + 1);
        var boss = Session.PrepareBossFight();   // picked now, so the intro can name it

        var (panel, box) = Look.Window(18, 40);
        panel.CustomMinimumSize = new Vector2(900, 0);
        var skull = Look.Row(0, BoxContainer.AlignmentMode.Center);
        skull.AddChild(Look.Icon("skull", 120, Look.RedLight));
        box.AddChild(skull);
        box.AddChild(Look.Label(final ? "The Final Boss" : $"World Boss of {run.CurrentBiome.Name}", 48, Look.RedLight, title: true, align: HorizontalAlignment.Center));
        box.AddChild(Look.Label(boss.Name, 40, Look.GoldLight, title: true, align: HorizontalAlignment.Center, wrap: true));
        box.AddChild(Look.Label($"Level {boss.Level} {boss.Class}  ·  {boss.HP} HP", 24, Look.Text, align: HorizontalAlignment.Center));
        box.AddChild(Look.Label($"Recommended level {req}. You are level {run.Player.Level}.", 24,
            run.Player.Level >= req ? Look.HpGreen : Look.HpOrange, align: HorizontalAlignment.Center));
        box.AddChild(Look.Label($"HP {run.Player.Hp} / {run.Player.MaxHp}", 22, Look.Text, align: HorizontalAlignment.Center));
        var row = Look.Row(20, BoxContainer.AlignmentMode.Center);
        row.AddChild(Look.Button("Turn Back", () => Game.ShowScreen(_fromMap ? new MapScreen() : new HubScreen()), 300));
        var fight = Look.Button("Fight!", () =>
        {
            Game.ShowScreen(new CombatScreen(boss, isElite: false, isBoss: true));
        }, 300, 64, 28);
        fight.AddThemeColorOverride("font_color", Look.RedLight);
        row.AddChild(fight);
        box.AddChild(row);
        AddChild(Look.Centered(panel));
    }
}

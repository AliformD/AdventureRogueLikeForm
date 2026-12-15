using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// The town hub. In this early build: Adventure (the map), Camp, the boss, Save, and back to the menu.
/// Talents and Craft come later in Phase 5 (shown greyed out); everything else works.
/// </summary>
public partial class HubScreen : Screen
{
    private readonly string? _message;
    public HubScreen(string? message = null) => _message = message;

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run;
        if (run == null) { Game.ShowScreen(new StartScreen()); return; }
        var p = run.Player;
        Platform.GameAudio.Instance?.StopMusic();

        var root = Look.Row(40, BoxContainer.AlignmentMode.Center);

        // ── Hero card ──
        var (card, cb) = Look.Window(10, 28);
        card.CustomMinimumSize = new Vector2(560, 640);
        var color = Look.ClassColor(p.ClassType);
        var iconRow = Look.Row(0, BoxContainer.AlignmentMode.Center);
        iconRow.AddChild(Look.Icon(Look.ClassIcon(p.ClassType), 120, color));
        cb.AddChild(iconRow);
        cb.AddChild(Look.Label(p.Name, 40, Look.GoldLight, title: true, align: HorizontalAlignment.Center));
        cb.AddChild(Look.Label($"Level {p.Level} {p.ClassType}", 26, color, align: HorizontalAlignment.Center));
        var hp = new StatBar(Look.HpGreen, 34, colorByHealth: true); hp.Set(p.Hp, p.MaxHp, "HP");
        var res = new StatBar(Ui.CombatColors.Resource(p.ResourceType), 28); res.Set(p.Mana, p.MaxMana, p.ResourceName);
        var xp = new StatBar(Look.Gold.Darkened(0.2f), 22); xp.Set(p.XP, p.XPToNextLevel, "XP");
        cb.AddChild(hp); cb.AddChild(res); cb.AddChild(xp);
        cb.AddChild(Look.Label($"Gold: {p.GoldCoins}", 24, Look.WowYellow));
        cb.AddChild(Look.Label($"Zone: {run.CurrentBiome.Name}", 24, Look.Text));
        cb.AddChild(Look.Label($"World bosses defeated: {run.WorldBossesDefeated}/3", 22, Look.TextDim));
        cb.AddChild(Look.Label(run.CampHealReady ? "Camp will heal you." : $"Camp heals after {GameRun.FightsPerCampHeal - run.KillCounter} more win(s).", 20, Look.TextDim));
        cb.AddChild(Look.Label($"Seed: {run.RunSeed}", 18, Look.TextDim));
        root.AddChild(card);

        // ── Actions ──
        var (menu, mb) = Look.Window(14, 28);
        menu.CustomMinimumSize = new Vector2(620, 640);
        mb.AddChild(Title("Town", 48));
        // Always there (empty or not), so the buttons never jump when a message shows.
        var msg = Look.Label(_message ?? "", 20, Look.HpGreen, align: HorizontalAlignment.Center, wrap: true);
        msg.CustomMinimumSize = new Vector2(0, 30);
        mb.AddChild(msg);
        mb.AddChild(Look.Button("Adventure", () => Game.ShowScreen(new MapScreen()), 560, 70, 28));
        mb.AddChild(Look.Button("Camp", () => Game.ShowScreen(new CampScreen(heals: run.CampHealReady, backToMap: false)), 560));
        bool atGate = run.EnsureMap().AtBossGate;
        var boss = Look.Button(atGate ? "Fight the Boss" : "Boss (walk a whole path first)", () => Game.ShowScreen(new BossIntroScreen(fromMap: false)), 560);
        boss.Disabled = !atGate;
        mb.AddChild(boss);

        var later = new GridContainer { Columns = 2 };
        later.AddThemeConstantOverride("h_separation", 12);
        later.AddThemeConstantOverride("v_separation", 10);
        later.AddChild(Look.Button("Shop", () => Game.ShowScreen(new ShopScreen(() => new HubScreen())), 274, 48, 19));
        later.AddChild(Look.Button("Spells", () => Game.ShowScreen(new SpellBookScreen(() => new HubScreen())), 274, 48, 19));
        foreach (var name in new[] { "Talents", "Craft" })
        {
            var b = Look.Button(name, () => { }, 274, 48, 19);
            b.Disabled = true;
            b.TooltipText = "Coming in a later build (Phase 5 of the Godot plan). The WinForms game still has it.";
            later.AddChild(b);
        }
        later.AddChild(Look.Button("Character", () => Game.ShowScreen(new CharacterScreen(() => new HubScreen())), 274, 48, 19));
        later.AddChild(Look.Button("Inventory", () => Game.ShowScreen(new CharacterScreen(() => new HubScreen(), bag: true)), 274, 48, 19));
        later.AddChild(Look.Button("Stats", () => Game.ShowScreen(new CharacterScreen(() => new HubScreen())), 274, 48, 19));
        later.AddChild(Look.Button("Settings", () => Game.ShowScreen(new SettingsScreen(() => new HubScreen())), 274, 48, 19));
        mb.AddChild(later);
        mb.AddChild(Look.Spacer(0, expand: true));
        var bottom = Look.Row(12);
        bottom.AddChild(Look.Button("Save Run", () => Game.ShowScreen(new HubScreen(Session.Save())), 274, 54));
        bottom.AddChild(Look.Button("Main Menu", () => Game.ShowScreen(new StartScreen()), 274, 54));
        mb.AddChild(bottom);
        root.AddChild(menu);

        AddChild(Look.Centered(root));
    }
}

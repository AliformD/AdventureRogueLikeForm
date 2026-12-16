using System;
using System.IO;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Session;
using AdventureRogueLikeGodot.Platform;
using AdventureRogueLikeGodot.Screens;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot;

/// <summary>
/// The root node. It sets up the shared rules code (data folder, save folder), holds the
/// <see cref="GameSession"/>, and swaps one screen in at a time.
/// </summary>
public partial class Main : Control
{
    public GameSession Session { get; } = new();
    private Screen? _current;

    public override void _Ready()
    {
        Theme = Look.Theme;
        SetAnchorsPreset(LayoutPreset.FullRect);

        SetUpPaths();
        CrashLog.Install();
        Session.Initialize();
        GD.Print($"[Main] Data from {GamePaths.DataDir}, saves in {GamePaths.SaveDir}. {Session.AllSpells.Count} spells loaded.");

        AddChild(new GameAudio());
        if (!TryStartTestFight()) ShowScreen(new StartScreen());
    }

    /// <summary>
    /// For testing art and effects: start Godot with <c>-- --test-fight=Mage:Yeti</c> (class:creature) to jump
    /// straight into a fight against that creature, without touching any save slot.
    /// Add a level and spells to try a higher-level kit: <c>--test-fight=Druid:Wolf:20:Maul,Claw,Wrath</c>.
    /// <c>-- --test-talents=Warrior:30</c> opens the talent screen for that class at that level.
    /// </summary>
    private bool TryStartTestFight()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--test-victory="))
            {
                // A won fight that levels the hero up (and maybe drops loot), to check the victory screen.
                Session.StartNewRun(0, arg["--test-victory=".Length..], "Tester", null);
                var foe = EnemyGenerator.GenerateEnemy(1, Session.Run!.Player);
                Session.Run.Player.XP = Session.Run.Player.XPToNextLevel - 1;
                var reward = Session.FightWon(foe);
                var log = string.Join("\n", System.Linq.Enumerable.Range(1, 60).Select(i => $"Round {i}: a line of the combat log."));
                ShowScreen(new VictoryScreen(reward, log, backToMap: true));
                return true;
            }
            if (arg.StartsWith("--test-hero="))
            {
                // A hero with a bag full of sample gear (every armor type and rarity), potions and materials,
                // to check the item icons and the hero screen.
                Session.StartNewRun(0, arg["--test-hero=".Length..], "Tester", "test");
                FillTestBag(Session.Run!.Player);
                ShowScreen(new Screens.HeroScreen(() => new Screens.HubScreen()));
                return true;
            }
            if (arg.StartsWith("--test-talents="))
            {
                // The talent screen for a class at a level, e.g. --test-talents=Warrior:30
                var t = arg["--test-talents=".Length..].Split(':');
                Session.StartNewRun(0, t[0], "Tester", "test");
                int level = t.Length > 1 && int.TryParse(t[1], out int l) ? l : 20;
                while (Session.Run!.Player.Level < level) Session.Run.Player.LevelUp();
                ShowScreen(new TalentScreen(() => new HubScreen()));
                return true;
            }
            if (!arg.StartsWith("--test-fight=")) continue;
            var parts = arg["--test-fight=".Length..].Split(':');
            Session.StartNewRun(0, parts[0], "Tester", "test");
            // Optional: a level and a comma list of spells, e.g. --test-fight=Druid:Wolf:20:Maul,Claw,Wrath
            if (parts.Length > 2 && int.TryParse(parts[2], out int fightLevel))
            {
                var hero = Session.Run!.Player;
                while (hero.Level < fightLevel) hero.LevelUp();
                hero.Hp = hero.MaxHp;
                if (hero.ResourceType != ResourceType.Anger) hero.Mana = hero.MaxMana;
                if (parts.Length > 3)
                    hero.EquippedSpells = parts[3].Split(',')
                        .Select(n => Session.AllSpells.FirstOrDefault(sp => sp.SpellClass == hero.ClassType && sp.SpellName == n.Trim()))
                        .Where(sp => sp != null).Select(sp => sp!).Take(6).ToList();
            }
            var enemy = EnemyGenerator.GenerateEnemy(Math.Max(1, Session.Run!.Player.Level), Session.Run.Player);
            if (parts.Length > 1 && parts[1].Length > 0)
            {
                enemy.Name = enemy.Name.Replace(enemy.Type, parts[1]);
                enemy.Type = parts[1];
            }
            ShowScreen(new CombatScreen(enemy, isElite: false, isBoss: false));
            return true;
        }
        return false;
    }

    private static void FillTestBag(Character p)
    {
        p.Level = Math.Max(p.Level, 6);
        string[] rarities = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
        string[] materials = { "Cloth", "Leather", "Chainmail", "Plate" };
        var gen = new LootGenerator(new Random(5));
        for (int i = 0; i < 24; i++)
        {
            var g = gen.Generate(p);
            g.Rarity = rarities[i % rarities.Length];
            if (!g.IsWeapon && g.Slot != "Ring") g.Material = materials[i % materials.Length];
            InventoryHelper.TryAddItem(p, g);
        }
        foreach (var g in p.Bag.OfType<GearItem>().Where(g => g.CanEquip(p)).GroupBy(g => g.Slot).Select(x => x.First()).Take(4).ToList())
            InventoryHelper.EquipGearItem(p, g);
        foreach (var name in new[] { "Lesser Health Potion", "Lesser Mana Potion", "Health Potion" })
        {
            var potion = ConsumableDefinitions.CreateByName(name)!;
            potion.StackCount = 3;
            InventoryHelper.TryAddConsumable(p, potion);
        }
        CraftingLibrary.AddMaterial(p, CraftingLibrary.Scrap, 12);
        CraftingLibrary.AddMaterial(p, CraftingLibrary.Essence, 3);
    }

    /// <summary>
    /// Data files: next to the game's code (the build copies Core's Data folder there), or straight from
    /// the Core project while working in the editor. Saves and settings: Godot's user folder.
    /// </summary>
    private static void SetUpPaths()
    {
        string? asmDir = Path.GetDirectoryName(typeof(GameData).Assembly.Location);
        string besideCode = string.IsNullOrEmpty(asmDir) ? "" : Path.Combine(asmDir, "Data");
        // An exported game (the .exe): the Data folder sits next to the .exe (the export script copies it there).
        string besideExe = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "Data");
        string inRepo = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "AdventureRogueLike.Core", "Data"));
        GamePaths.DataDir = File.Exists(Path.Combine(besideCode, "spells.json")) ? besideCode
            : File.Exists(Path.Combine(besideExe, "spells.json")) ? besideExe
            : inRepo;
        GamePaths.UserDir = ProjectSettings.GlobalizePath("user://");
    }

    /// <summary>Replaces the current screen.</summary>
    public void ShowScreen(Screen screen)
    {
        _current?.QueueFree();
        _current = screen;
        screen.Game = this;
        screen.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(screen);
        screen.Build();
    }

    /// <summary>A short message box over the current screen.</summary>
    public void Notify(string text, string title = "Adventure Rogue-Like")
    {
        var dlg = new AcceptDialog { Title = title, DialogText = text, Exclusive = true };
        AddChild(dlg);
        dlg.Confirmed += dlg.QueueFree;
        dlg.Canceled += dlg.QueueFree;
        dlg.PopupCentered();
    }

    /// <summary>Asks yes/no; runs <paramref name="onYes"/> only on yes.</summary>
    public void Confirm(string text, Action onYes, string title = "Are you sure?")
    {
        var dlg = new ConfirmationDialog { Title = title, DialogText = text, Exclusive = true, OkButtonText = "Yes", CancelButtonText = "No" };
        AddChild(dlg);
        dlg.Confirmed += () => { onYes(); dlg.QueueFree(); };
        dlg.Canceled += dlg.QueueFree;
        dlg.PopupCentered();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // Dev Mode shortcuts (same keys as the WinForms game). Not during a fight, so a fight can't be skipped by accident.
        if (e is InputEventKey { Pressed: true, Echo: false } dev && Session.DevMode && Session.Run != null
            && _current is not (Screens.CombatScreen or Screens.StartScreen or Screens.SaveSlotsScreen or Screens.ClassSelectScreen))
        {
            Screen? jump = dev.Keycode switch
            {
                Key.F1 => new Screens.HubScreen("Dev: town (F1)."),
                Key.F2 => new Screens.CampScreen(heals: true, backToMap: false),
                Key.F3 => new Screens.SpellBookScreen(() => new Screens.HubScreen()),
                Key.F4 => new Screens.HeroScreen(() => new Screens.HubScreen()),
                Key.F5 => new Screens.HeroScreen(() => new Screens.HubScreen()),
                _ => null,
            };
            if (jump != null) { ShowScreen(jump); GetViewport().SetInputAsHandled(); return; }
        }
        if (e is InputEventKey { Pressed: true, Echo: false } key && key.Keycode == Key.F11)
        {
            var mode = DisplayServer.WindowGetMode();
            DisplayServer.WindowSetMode(mode == DisplayServer.WindowMode.Fullscreen
                ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        }
    }
}

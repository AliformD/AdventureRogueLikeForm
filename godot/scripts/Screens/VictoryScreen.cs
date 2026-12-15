using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Session;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>After a won fight: XP, gold, loot, materials, level-up rows, the combat log. Space continues.</summary>
public partial class VictoryScreen : Screen
{
    private readonly FightReward _reward;
    private readonly string _log;
    private readonly bool _backToMap;
    private RichTextLabel _logBox = null!;

    public VictoryScreen(FightReward reward, string log, bool backToMap)
    {
        _reward = reward;
        _log = log;
        _backToMap = backToMap;
    }

    public override void Build()
    {
        AddBackdrop();
        if (_reward.LevelAfter > _reward.LevelBefore)
            Platform.GameAudio.Instance?.PlayMusic(SoundRole.PlayerLevelUpSong, loop: false);
        else
            Platform.GameAudio.Instance?.StopMusic();
        var p = Session.Run!.Player;
        var loot = _reward.Loot;
        var (panel, box) = Look.Window(16, 36);
        panel.CustomMinimumSize = new Vector2(1300, 0);

        box.AddChild(Title($"{_reward.Enemy.Name} defeated!", 52));

        var chips = Look.Row(24, BoxContainer.AlignmentMode.Center);
        chips.AddChild(Look.Label($"+{loot.XPGained} XP", 30, Look.Rgb(196, 150, 255), title: true));
        chips.AddChild(Look.Label($"+{loot.GoldGained} Gold", 30, Look.WowYellow, title: true));
        foreach (var m in loot.Materials)
            chips.AddChild(Look.Label($"+{m.Value} {m.Key}", 26, Look.Text));
        box.AddChild(chips);

        var xp = new StatBar(Look.Gold.Darkened(0.2f), 26);
        xp.Set(p.XP, p.XPToNextLevel, $"Level {p.Level}  XP");
        box.AddChild(xp);

        var columns = Look.Row(40, BoxContainer.AlignmentMode.Center);
        var lootCol = Look.Column(8);
        lootCol.CustomMinimumSize = new Vector2(560, 0);
        lootCol.AddChild(Look.Label("Loot", 30, Look.GoldLight, title: true));
        if (loot.DroppedItems.Count == 0)
            lootCol.AddChild(Look.Label("No gear this time.", 22, Look.TextDim));
        foreach (var item in loot.DroppedItems)
        {
            var l = Look.Label($"[{item.Rarity}] {item.ItemName}  ·  {item.Slot}, level {item.LevelRequired}", 22, Look.RarityColor(item.Rarity));
            l.TooltipText = string.Join("\n", item.Stats.Where(s => s.Value.HasValue).Select(s => $"+{s.Value} {s.Stat}"))
                + (item.Armor > 0 ? $"\n{item.Armor} Armor" : "");
            l.MouseFilter = MouseFilterEnum.Pass;
            lootCol.AddChild(l);
        }
        columns.AddChild(lootCol);

        int gained = _reward.LevelAfter - _reward.LevelBefore;
        if (gained > 0)
        {
            var lvl = Look.Column(6);
            lvl.CustomMinimumSize = new Vector2(520, 0);
            lvl.AddChild(Look.Label($"Level up! You are level {_reward.LevelAfter}", 30, Look.WowYellow, title: true));
            foreach (var row in LevelUpSummary.Rows(p, gained))
                lvl.AddChild(Look.Label($"{row.Stat}:  {row.Before} → {row.After}  (+{row.Gain})", 22, Look.HpGreen));
            var newSpells = Session.AllSpells
                .Where(s => s.SpellClass == p.ClassType && s.UnlockLevel > _reward.LevelBefore && s.UnlockLevel <= _reward.LevelAfter)
                .Select(s => s.SpellName).ToList();
            if (newSpells.Count > 0)
                lvl.AddChild(Look.Label("New spells: " + string.Join(", ", newSpells), 21, Look.Rgb(196, 150, 255), wrap: true));
            columns.AddChild(lvl);
        }
        box.AddChild(columns);

        _logBox = new RichTextLabel { Text = _log, Visible = false, CustomMinimumSize = new Vector2(0, 300), SelectionEnabled = true };
        box.AddChild(_logBox);

        var buttons = Look.Row(20, BoxContainer.AlignmentMode.Center);
        buttons.AddChild(Look.Button("Show Combat Log", ToggleLog, 320));
        buttons.AddChild(Look.Button("Continue", Continue, 320, 62, 26));
        buttons.AddChild(Look.Label("or press Space", 20, Look.TextDim));
        box.AddChild(buttons);
        AddChild(Look.Centered(panel));
    }

    private void ToggleLog() => _logBox.Visible = !_logBox.Visible;

    private void Continue()
    {
        if (_backToMap) Game.ShowScreen(new MapScreen());
        else Game.ShowScreen(new HubScreen(_reward.IsBoss ? $"The boss is down! On to {Session.Run!.CurrentBiome.Name}." : null));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space })
        {
            GetViewport().SetInputAsHandled();
            Continue();
        }
    }
}

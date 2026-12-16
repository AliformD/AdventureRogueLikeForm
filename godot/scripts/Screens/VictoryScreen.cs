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
        // A fixed-size window: the rewards and the combat log take turns in the same box, so the
        // Continue button is always in the same place and can never be pushed off the screen.
        var (panel, box) = Look.Window(14, 30);
        panel.CustomMinimumSize = new Vector2(1440, 0);

        box.AddChild(Title($"{_reward.Enemy.Name} defeated!", 46));

        var chips = Look.Row(28, BoxContainer.AlignmentMode.Center);
        chips.AddChild(Look.Label($"+{loot.XPGained} XP", 28, Look.Rgb(196, 150, 255), title: true));
        chips.AddChild(Look.Label($"+{loot.GoldGained} Gold", 28, Look.WowYellow, title: true));
        foreach (var m in loot.Materials)
            chips.AddChild(Look.Label($"+{m.Value} {m.Key}", 24, Look.Text));
        box.AddChild(chips);

        var xp = new StatBar(Look.Gold.Darkened(0.2f), 24);
        xp.Set(p.XP, p.XPToNextLevel, $"Level {p.Level}  XP");
        box.AddChild(xp);

        var tabs = Look.Row(8);
        _rewardsTab = Look.Button("Rewards", () => ShowLog(false), 200, 44, 18);
        _logTab = Look.Button("Combat Log (L)", () => ShowLog(true), 240, 44, 18);
        foreach (var t in new[] { _rewardsTab, _logTab }) { t.FocusMode = FocusModeEnum.None; t.ToggleMode = true; tabs.AddChild(t); }
        box.AddChild(tabs);

        var body = new Control { CustomMinimumSize = new Vector2(0, BodyHeight) };
        box.AddChild(body);

        _rewards = Look.Row(24);
        _rewards.SetAnchorsPreset(LayoutPreset.FullRect);
        body.AddChild(_rewards);
        _rewards.AddChild(LootCard(loot));
        int gained = _reward.LevelAfter - _reward.LevelBefore;
        if (gained > 0) _rewards.AddChild(LevelCard(p, gained));

        _logBox = new RichTextLabel { Text = _log, Visible = false, SelectionEnabled = true, ScrollFollowing = true, FocusMode = FocusModeEnum.None };
        _logBox.AddThemeFontSizeOverride("normal_font_size", 20);
        _logBox.SetAnchorsPreset(LayoutPreset.FullRect);
        body.AddChild(_logBox);

        var buttons = Look.Row(20, BoxContainer.AlignmentMode.Center);
        var cont = Look.Button("Continue", Continue, 320, 62, 26);
        cont.FocusMode = FocusModeEnum.None;
        // The big red button of the Art/UI spec.
        var red = Look.Rgb(150, 30, 24);
        foreach (var (state, c) in new[] { ("normal", red), ("hover", red.Lightened(0.15f)), ("pressed", red.Darkened(0.25f)) })
        {
            var st = Look.Box(c, state == "hover" ? Look.GoldLight : Look.Gold, 2, 6, 10);
            st.BorderWidthBottom = state == "pressed" ? 2 : 5;
            cont.AddThemeStyleboxOverride(state, st);
        }
        buttons.AddChild(cont);
        buttons.AddChild(Look.Label("or press Space", 20, Look.TextDim));
        box.AddChild(buttons);
        AddChild(Look.Centered(panel));
        ShowLog(false);
    }

    private const int BodyHeight = 600;
    private HBoxContainer _rewards = null!;
    private Button _rewardsTab = null!, _logTab = null!;

    /// <summary>A dark card with a heading, filling its share of the row.</summary>
    private static (PanelContainer card, VBoxContainer box) Card(string heading, Color color)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", Look.Box(Look.Bg.Lerp(Look.Panel, 0.4f), Look.Border.Darkened(0.3f), 2, 6, 20));
        var box = Look.Column(10);
        card.AddChild(box);
        box.AddChild(Look.Label(heading, 28, color, title: true));
        return (card, box);
    }

    private static Control LootCard(LootResult loot)
    {
        var (card, box) = Card("Loot", Look.GoldLight);
        if (loot.DroppedItems.Count == 0)
        {
            box.AddChild(Look.Label("No gear this time.", 22, Look.TextDim));
            return card;
        }
        var (scroll, list) = ListRows.Scroll();
        box.AddChild(scroll);
        foreach (var item in loot.DroppedItems)
        {
            string tip = string.Join("\n", item.Stats.Where(s => s.Value.HasValue).Select(s => $"+{s.Value} {s.Stat}"))
                + (item.Armor > 0 ? $"\n{item.Armor} Armor" : "");
            var row = ListRows.Row(list, tip);
            var col = Look.Column(2);
            col.MouseFilter = MouseFilterEnum.Pass;
            col.AddChild(Look.Label(item.ItemName, 22, Look.RarityColor(item.Rarity), title: true));
            col.AddChild(Look.Label($"{item.Rarity}  ·  {item.Slot}  ·  level {item.LevelRequired}", 18, Look.TextDim));
            var stats = item.Stats.Where(s => s.Value.HasValue).Select(s => $"+{s.Value} {s.Stat}").ToList();
            if (item.Armor > 0) stats.Add($"{item.Armor} Armor");
            if (stats.Count > 0) col.AddChild(Look.Label(string.Join("  ·  ", stats), 18, Look.Text, wrap: true));
            row.AddChild(col);
        }
        return card;
    }

    private Control LevelCard(Character p, int gained)
    {
        var (card, box) = Card($"Level up!  You are level {_reward.LevelAfter}", Look.WowYellow);
        var all = LevelUpSummary.Rows(p, gained);
        var main = LevelUpSummary.MainRows(all, p.ClassType);
        box.AddChild(StatGrid(main, 22));

        var rest = all.Where(r => !main.Contains(r)).ToList();
        if (rest.Count > 0)
        {
            var scroll = new ScrollContainer { Visible = false, SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            scroll.AddChild(StatGrid(rest, 18));
            var toggle = Look.Button($"Show all {all.Count} stats  ▾", () => { }, 300, 40, 16);
            toggle.FocusMode = FocusModeEnum.None;
            toggle.Pressed += () =>
            {
                scroll.Visible = !scroll.Visible;
                toggle.Text = scroll.Visible ? "Hide  ▴" : $"Show all {all.Count} stats  ▾";
            };
            box.AddChild(toggle);
            box.AddChild(scroll);
        }
        var newSpells = Session.AllSpells
            .Where(s => s.SpellClass == p.ClassType && s.UnlockLevel > _reward.LevelBefore && s.UnlockLevel <= _reward.LevelAfter)
            .Select(s => s.SpellName).ToList();
        if (newSpells.Count > 0)
        {
            box.AddChild(Look.Spacer(0, expand: true));
            foreach (var name in newSpells)
            {
                var spellBox = new PanelContainer();
                spellBox.AddThemeStyleboxOverride("panel", Look.Box(Look.Rgb(28, 20, 38), Look.Rgb(150, 110, 210), 1, 4, 12));
                var col = Look.Column(0);
                col.AddChild(Look.Label("New spell", 16, Look.Rgb(196, 160, 240)));
                col.AddChild(Look.Label(name, 24, Look.Rgb(227, 200, 255), title: true));
                spellBox.AddChild(col);
                box.AddChild(spellBox);
            }
        }
        return card;
    }

    /// <summary>A tidy table: stat name, "old → new" (old grey, new white), a green +N tag, thin lines between rows.</summary>
    private static VBoxContainer StatGrid(System.Collections.Generic.List<LevelUpSummary.Row> rows, int size)
    {
        var table = Look.Column(0);
        table.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (i > 0) table.AddChild(new ColorRect { Color = new Color(Look.Border, 0.25f), CustomMinimumSize = new Vector2(0, 1) });
            var line = Look.Row(12);
            line.CustomMinimumSize = new Vector2(0, size + 16);
            var name = Look.Label(r.Stat, size, Look.Text);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(name);
            var change = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.Off,
                CustomMinimumSize = new Vector2(150, 0), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            change.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            change.AddThemeFontSizeOverride("normal_font_size", size);
            change.AddThemeFontSizeOverride("bold_font_size", size);
            change.AddThemeFontOverride("bold_font", Look.TitleFont);
            change.Text = $"[right][color=#{Look.TextDim.ToHtml(false)}]{r.Before}  →[/color]  [b]{r.After}[/b][/right]";
            line.AddChild(change);
            var tag = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(56, 0) };
            tag.AddThemeStyleboxOverride("panel", Look.Box(Look.Rgb(18, 58, 24), Look.Rgb(18, 58, 24), 0, 3, 4));
            tag.AddChild(Look.Label($"+{r.Gain}", size - 4, Look.Rgb(111, 224, 122), title: true, align: HorizontalAlignment.Center));
            line.AddChild(tag);
            table.AddChild(line);
        }
        return table;
    }

    /// <summary>Rewards and the combat log are two tabs of the same box (L switches), so nothing ever moves the footer.</summary>
    private void ShowLog(bool log)
    {
        _logBox.Visible = log;
        _rewards.Visible = !log;
        _rewardsTab.SetPressedNoSignal(!log);
        _logTab.SetPressedNoSignal(log);
        if (log) _logBox.ScrollToLine(System.Math.Max(0, _logBox.GetLineCount() - 1));   // start at the last round
    }

    private void Continue()
    {
        if (_backToMap) Game.ShowScreen(new MapScreen());
        else Game.ShowScreen(new HubScreen(_reward.IsBoss ? $"The boss is down! On to {Session.Run!.CurrentBiome.Name}." : null));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.L })
        {
            GetViewport().SetInputAsHandled();
            ShowLog(!_logBox.Visible);
            return;
        }
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space })
        {
            GetViewport().SetInputAsHandled();
            Continue();
        }
    }
}

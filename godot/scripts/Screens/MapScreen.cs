using System.Collections.Generic;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Session;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// The branching adventure map: 7 lanes, stops you walk forward through, the boss at the end.
/// Hover a stop for what's there (fights show the enemy and how dangerous it is).
/// </summary>
public partial class MapScreen : Screen
{
    private readonly string? _message;
    public MapScreen(string? message = null) => _message = message;

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run;
        if (run == null) { Game.ShowScreen(new StartScreen()); return; }
        var map = run.EnsureMap();

        var col = Look.Column(12);
        col.SetAnchorsPreset(LayoutPreset.FullRect);
        col.OffsetLeft = 40; col.OffsetRight = -40; col.OffsetTop = 24; col.OffsetBottom = -24;
        AddChild(col);

        col.AddChild(Look.Label($"{run.CurrentBiome.Name}  ·  Map {map.Number}", 44, Look.GoldLight, title: true, align: HorizontalAlignment.Center));

        var view = new MapView(Session, OnNode, () => Game.ShowScreen(new BossIntroScreen(fromMap: true))) { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddChild(view);

        bool gate = map.AtBossGate;
        string where = map.Current == null ? "Pick a starting point on the left."
            : gate ? "You reached the end of the path. Fight the boss, or start a new map to farm more."
            : "Pick your next stop. You can only go forward.";
        var bar = Look.Row(16);
        bar.AddChild(Look.Button("Town", () => Game.ShowScreen(new HubScreen()), 220));
        var info = Look.Label($"Stop {map.Visited.Count} of {map.Steps}  ·  HP {run.Player.Hp} / {run.Player.MaxHp}  ·  Gold {run.Player.GoldCoins}\n{(string.IsNullOrEmpty(_message) ? where : _message)}",
            21, Look.Text, wrap: true);
        info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bar.AddChild(info);
        if (gate)
        {
            bar.AddChild(Look.Button("New Map", NewMap, 240));
            var boss = Look.Button("Fight Boss", () => Game.ShowScreen(new BossIntroScreen(fromMap: true)), 260);
            boss.AddThemeColorOverride("font_color", Look.RedLight);
            bar.AddChild(boss);
        }
        col.AddChild(bar);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Session.DevMode && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F8 })
        {
            Session.DevWalkToBoss();
            Game.ShowScreen(new MapScreen("Dev: walked to the boss."));
        }
    }

    private void NewMap()
    {
        if (Session.LoopBackToNewMap())
            Game.ShowScreen(new CampScreen(heals: true, backToMap: true));
    }

    private void OnNode(MapNode node)
    {
        var step = Session.PlayMapNode(node);
        switch (step.Kind)
        {
            case MapStepKind.Fight:
                Game.ShowScreen(new CombatScreen(step.Enemy!, step.IsElite, isBoss: false));
                break;
            case MapStepKind.Camp:
                Game.ShowScreen(new CampScreen(heals: true, backToMap: true));
                break;
            case MapStepKind.Message:
                Game.ShowScreen(new MapScreen(step.Message));
                break;
        }
    }

    public static Color ThreatColor(Threat t) => t switch
    {
        Threat.Trivial => Look.Rgb(157, 157, 157),
        Threat.Easy => Look.Rgb(64, 191, 64),
        Threat.Even => Look.Rgb(255, 209, 0),
        Threat.Hard => Look.Rgb(255, 128, 0),
        _ => Look.Rgb(255, 40, 32),
    };

    public static string ThreatText(Threat t) => t switch
    {
        Threat.Trivial => "Trivial: far below you",
        Threat.Easy => "Easy: a little below you",
        Threat.Even => "Even fight",
        Threat.Hard => "Hard: stronger than you",
        _ => "Deadly: much stronger than you",
    };
}

/// <summary>Draws the paths and places one round button per stop.</summary>
public partial class MapView : Control
{
    private const float PadX = 70, PadTop = 50, PadBottom = 70, NodeR = 34, BossR = 56;
    private static readonly Color Cream = Look.Rgb(232, 220, 192);

    private readonly GameSession _session;
    private readonly System.Action<MapNode> _onNode;
    private readonly System.Action _onBoss;
    private readonly Dictionary<int, Enemy> _enemies = new();
    private readonly Dictionary<int, Button> _buttons = new();

    public MapView(GameSession session, System.Action<MapNode> onNode, System.Action onBoss)
    {
        _session = session;
        _onNode = onNode;
        _onBoss = onBoss;
        var run = session.Run!;
        foreach (var n in run.EnsureMap().Nodes.Where(n => n.Type is MapNodeType.Fight or MapNodeType.Elite))
            _enemies[n.Id] = AdventureMap.EnemyAt(n, run.Player, run.CurrentBiome);
        Resized += PlaceButtons;
    }

    public override void _Ready()
    {
        var map = _session.Map;
        var reachable = map.Reachable().Select(n => n.Id).ToHashSet();
        foreach (var n in map.Nodes)
        {
            bool canGo = n.Type == MapNodeType.Boss ? map.AtBossGate : reachable.Contains(n.Id);
            float r = n.Type == MapNodeType.Boss ? BossR : NodeR;
            var color = ColorFor(n);
            var b = new Button
            {
                CustomMinimumSize = new Vector2(2 * r, 2 * r),
                Size = new Vector2(2 * r, 2 * r),
                Icon = GD.Load<Texture2D>($"res://assets/Icons/{IconFor(n)}.png"),
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center,
                TooltipText = Look.WrapTip(TipFor(n, canGo)),
                MouseDefaultCursorShape = canGo ? CursorShape.PointingHand : CursorShape.Arrow,
            };
            var bg = n.Cleared ? Look.Panel : canGo ? Look.Panel2.Lightened(0.1f) : Look.Bg;
            var style = Look.Box(bg, canGo ? Look.GoldLight : color.Darkened(n.Cleared ? 0.6f : 0.3f), canGo ? 4 : 3, (int)r, 10);
            foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
                b.AddThemeStyleboxOverride(state, state == "hover" && canGo ? Look.Box(bg.Lightened(0.15f), Look.GoldLight, 5, (int)r, 10) : style);
            b.AddThemeColorOverride("icon_normal_color", n.Cleared ? color.Darkened(0.5f) : color);
            b.AddThemeColorOverride("icon_hover_color", Look.GoldLight);
            b.AddThemeColorOverride("icon_disabled_color", color.Darkened(0.55f));
            b.Disabled = !canGo;
            var node = n;
            b.Pressed += () => { if (node.Type == MapNodeType.Boss) _onBoss(); else _onNode(node); };
            AddChild(b);
            _buttons[n.Id] = b;

            if (n.Type is MapNodeType.Fight or MapNodeType.Elite && _enemies.TryGetValue(n.Id, out var e) && !n.Cleared)
            {
                var lvl = Look.Label($"Lv {e.Level}", 15, color, align: HorizontalAlignment.Center);
                lvl.AddThemeColorOverride("font_outline_color", Colors.Black);
                lvl.AddThemeConstantOverride("outline_size", 4);
                lvl.MouseFilter = MouseFilterEnum.Ignore;
                lvl.Name = $"lvl{n.Id}";
                AddChild(lvl);
            }
        }
        PlaceButtons();
    }

    private Vector2 Center(MapNode n)
    {
        var map = _session.Map;
        float steps = System.Math.Max(1, map.Steps);
        float x = PadX + n.Column * (Size.X - 2 * PadX) / steps;
        int lane = n.Type == MapNodeType.Boss ? (AdventureMap.LaneCount - 1) / 2 : n.Lane;
        float y = PadTop + lane * (Size.Y - PadTop - PadBottom) / (AdventureMap.LaneCount - 1);
        return new Vector2(x, y);
    }

    private void PlaceButtons()
    {
        foreach (var n in _session.Map.Nodes)
        {
            if (!_buttons.TryGetValue(n.Id, out var b)) continue;
            b.Position = Center(n) - b.Size / 2;
            if (GetNodeOrNull<Label>($"lvl{n.Id}") is { } lvl)
            {
                lvl.Size = new Vector2(80, 20);
                lvl.Position = Center(n) + new Vector2(-40, NodeR + 2);
            }
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.03f, 0.025f, 0.02f, 0.55f));
        DrawRect(new Rect2(Vector2.Zero, Size), Look.Rgb(120, 100, 70), filled: false, width: 2);
        var map = _session.Map;
        var walked = new HashSet<(int, int)>();
        for (int i = 1; i < map.Visited.Count; i++) walked.Add((map.Visited[i - 1], map.Visited[i]));
        int? here = map.CurrentNodeId;
        foreach (var n in map.Nodes)
            foreach (var nextId in n.Next)
            {
                var next = map.Find(nextId);
                if (next == null) continue;
                bool onWay = walked.Contains((n.Id, next.Id));
                bool open = here == n.Id;
                var color = onWay ? Look.Gold : open ? Cream : Look.Rgb(90, 78, 58);
                DrawLine(Center(n), Center(next), color, onWay || open ? 5 : 3, antialiased: true);
            }
    }

    private Color ColorFor(MapNode n) => n.Type switch
    {
        MapNodeType.Fight or MapNodeType.Elite when _enemies.TryGetValue(n.Id, out var e)
            => MapScreen.ThreatColor(ThreatRating.Of(e, _session.Run!.Player.Level)),
        MapNodeType.Mystery => Look.Rgb(176, 130, 255),
        MapNodeType.Treasure => Look.Gold,
        MapNodeType.Campfire => Look.Rgb(122, 230, 138),
        MapNodeType.Boss => Look.Rgb(255, 70, 70),
        _ => Cream,
    };

    private static string IconFor(MapNode n) => n.Type switch
    {
        MapNodeType.Fight => "swords",
        MapNodeType.Elite => "dragon",
        MapNodeType.Mystery => "dice",
        MapNodeType.Treasure => "bag",
        MapNodeType.Campfire => "fire",
        _ => "skull",
    };

    private string TipFor(MapNode n, bool canGo)
    {
        var run = _session.Run!;
        string footer = n.Cleared ? "You have been here."
            : n.Type == MapNodeType.Boss ? (run.EnsureMap().AtBossGate ? "Click to face the boss." : "Walk a whole path to reach the boss.")
            : canGo ? "Click to go here." : "You can't reach this yet.";
        switch (n.Type)
        {
            case MapNodeType.Fight:
            case MapNodeType.Elite:
            {
                var e = _enemies[n.Id];
                var threat = ThreatRating.Of(e, run.Player.Level);
                string spells = string.Join(", ", e.Spells.Select(s => s.SpellName));
                return $"{(n.Type == MapNodeType.Elite ? "Elite: " : "")}{e.Name}\n"
                     + $"Level {e.Level} {e.Class}  ·  {e.HP} HP\n{MapScreen.ThreatText(threat)}\n"
                     + $"Uses {e.ResourceName}." + (spells.Length > 0 ? $" Spells: {spells}." : "") + "\n"
                     + (n.Type == MapNodeType.Elite ? "Elites are tougher and drop better loot.\n" : "")
                     + footer;
            }
            case MapNodeType.Mystery:
                return "Mystery\nSomething waits here: a fight, loot, gold or a stranger.\n" + footer;
            case MapNodeType.Treasure:
                return "Treasure Chest\nA piece of gear and some gold. No fight.\n" + footer;
            case MapNodeType.Campfire:
                return "Campfire\nRest to heal 40% of your health and resource.\n" + footer;
            default:
            {
                bool final = run.WorldBossesDefeated >= 3;
                int req = final ? BossRegistry.GetLevelRequirement(BiomeType.Forest, 0)
                                : BossRegistry.GetLevelRequirement(run.CurrentBiome.Type, run.WorldBossesDefeated + 1);
                string who = final ? "The Void Sovereign" : string.Join(" / ", run.CurrentBiome.BossPool);
                return $"{(final ? "Final Boss" : "World Boss")}\n{who}\nNeeds level {req} (you are {run.Player.Level})\n{footer}";
            }
        }
    }
}

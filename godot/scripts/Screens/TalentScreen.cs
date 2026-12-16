using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeGodot.Ui;
using Godot;

namespace AdventureRogueLikeGodot.Screens;

/// <summary>
/// The talent screen: the class's three trees side by side, like Classic WoW.
/// Each tree has 7 rows; a row opens once enough points are spent in that tree.
/// Left click buys a rank. Right click takes back a rank bought since the screen opened.
/// Hovering a talent shows its details in the box at the bottom.
/// </summary>
public partial class TalentScreen : Screen
{
    private readonly Func<Screen> _back;
    /// <summary>Ranks bought since the screen opened (these can be taken back with a right click for free).</summary>
    private readonly List<string> _boughtThisVisit;
    private bool _confirmReset;

    private const int Cell = 112;      // width of one talent box
    private const int CellH = 76;      // height of one talent box
    private const int GapX = 16;
    private const int GapY = 8;

    private VBoxContainer _info = null!;

    public TalentScreen(Func<Screen> back) : this(back, new List<string>()) { }
    private TalentScreen(Func<Screen> back, List<string> bought) { _back = back; _boughtThisVisit = bought; }

    private bool RelicsUnlocked => (Session.Run?.WorldBossesDefeated ?? 0) > 0;

    public override void Build()
    {
        AddBackdrop();
        var run = Session.Run;
        if (run == null) { Game.ShowScreen(new StartScreen()); return; }
        var p = run.Player;

        var (panel, box) = Look.Window(8, 16);
        panel.CustomMinimumSize = new Vector2(1880, 0);

        // ── Header: title and points ──
        var head = Look.Row(24, BoxContainer.AlignmentMode.Center);
        head.AddChild(Look.Icon(Look.ClassIcon(p.ClassType), 44, Look.ClassColor(p.ClassType)));
        head.AddChild(Title($"{p.ClassType} Talents", 40));
        head.AddChild(Look.Label($"Talent Points: {p.TalentPoints}", 26, p.TalentPoints > 0 ? Look.WowYellow : Look.TextDim));
        head.AddChild(Look.Label($"Spent: {TalentLibrary.PointsSpent(p)}", 20, Look.TextDim));
        box.AddChild(head);

        // ── The three trees ──
        var treesRow = Look.Row(18, BoxContainer.AlignmentMode.Center);
        var trees = TalentLibrary.GetTrees(p.ClassType);
        if (trees.Count == 0) treesRow.AddChild(Look.Label("This class has no talents yet.", 22, Look.TextDim));
        foreach (var tree in trees) treesRow.AddChild(BuildTree(p, tree));
        box.AddChild(treesRow);

        // ── Hover details ──
        var infoPanel = new PanelContainer();
        infoPanel.AddThemeStyleboxOverride("panel", Look.Box(Look.Panel2, Look.Border, 2, 6, 10));
        // Fixed height (scrolls if a talent has a lot to say), so the screen never grows past the window.
        var infoScroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 166), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _info = Look.Column(1);
        _info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        infoScroll.AddChild(_info);
        infoPanel.AddChild(infoScroll);
        box.AddChild(infoPanel);
        ShowHelp(p);

        // ── Bottom buttons ──
        var bottom = Look.Row(24, BoxContainer.AlignmentMode.Center);
        int cost = TalentLibrary.RespecCost(p);
        string? whyNoReset = TalentLibrary.WhyCannotRespec(p);
        string resetText = _confirmReset ? $"Click again to reset ({(cost == 0 ? "free" : cost + " gold")})"
                                         : $"Reset Talents ({(cost == 0 ? "free" : cost + " gold")})";
        var reset = Look.Button(resetText, () =>
        {
            if (!_confirmReset) { _confirmReset = true; Refresh(); return; }
            if (TalentLibrary.TryRespec(p))
            {
                _boughtThisVisit.Clear();
                Platform.GameAudio.Instance?.Play(SoundRole.EquipGear);
            }
            _confirmReset = false;
            Refresh();
        }, 440, 52, 20);
        reset.Disabled = whyNoReset != null;
        reset.TooltipText = Look.WrapTip(whyNoReset ?? "Gives back every talent point. The first reset each run is free, then it costs 10 gold x your level, doubling each time.");
        bottom.AddChild(reset);
        bottom.AddChild(Look.Button("Done", () => Game.ShowScreen(_back()), 300, 52));
        box.AddChild(bottom);

        AddChild(Look.Centered(panel));
    }

    private void Refresh()
    {
        var next = new TalentScreen(_back, _boughtThisVisit) { _confirmReset = _confirmReset };
        Game.ShowScreen(next);
    }

    /// <summary>One tree: its name and points, then a 7 x 4 grid of talents with lines for "needs".</summary>
    private Control BuildTree(Character p, TalentTree tree)
    {
        int points = TalentLibrary.PointsInTree(p, tree);
        var (panel, box) = Look.Window(6, 12);
        box.AddChild(Look.Label($"{tree.Name}   ({points})", 28, points > 0 ? Look.GoldLight : Look.Gold, title: true, align: HorizontalAlignment.Center));
        var desc = Look.Label(tree.Description, 16, Look.TextDim, align: HorizontalAlignment.Center, wrap: true);
        desc.CustomMinimumSize = new Vector2(4 * Cell + 3 * GapX + 40, 0);
        box.AddChild(desc);

        var grid = new TreeGrid { CustomMinimumSize = new Vector2(4 * Cell + 3 * GapX + 40, 7 * CellH + 6 * GapY) };
        foreach (var t in tree.Talents)
        {
            var cellPos = CellPos(t);
            var node = BuildTalent(p, t, points);
            node.Position = cellPos;
            grid.AddChild(node);
            if (t.Requires != null && TalentLibrary.Find(t.Requires) is Talent req)
            {
                bool met = TalentLibrary.GetRank(p, req.Id) >= req.MaxRank;
                grid.Links.Add((CellPos(req) + new Vector2(Cell / 2f, CellH), cellPos + new Vector2(Cell / 2f, 0), met));
            }
        }
        // Row gates: a small number at the left of each locked row ("10" = needs 10 points in this tree).
        for (int row = 2; row <= 7; row++)
        {
            int need = TalentLibrary.PointsNeededForRow(row);
            if (points >= need) continue;
            var gate = Look.Label(need.ToString(), 15, Look.TextDim);
            gate.Position = new Vector2(0, (row - 1) * (CellH + GapY) + CellH / 2f - 10);
            gate.TooltipText = $"Row {row} opens at {need} points in {tree.Name}.";
            gate.MouseFilter = MouseFilterEnum.Pass;
            grid.AddChild(gate);
        }
        box.AddChild(grid);
        return panel;
    }

    private static Vector2 CellPos(Talent t) => new(34 + t.Column * (Cell + GapX), (t.Row - 1) * (CellH + GapY));

    /// <summary>A talent box: kind icon, name, and a rank badge. Colours show its state.</summary>
    private Control BuildTalent(Character p, Talent t, int pointsInTree)
    {
        int rank = TalentLibrary.GetRank(p, t.Id);
        string? why = TalentLibrary.WhyCannotSpend(p, t, RelicsUnlocked);
        bool rowOpen = pointsInTree >= TalentLibrary.PointsNeededForRow(t.Row)
                       && (!t.Relic || RelicsUnlocked);
        bool maxed = rank >= t.MaxRank;
        bool canBuy = why == null;
        bool working = TalentEffects.IsWorking(t);
        bool partly = TalentEffects.IsPartlyWorking(t);

        Color border = maxed ? Look.WowYellow : rank > 0 ? Look.HpGreen : canBuy ? Look.Gold : Look.Rgb(70, 62, 52);
        Color bg = rowOpen ? Look.Panel2 : Look.Rgb(22, 19, 16);
        Color text = rowOpen ? (rank > 0 ? Look.GoldLight : Look.Text) : Look.TextDim;

        var box = new PanelContainer { Size = new Vector2(Cell, CellH), CustomMinimumSize = new Vector2(Cell, CellH), MouseFilter = MouseFilterEnum.Stop };
        box.AddThemeStyleboxOverride("panel", Look.Box(bg, border, rank > 0 || canBuy ? 3 : 2, 6, 4));
        var col = Look.Column(0, BoxContainer.AlignmentMode.Center);
        col.MouseFilter = MouseFilterEnum.Ignore;
        var iconRow = Look.Row(4, BoxContainer.AlignmentMode.Center);
        iconRow.MouseFilter = MouseFilterEnum.Ignore;
        var icon = Look.Icon(rowOpen ? KindIcon(t) : "lock", 26, rowOpen ? KindColor(t) : Look.TextDim);
        icon.MouseFilter = MouseFilterEnum.Ignore;
        iconRow.AddChild(icon);
        var rankLabel = Look.Label($"{rank}/{t.MaxRank}", 16, maxed ? Look.WowYellow : rank > 0 ? Look.HpGreen : Look.TextDim);
        rankLabel.MouseFilter = MouseFilterEnum.Ignore;
        iconRow.AddChild(rankLabel);
        col.AddChild(iconRow);
        var name = Look.Label(t.Name, 13, text, align: HorizontalAlignment.Center, wrap: true);
        name.CustomMinimumSize = new Vector2(Cell - 10, 0);
        name.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(name);
        if (!working)
        {
            var soon = Look.Label(partly ? "partly in game" : "not in game yet", 10, Look.TextDim, align: HorizontalAlignment.Center);
            soon.MouseFilter = MouseFilterEnum.Ignore;
            col.AddChild(soon);
        }
        box.AddChild(col);

        box.MouseEntered += () => ShowTalent(p, t);
        box.MouseExited += () => ShowHelp(p);
        box.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { Pressed: true } mb) return;
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (TalentLibrary.TrySpend(p, t.Id, RelicsUnlocked))
                {
                    _boughtThisVisit.Add(t.Id);
                    Platform.GameAudio.Instance?.Play(SoundRole.EquipGear);
                    _confirmReset = false;
                    Refresh();
                }
            }
            else if (mb.ButtonIndex == MouseButton.Right && _boughtThisVisit.Contains(t.Id))
            {
                if (TalentLibrary.TryRemoveRank(p, t.Id))
                {
                    _boughtThisVisit.Remove(t.Id);
                    _confirmReset = false;
                    Refresh();
                }
            }
        };
        return box;
    }

    private static string KindIcon(Talent t) => t.Tag switch
    {
        "Stat" => "chart",
        "Mod" => "gear",
        "Spell" => "bolt",
        "Proc" => "dice",
        "Rule" => "check",
        "QTE" => "hand",
        _ => "swords",
    };

    private static Color KindColor(Talent t) => t.Tag switch
    {
        "Stat" => Look.Text,
        "Mod" => Look.ManaBlue,
        "Spell" => Look.WowYellow,
        "Proc" => Look.HpOrange,
        "Rule" => Look.HpGreen,
        "QTE" => Look.RedLight,
        _ => Look.Text,
    };

    private void ShowTalent(Character p, Talent t)
    {
        ClearInfo();
        var lines = TalentText.Describe(p, t, RelicsUnlocked);
        if (_boughtThisVisit.Contains(t.Id)) lines.Add("Right click: take back a rank you bought just now.");
        for (int i = 0; i < lines.Count; i++)
        {
            Color c = i == 0 ? Look.GoldLight : i == 1 ? Look.TextDim : lines[i].StartsWith("Not in the game") || lines[i].StartsWith("Partly") ? Look.HpOrange
                    : lines[i].StartsWith("Needs") || lines[i].StartsWith("Relic") || lines[i].StartsWith("No Talent") ? Look.RedLight
                    : lines[i].StartsWith("Now") || lines[i].StartsWith("Next") ? Look.HpGreen : Look.Text;
            _info.AddChild(Look.Label(lines[i], i == 0 ? 22 : 17, c, title: i == 0, wrap: true));
        }
    }

    private void ShowHelp(Character p)
    {
        ClearInfo();
        _info.AddChild(Look.Label("Hover a talent to see what it does.", 20, Look.GoldLight));
        _info.AddChild(Look.Label("Each tree has 7 rows. A row opens when you have 5 points per row above it in that tree (the bottom talent needs 30). " +
                                  "Left click buys a rank, right click takes back a rank you just bought. You get 1 point per level.", 17, Look.Text, wrap: true));
        _info.AddChild(Look.Label("Icons: chart = stat bonus, gear = spell upgrade, bolt = new spell, dice = chance effect, check = rule change, hand = quick-time talent.", 16, Look.TextDim, wrap: true));
    }

    private void ClearInfo()
    {
        foreach (var child in _info.GetChildren()) child.QueueFree();
    }

    /// <summary>The grid area of a tree. Draws the "needs" lines under the talent boxes.</summary>
    private partial class TreeGrid : Control
    {
        public readonly List<(Vector2 From, Vector2 To, bool Met)> Links = new();

        public override void _Draw()
        {
            foreach (var (from, to, met) in Links)
            {
                var c = met ? Look.WowYellow : Look.Rgb(110, 95, 70);
                DrawLine(from, to, c, 4);
                // Arrow head pointing at the talent that needs it.
                DrawLine(to, to + new Vector2(-8, -10), c, 4);
                DrawLine(to, to + new Vector2(8, -10), c, 4);
            }
        }
    }
}

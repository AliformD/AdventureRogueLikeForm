using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// The adventure map: the zone's branching paths from the starting points on the left to the
    /// world boss on the right. Hover a stop to see what is there (fights show the enemy, its level
    /// and HP, coloured by how dangerous it is). Click a stop you can reach to go there.
    /// Back to Town returns to the hub; the map stays as it is. At the end of a path you can fight
    /// the boss, or loop back to a fresh map to farm more.
    /// </summary>
    internal class MapScreen
    {
        /// <summary>Back to the hub.</summary>
        public event Action? OnBack;
        /// <summary>The player clicked a stop they can reach (not the boss).</summary>
        public event Action<MapNode>? OnNode;
        /// <summary>The player wants to face the boss.</summary>
        public event Action? OnBoss;
        /// <summary>The player wants a fresh map instead of the boss.</summary>
        public event Action? OnLoopBack;

        private MapView _view = null!;
        private Label _lblInfo = null!;
        private MmoButton _btnBoss = null!, _btnLoop = null!;
        private GameRun? _run;

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();

            var win = new MmoWindow("Adventure Map") { Location = new Point(40, 30), Size = new Size(1840, 1020) };
            pnl.Controls.Add(win);

            _view = new MapView { Location = new Point(24, win.ContentTop), Size = new Size(MapView.DesignW, MapView.DesignH) };
            _view.NodeClicked += n =>
            {
                if (n.Type == MapNodeType.Boss) OnBoss?.Invoke();
                else OnNode?.Invoke(n);
            };
            win.Controls.Add(_view);

            int barY = _view.Bottom + 20;
            var btnBack = Button("Back to Town", "home", MmoButtonStyle.Slate, 24, barY);
            btnBack.Click += (s, e) => OnBack?.Invoke();
            win.Controls.Add(btnBack);

            _btnLoop = Button("New Map", "back", MmoButtonStyle.Slate, 1816 - 2 * 260 - 20, barY);
            _btnLoop.Click += (s, e) => OnLoopBack?.Invoke();
            win.Controls.Add(_btnLoop);

            _btnBoss = Button("Fight Boss", "skull", MmoButtonStyle.Red, 1816 - 260, barY);
            _btnBoss.Click += (s, e) => OnBoss?.Invoke();
            win.Controls.Add(_btnBoss);

            _lblInfo = UITheme.MakeLabel("", 24 + 260 + 30, barY - 6, 1816 - 2 * 260 - 20 - 30 - (24 + 260 + 30), 76,
                new Font("Segoe UI", 13f), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            win.Controls.Add(_lblInfo);

            return pnl;
        }

        private static MmoButton Button(string text, string icon, MmoButtonStyle style, int x, int y) => new()
        {
            Text = text,
            IconName = icon,
            Style = style,
            Font = UiFonts.Ui(17f),
            Location = new Point(x, y),
            Size = new Size(260, 64),
        };

        /// <summary>Show the run's map. <paramref name="message"/> is what just happened (loot found, ...), if anything.</summary>
        public void Show(GameRun run, string? message = null)
        {
            DebugLogger.Log();
            _run = run;
            var map = run.EnsureMap();
            _view.SetRun(run);

            bool gate = map.AtBossGate;
            _btnBoss.Visible = gate;
            _btnLoop.Visible = gate;

            string where = map.Current == null
                ? "Pick a starting point on the left."
                : gate ? "You reached the end of the path. Fight the boss, or start a new map to farm more."
                       : "Pick your next stop. You can only go forward.";
            _lblInfo.Text = $"{run.CurrentBiome.Name}  ·  Map {map.Number}  ·  Stop {map.Visited.Count} of {map.Steps}  ·  HP {run.Player.Hp} / {run.Player.MaxHp}\n"
                          + (string.IsNullOrEmpty(message) ? where : message);
        }
    }

    /// <summary>Draws the map (paths and stops) and handles hovering and clicking the stops.</summary>
    internal sealed class MapView : DesignControl
    {
        public const int DesignW = 1792, DesignH = 790;
        private const int PadX = 90, PadTop = 56, PadBottom = 70, NodeR = 36, BossR = 60;

        public event Action<MapNode>? NodeClicked;

        private static readonly Font LevelFont = new("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font NoteFont  = new("Segoe UI", 15f, FontStyle.Italic, GraphicsUnit.Pixel);
        private static readonly Font StartFont = UiFonts.Ui(18f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Color Cream = Color.FromArgb(232, 220, 192);

        private readonly GameTooltip _tip = new(30000);
        private readonly List<NodeSpot> _spots = new();
        private readonly Dictionary<int, Enemy> _enemies = new();
        private GameRun? _run;
        private AdventureMap? _map;
        private int? _hover;

        public MapView()
        {
            Size = new Size(DesignW, DesignH);
        }

        public void SetRun(GameRun run)
        {
            _run = run;
            _map = run.EnsureMap();
            _hover = null;

            // The enemy at each fight stop, so the map can show who waits there.
            _enemies.Clear();
            foreach (var n in _map.Nodes.Where(n => n.Type is MapNodeType.Fight or MapNodeType.Elite))
                _enemies[n.Id] = AdventureMap.EnemyAt(n, run.Player, run.CurrentBiome);

            foreach (var s in _spots) { Controls.Remove(s); s.Dispose(); }
            _spots.Clear();
            foreach (var n in _map.Nodes)
            {
                var c = Center(n);
                int r = Radius(n) + 6;
                // Design units: the game scales controls when they are added.
                var spot = new NodeSpot(this, n) { Location = new Point(c.X - r, c.Y - r), Size = new Size(2 * r, 2 * r) };
                _spots.Add(spot);
                Controls.Add(spot);
                _tip.SetToolTip(spot, TipFor(n));
                _tip.SetTitleColor(spot, ColorFor(n));
            }
            Invalidate(true);
        }

        // ── Layout (design units) ──────────────────────────────────────────

        private Point Center(MapNode n)
        {
            int steps = Math.Max(1, _map!.Steps);
            int x = PadX + n.Column * (DesignW - 2 * PadX) / steps;
            int lane = n.Type == MapNodeType.Boss ? (AdventureMap.LaneCount - 1) / 2 : n.Lane;
            int y = PadTop + lane * (DesignH - PadTop - PadBottom) / (AdventureMap.LaneCount - 1);
            return new Point(x, y);
        }

        private static int Radius(MapNode n) => n.Type == MapNodeType.Boss ? BossR : NodeR;

        private bool Reachable(MapNode n) => _map != null && _map.CanReach(n);

        // ── Look ───────────────────────────────────────────────────────────

        internal static Color ThreatColor(Threat t) => t switch
        {
            Threat.Trivial => Color.FromArgb(157, 157, 157),
            Threat.Easy    => Color.FromArgb(64, 191, 64),
            Threat.Even    => Color.FromArgb(255, 209, 0),
            Threat.Hard    => Color.FromArgb(255, 128, 0),
            _              => Color.FromArgb(255, 40, 32),
        };

        internal static string ThreatText(Threat t) => t switch
        {
            Threat.Trivial => "Trivial: far below you",
            Threat.Easy    => "Easy: a little below you",
            Threat.Even    => "Even fight",
            Threat.Hard    => "Hard: stronger than you",
            _              => "Deadly: much stronger than you",
        };

        private Color ColorFor(MapNode n) => n.Type switch
        {
            MapNodeType.Fight or MapNodeType.Elite when _enemies.TryGetValue(n.Id, out var e) && _run != null
                => ThreatColor(ThreatRating.Of(e, _run.Player.Level)),
            MapNodeType.Mystery  => Color.FromArgb(176, 130, 255),
            MapNodeType.Treasure => MmoSkin.Gold,
            MapNodeType.Campfire => Color.FromArgb(122, 230, 138),
            MapNodeType.Boss     => Color.FromArgb(255, 70, 70),
            _                    => Cream,
        };

        private static string IconFor(MapNode n) => n.Type switch
        {
            MapNodeType.Fight    => "swords",
            MapNodeType.Elite    => "dragon",
            MapNodeType.Mystery  => "dice",
            MapNodeType.Treasure => "bag",
            MapNodeType.Campfire => "fire",
            _                    => "skull",
        };

        private string TipFor(MapNode n)
        {
            var map = _map!;
            string footer = n.Cleared ? "You have been here."
                          : n.Type == MapNodeType.Boss && !Reachable(n) ? "Walk a whole path to reach the boss."
                          : Reachable(n) ? "Click to go here."
                          : "You can't reach this yet.";
            switch (n.Type)
            {
                case MapNodeType.Fight:
                case MapNodeType.Elite:
                {
                    var e = _enemies[n.Id];
                    var threat = ThreatRating.Of(e, _run!.Player.Level);
                    string spells = string.Join(", ", e.Spells.Select(s => s.SpellName));
                    return $"{(n.Type == MapNodeType.Elite ? "Elite: " : "")}{e.Name}\n"
                         + $"Level {e.Level} {e.Class}  ·  {e.HP} HP\n"
                         + $"{ThreatText(threat)}\n"
                         + "─\n"
                         + $"Uses {e.ResourceName}." + (spells.Length > 0 ? $" Spells: {spells}." : "") + "\n"
                         + (n.Type == MapNodeType.Elite ? "Elites are tougher and drop better loot.\n" : "")
                         + "─\n" + footer;
                }
                case MapNodeType.Mystery:
                    return "Mystery\nSomething waits here: a fight, loot, gold or a stranger.\nYou won't know until you go.\n─\n" + footer;
                case MapNodeType.Treasure:
                    return "Treasure Chest\nA piece of gear and some gold. No fight.\n─\n" + footer;
                case MapNodeType.Campfire:
                    return "Campfire\nRest to heal 40% of your health and resource,\nand use your camp: spells, talents, crafting and the shop.\n─\n" + footer;
                default:
                {
                    var run = _run!;
                    bool final = run.WorldBossesDefeated >= 3;
                    int req = final ? BossRegistry.GetLevelRequirement(BiomeType.Forest, 0)
                                    : BossRegistry.GetLevelRequirement(run.CurrentBiome.Type, run.WorldBossesDefeated + 1);
                    string who = final ? "The Void Sovereign" : string.Join(" / ", run.CurrentBiome.BossPool);
                    return $"{(final ? "Final Boss" : "World Boss")}\n{who}\nNeeds level {req} (you are {run.Player.Level})\n─\n{footer}";
                }
            }
        }

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            g.Clear(UITheme.COL_BG);
            UiArt.FillStone(g, new Rectangle(0, 0, w, h));
            using (var dark = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(150, 8, 6, 4), Color.FromArgb(90, 20, 16, 10), 0f))
                g.FillRectangle(dark, 0, 0, w, h);
            MmoSkin.DrawFrame(g, new Rectangle(0, 0, w, h), Color.FromArgb(120, 100, 70), 2);
            var map = _map;
            if (map == null || _run == null) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Paths: walked = gold, the ways on from here = bright, the rest = faint.
            var walked = new HashSet<(int, int)>(map.Visited.Zip(map.Visited.Skip(1)));
            int? here = map.CurrentNodeId;
            foreach (var n in map.Nodes)
                foreach (var next in n.Next.Select(map.Find).OfType<MapNode>())
                {
                    var a = Center(n); var b = Center(next);
                    bool onWay = walked.Contains((n.Id, next.Id));
                    bool open = here == n.Id;
                    var color = onWay ? MmoSkin.Gold : open ? Cream : Color.FromArgb(90, 78, 58);
                    using var pen = new Pen(color, onWay ? 6 : open ? 4 : 3);
                    if (!onWay && !open) pen.DashStyle = DashStyle.Dash;
                    g.DrawLine(pen, a, b);
                }

            foreach (var n in map.Nodes) DrawNode(g, n);
            g.SmoothingMode = SmoothingMode.None;
        }

        private void DrawNode(Graphics g, MapNode n)
        {
            var map = _map!;
            var c = Center(n);
            int r = Radius(n);
            bool reach = Reachable(n), hover = _hover == n.Id, here = map.CurrentNodeId == n.Id;
            bool faded = !reach && !n.Cleared && !here && n.Type != MapNodeType.Boss;
            var color = ColorFor(n);
            var rect = new Rectangle(c.X - r, c.Y - r, 2 * r, 2 * r);

            if (reach || hover)
            {
                int glow = hover ? 14 : 9;
                using var halo = new GraphicsPath();
                halo.AddEllipse(Rectangle.Inflate(rect, glow, glow));
                using var b = new PathGradientBrush(halo) { CenterColor = Color.FromArgb(hover ? 170 : 110, MmoSkin.GoldHi), SurroundColors = new[] { Color.FromArgb(0, MmoSkin.Gold) } };
                g.FillPath(b, halo);
            }

            using (var ink = new SolidBrush(MmoSkin.Ink)) g.FillEllipse(ink, Rectangle.Inflate(rect, 2, 2));
            Color rimHi = hover || here ? MmoSkin.GoldHi : faded ? MmoSkin.Scale(color, .45f) : MmoSkin.Lighten(color, .35f);
            Color rimLo = hover || here ? MmoSkin.Gold : MmoSkin.Scale(color, faded ? .25f : .45f);
            using (var rim = new LinearGradientBrush(Rectangle.Inflate(rect, 1, 1), rimHi, rimLo, 90f)) g.FillEllipse(rim, rect);

            var face = Rectangle.Inflate(rect, -5, -5);
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(face);
                using var body = new PathGradientBrush(path)
                {
                    CenterPoint = new PointF(face.X + face.Width / 2f, face.Y + face.Height * .4f),
                    CenterColor = n.Cleared ? Color.FromArgb(40, 36, 30) : MmoSkin.Scale(color, faded ? .22f : .42f),
                    SurroundColors = new[] { Color.FromArgb(10, 8, 7) },
                    FocusScales = new PointF(.2f, .2f),
                };
                g.FillPath(body, path);
            }

            int icon = (int)(face.Width * .6f);
            var ir = new Rectangle(c.X - icon / 2, c.Y - icon / 2, icon, icon);
            if (n.Cleared && !here) UiArt.DrawIcon(g, "check", ir, Color.FromArgb(150, 140, 120));
            else if (faded) UiArt.DrawIcon(g, IconFor(n), ir, MmoSkin.Scale(color, .7f));
            else UiArt.DrawGlowingIcon(g, IconFor(n), ir, MmoSkin.Lighten(color, .5f), color);

            // Under the stop: the enemy's level for fights, "You" where you stand.
            string? under = here ? "YOU"
                : !n.Cleared && _enemies.TryGetValue(n.Id, out var e) ? $"Lv {e.Level}{(n.Type == MapNodeType.Elite ? " Elite" : "")}"
                : null;
            if (under != null)
            {
                var tr = new Rectangle(c.X - 60, c.Y + r + 4, 120, 20);
                var shadow = tr; shadow.Offset(1, 1);
                var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(g, under, LevelFont, shadow, Color.Black, flags);
                TextRenderer.DrawText(g, under, LevelFont, tr, here ? MmoSkin.GoldHi : faded ? MmoSkin.Scale(color, .75f) : color, flags);
            }
            if (n.Type == MapNodeType.Boss)
                TextRenderer.DrawText(g, "WORLD BOSS", StartFont, new Rectangle(c.X - 90, c.Y - r - 32, 180, 26), color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }

        internal void SetHover(MapNode? n)
        {
            int? id = n?.Id;
            if (_hover == id) return;
            _hover = id;
            Invalidate(true);
        }

        internal void Click(MapNode n)
        {
            if (!Reachable(n)) return;
            UIAudioHelper.PlayTooltipSound();
            NodeClicked?.Invoke(n);
        }

        /// <summary>
        /// An invisible spot over a stop: it shows the map behind it, carries the stop's hover box,
        /// and tells the map when it is hovered or clicked.
        /// </summary>
        private sealed class NodeSpot : Control
        {
            private readonly MapView _view;
            private readonly MapNode _node;

            public NodeSpot(MapView view, MapNode node)
            {
                _view = view;
                _node = node;
                Cursor = view.Reachable(node) ? Cursors.Hand : Cursors.Default;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }

            protected override void OnMouseEnter(EventArgs e) { _view.SetHover(_node); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _view.SetHover(null); base.OnMouseLeave(e); }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button == MouseButtons.Left) _view.Click(_node);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (Parent is DesignControl dc && dc.PaintChildBackground(e.Graphics, this)) return;
                e.Graphics.Clear(UITheme.COL_BG);
            }

            protected override void OnPaint(PaintEventArgs e) { }
        }
    }
}

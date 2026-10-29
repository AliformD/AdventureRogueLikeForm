using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The inside of the Victory window, in the Ironforge look:
    ///   • top: who you beat, the rewards (XP, gold, materials) and your experience bar,
    ///   • left: on a level up, a "before → after" table of every stat that went up, talent points
    ///     and new spells. Without a level up it shows what the next level will give,
    ///   • right: each item that dropped as a card with its gear icon, its stats and how it compares
    ///     to what you wear.
    /// The Continue and Combat Log buttons sit on top of it (see PostCombatScreen).
    /// </summary>
    internal sealed class VictorySheet : DesignControl
    {
        public const int DesignW = 1600, DesignH = 840;

        /// <summary>Where the two columns are; the combat log covers this area when it is open.</summary>
        public static readonly Rectangle ColumnsArea = new(0, 176, DesignW, 560);

        private static readonly Font TitleFont  = UiFonts.Title(40f, GraphicsUnit.Pixel);
        private static readonly Font BannerFont = UiFonts.Title(34f, GraphicsUnit.Pixel);
        private static readonly Font HeadFont   = UiFonts.Ui(24f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font ChipFont   = UiFonts.Ui(22f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font NameFont   = UiFonts.Ui(24f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font RowFont    = new("Segoe UI", 19f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font BoldFont   = new("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font SubFont    = new("Segoe UI", 16f, FontStyle.Italic, GraphicsUnit.Pixel);
        private static readonly Font SmallFont  = new("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font BarFont    = new("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font TagFont    = new("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Color Cream = Color.FromArgb(232, 220, 192);
        private static readonly Color Dim   = Color.FromArgb(160, 150, 130);
        private static readonly Color Gain  = Color.FromArgb(80, 220, 100);
        private static readonly Color Loss  = Color.FromArgb(235, 90, 75);
        private static readonly Color XpPurple = Color.FromArgb(150, 90, 220);

        private const int LeftX = 0, LeftW = 740, RightX = 780, RightW = 820;
        private const int CardH = 150, CardGap = 12;

        private Character? _player;
        private string _enemyName = "";
        private LootResult _loot = new();
        private int _levelBefore, _levelAfter;
        private List<LevelUpSummary.Row> _rows = new();
        private List<Spell> _newSpells = new();

        public VictorySheet()
        {
            Size = new Size(DesignW, DesignH);
        }

        public void SetResult(Character player, string enemyName, LootResult loot, int levelBefore, int levelAfter, List<Spell>? allSpells)
        {
            _player = player;
            _enemyName = enemyName;
            _loot = loot ?? new LootResult();
            _levelBefore = levelBefore;
            _levelAfter = levelAfter;
            _rows = LevelUpSummary.Rows(player, levelAfter - levelBefore);
            _newSpells = (allSpells ?? new List<Spell>())
                .Where(s => s.SpellClass == player.ClassType && s.UnlockLevel > levelBefore && s.UnlockLevel <= levelAfter)
                .OrderBy(s => s.UnlockLevel).ThenBy(s => s.SpellName)
                .ToList();
            Invalidate();
        }

        private bool LeveledUp => _levelAfter > _levelBefore;

        // ── Painting ────────────────────────────────────────────────────

        protected override void PaintDesign(Graphics g, int w, int h)
        {
            g.Clear(UITheme.COL_BG);
            UiArt.FillStone(g, new Rectangle(0, 0, w, h));
            var p = _player;
            if (p == null) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            PaintTop(g, p);
            if (LeveledUp) PaintLevelUp(g, p);
            else PaintNextLevel(g, p);
            PaintLoot(g, p);
            TextRenderer.DrawText(g, "or press Space", SubFont, new Rectangle(1000, ColumnsArea.Bottom + 24, 300, 72), Dim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            g.SmoothingMode = SmoothingMode.None;
        }

        /// <summary>"Wolf defeated!", the reward chips and the experience bar.</summary>
        private void PaintTop(Graphics g, Character p)
        {
            var center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            DrawShadowText(g, $"{_enemyName} defeated!", TitleFont, UiArt.WowYellow, new Rectangle(0, 0, DesignW, 56), center, 2);

            var chips = new List<(string text, Color color)>
            {
                ($"+{_loot.XPGained} XP", Color.FromArgb(196, 150, 255)),
                ($"+{_loot.GoldGained} Gold", UiArt.WowYellow),
            };
            foreach (var m in _loot.Materials.Where(m => m.Value > 0))
                chips.Add(($"+{m.Value} {m.Key}", Cream));
            const int chipH = 42, chipGap = 14;
            var widths = chips.Select(c => TextRenderer.MeasureText(g, c.text, ChipFont, Size.Empty, TextFormatFlags.NoPadding).Width + 44).ToList();
            int x = (DesignW - (widths.Sum() + chipGap * (chips.Count - 1))) / 2;
            for (int i = 0; i < chips.Count; i++)
            {
                var r = new Rectangle(x, 62, widths[i], chipH);
                using (var fill = new LinearGradientBrush(r, Color.FromArgb(44, 36, 26), Color.FromArgb(14, 11, 8), 90f)) g.FillRectangle(fill, r);
                MmoSkin.DrawFrame(g, r, chips[i].color, 2);
                DrawShadowText(g, chips[i].text, ChipFont, chips[i].color, r, center);
                x += widths[i] + chipGap;
            }

            // Experience bar with the level on the left.
            bool atCap = p.MaxLevel > 0 && p.Level >= p.MaxLevel;
            DrawShadowText(g, $"Level {p.Level}", HeadFont, UiArt.WowYellow, new Rectangle(200, 120, 150, 34),
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            string barText = atCap ? "Max level" : $"{p.XP} / {p.XPToNextLevel} XP";
            MmoSkin.DrawBar(g, new Rectangle(370, 124, 1030, 28), atCap ? 1f : Fraction(p.XP, p.XPToNextLevel), XpPurple, barText, BarFont);
        }

        /// <summary>The gold "LEVEL UP!" banner and the before → after table.</summary>
        private void PaintLevelUp(Graphics g, Character p)
        {
            int top = ColumnsArea.Y;
            var banner = new Rectangle(LeftX, top, LeftW, 64);
            using (var glow = new LinearGradientBrush(banner, Color.FromArgb(150, 120, 80, 10), Color.FromArgb(40, 60, 40, 5), 90f)) g.FillRectangle(glow, banner);
            MmoSkin.DrawFrame(g, banner, MmoSkin.GoldHi, 3);
            MmoWindow.Diamond(g, banner.X + 30, banner.Y + banner.Height / 2, 9);
            MmoWindow.Diamond(g, banner.Right - 30, banner.Y + banner.Height / 2, 9);
            int gained = _levelAfter - _levelBefore;
            string title = gained == 1 ? "Level Up!" : $"Level Up x{gained}!";
            var center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            // "Level Up!  1 ➜ 2". The title font has no arrow, so the arrow is drawn as a shape.
            string first = $"{title}   {_levelBefore}", second = _levelAfter.ToString();
            int w1 = TextRenderer.MeasureText(g, first, BannerFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            int w2 = TextRenderer.MeasureText(g, second, BannerFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            const int arrowW = 30, arrowGap = 16;
            int bx = banner.X + (banner.Width - (w1 + arrowGap * 2 + arrowW + w2)) / 2, mid = banner.Y + banner.Height / 2;
            var oneLine = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            DrawShadowText(g, first, BannerFont, MmoSkin.GoldHi, new Rectangle(bx, banner.Y, w1 + 10, banner.Height), oneLine, 2);
            DrawArrow(g, bx + w1 + arrowGap, mid, arrowW);
            DrawShadowText(g, second, BannerFont, Gain, new Rectangle(bx + w1 + arrowGap * 2 + arrowW, banner.Y, w2 + 10, banner.Height), oneLine, 2);

            // Table header.
            int y = banner.Bottom + 12;
            const int nameX = LeftX + 24, beforeX = LeftX + 330, arrowX = LeftX + 440, afterX = LeftX + 480, gainX = LeftX + 600, colW = 100;
            var right = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            var left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, "STAT", TagFont, new Rectangle(nameX, y, 200, 22), Dim, left);
            TextRenderer.DrawText(g, "BEFORE", TagFont, new Rectangle(beforeX, y, colW, 22), Dim, right);
            TextRenderer.DrawText(g, "NOW", TagFont, new Rectangle(afterX, y, colW, 22), Dim, right);
            TextRenderer.DrawText(g, "GAIN", TagFont, new Rectangle(gainX, y, colW, 22), Dim, right);
            y += 26;

            var rows = _rows.Select(r => (r.Stat, r.Before, r.After)).ToList();
            rows.Add(("Talent Points", p.TalenPoints - gained, p.TalenPoints));
            int bottom = ColumnsArea.Bottom - (_newSpells.Count > 0 ? 70 : 0);
            int rowH = Math.Clamp((bottom - y - 30) / Math.Max(1, rows.Count), 24, 31);   // squeeze rows a little so every stat fits
            for (int i = 0; i < rows.Count; i++)
            {
                if (y + rowH > bottom) break;
                var (stat, before, after) = rows[i];
                var band = new Rectangle(LeftX + 8, y, LeftW - 16, rowH);
                if (i % 2 == 0) using (var stripe = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillRectangle(stripe, band);
                bool talent = stat == "Talent Points";
                TextRenderer.DrawText(g, stat, talent ? BoldFont : RowFont, new Rectangle(nameX, y, 300, rowH), talent ? UiArt.WowYellow : Cream, left);
                TextRenderer.DrawText(g, before.ToString(), RowFont, new Rectangle(beforeX, y, colW, rowH), Dim, right);
                TextRenderer.DrawText(g, "→", RowFont, new Rectangle(arrowX, y, 30, rowH), MmoSkin.Gold, left);
                TextRenderer.DrawText(g, after.ToString(), BoldFont, new Rectangle(afterX, y, colW, rowH), Color.White, right);
                TextRenderer.DrawText(g, $"+{after - before}", BoldFont, new Rectangle(gainX, y, colW, rowH), Gain, right);
                y += rowH;
            }
            if (y + 30 <= bottom)
                TextRenderer.DrawText(g, "Your health is refilled to full.", SubFont, new Rectangle(nameX, y + 6, LeftW, 24), Dim, left);

            if (_newSpells.Count > 0)
            {
                int sy = ColumnsArea.Bottom - 64;
                DrawShadowText(g, "New spells to learn at camp:", BoldFont, UiArt.WowYellow, new Rectangle(nameX, sy, LeftW - 40, 26), left);
                string list = string.Join(",  ", _newSpells.Select(s => $"{s.SpellName} ({SaveSystem.GetSpellPurchaseCost(s)}g)"));
                TextRenderer.DrawText(g, list, RowFont, new Rectangle(nameX, sy + 30, LeftW - 40, 28), Cream,
                    left | TextFormatFlags.EndEllipsis);
            }
        }

        /// <summary>A gold arrow pointing right, <paramref name="w"/> wide, centred up and down on <paramref name="y"/>.</summary>
        private static void DrawArrow(Graphics g, int x, int y, int w)
        {
            int h = w * 2 / 3, shaft = h / 3;
            var pts = new[]
            {
                new Point(x, y - shaft / 2), new Point(x + w - h / 2, y - shaft / 2), new Point(x + w - h / 2, y - h / 2),
                new Point(x + w, y), new Point(x + w - h / 2, y + h / 2), new Point(x + w - h / 2, y + shaft / 2), new Point(x, y + shaft / 2),
            };
            using (var b = new LinearGradientBrush(new Rectangle(x, y - h / 2 - 1, w, h + 2), MmoSkin.GoldHi, MmoSkin.Gold, 90f)) g.FillPolygon(b, pts);
            using (var pen = new Pen(MmoSkin.Ink, 1.5f)) g.DrawPolygon(pen, pts);
        }

        /// <summary>No level up: how far to the next level and what it will give.</summary>
        private void PaintNextLevel(Graphics g, Character p)
        {
            int top = ColumnsArea.Y;
            Heading(g, "Next Level", LeftX, top, LeftW);
            int y = top + 58;
            var left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (p.MaxLevel > 0 && p.Level >= p.MaxLevel)
            {
                TextRenderer.DrawText(g, "You are at the level cap. Experience turns into gold.", RowFont, new Rectangle(LeftX + 24, y, LeftW - 48, 30), Cream, left);
                return;
            }
            int need = Math.Max(0, p.XPToNextLevel - p.XP);
            TextRenderer.DrawText(g, $"{need} more XP to reach level {p.Level + 1}.", BoldFont, new Rectangle(LeftX + 24, y, LeftW - 48, 30), Cream, left);
            y += 44;
            TextRenderer.DrawText(g, "Each level gives you:", SubFont, new Rectangle(LeftX + 24, y, LeftW - 48, 26), Dim, left);
            y += 32;

            // Same rows as a level up, but just the per-level gain.
            var gains = LevelUpSummary.Rows(p, 1).Select(r => (r.Stat, r.Gain)).ToList();
            gains.Add(("Talent Point", 1));
            int perColumn = (gains.Count + 1) / 2;
            for (int i = 0; i < gains.Count; i++)
            {
                var (stat, gain) = gains[i];
                int col = i / perColumn, rowY = y + (i % perColumn) * 32;
                if (rowY + 30 > ColumnsArea.Bottom) continue;
                int cx = LeftX + 24 + col * 360;
                TextRenderer.DrawText(g, $"+{gain}", BoldFont, new Rectangle(cx, rowY, 60, 30), Gain, left);
                TextRenderer.DrawText(g, stat, RowFont, new Rectangle(cx + 64, rowY, 280, 30), Cream, left);
            }
        }

        /// <summary>The loot column: one card per item that dropped.</summary>
        private void PaintLoot(Graphics g, Character p)
        {
            int top = ColumnsArea.Y;
            int count = _loot.DroppedItems?.Count ?? 0;
            Heading(g, "Loot", RightX, top, RightW, count == 0 ? "" : count == 1 ? "1 item, sent to your bag" : $"{count} items, sent to your bag");
            int y = top + 58;
            if (count == 0)
            {
                TextRenderer.DrawText(g, "No gear this time.", SubFont, new Rectangle(RightX + 24, y, RightW, 30), Dim,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                return;
            }
            int shown = 0;
            foreach (var item in _loot.DroppedItems!)
            {
                bool lastSlot = y + CardH * 2 + CardGap > ColumnsArea.Bottom;
                if (lastSlot && count - shown > 1)
                {
                    TextRenderer.DrawText(g, $"…and {count - shown} more in your bag.", SubFont, new Rectangle(RightX + 24, y, RightW, 30), Dim,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    break;
                }
                PaintItemCard(g, item, p, new Rectangle(RightX, y, RightW, CardH));
                y += CardH + CardGap;
                shown++;
            }
        }

        /// <summary>
        /// One dropped item: a rarity-framed square with the gear icon for its slot, then its name,
        /// what it is, its stats and how it compares to what you wear in that slot.
        /// </summary>
        private static void PaintItemCard(Graphics g, GearItem item, Character p, Rectangle r)
        {
            var color = UITheme.RarityColor(item.Rarity);
            using (var dark = new LinearGradientBrush(r, Color.FromArgb(24, 19, 14), Color.FromArgb(8, 6, 5), 90f)) g.FillRectangle(dark, r);
            using (var tint = new LinearGradientBrush(r, Color.FromArgb(40, color), Color.FromArgb(0, color), 0f)) g.FillRectangle(tint, r);
            MmoSkin.DrawFrame(g, r, color, 2);

            // Icon square.
            var sq = new Rectangle(r.X + 18, r.Y + (r.Height - 104) / 2, 104, 104);
            PaintIconSquare(g, sq, color, InventorySheet.IconFor(item.Slot));

            int tx = sq.Right + 20, tw = r.Right - 18 - tx;
            var left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            int y = r.Y + 12;

            // Name, plus an UPGRADE / can't-use tag on the right.
            var worn = GearCompare.EquippedInSlot(p, item);
            var changes = GearCompare.Changes(item, worn);
            bool canUse = item.CanEquip(p);
            string? tag = !canUse ? (item.LevelRequired > p.Level ? $"NEEDS LEVEL {item.LevelRequired}" : "YOU CAN'T USE THIS")
                        : changes.Sum(c => c.Change) > 0 ? "UPGRADE" : null;
            int tagW = 0;
            if (tag != null)
            {
                tagW = TextRenderer.MeasureText(g, tag, TagFont, Size.Empty, TextFormatFlags.NoPadding).Width + 22;
                var tr = new Rectangle(r.Right - 18 - tagW, y + 2, tagW, 26);
                var tagColor = canUse ? Gain : Loss;
                using (var b = new SolidBrush(Color.FromArgb(60, tagColor))) g.FillRectangle(b, tr);
                using (var pen = new Pen(tagColor)) g.DrawRectangle(pen, tr);
                TextRenderer.DrawText(g, tag, TagFont, tr, tagColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            DrawShadowText(g, item.ItemName, NameFont, color, new Rectangle(tx, y, tw - tagW - 10, 30), left);
            y += 32;

            string material = !item.IsWeapon && !string.IsNullOrEmpty(item.Material) ? $"  ·  {item.Material}" : "";
            string kind = item.IsWeapon && !string.IsNullOrEmpty(item.WeaponType) ? item.WeaponType : item.Slot;
            TextRenderer.DrawText(g, $"{item.Rarity}  ·  {kind}{material}  ·  Level {item.LevelRequired}", SubFont,
                new Rectangle(tx, y, tw, 22), MmoSkin.Lighten(color, .25f), left);
            y += 28;

            // Stats as white "+5 Strength" pieces in a row.
            var stats = new List<string>();
            if (item.Armor > 0) stats.Add($"{item.Armor} Armor");
            foreach (var s in item.Stats ?? new List<StatEntry>())
                if (!string.IsNullOrWhiteSpace(s.Stat)) stats.Add($"+{s.Value} {s.Stat}");
            if (stats.Count == 0) stats.Add("No stats");
            DrawPieces(g, stats.Select(s => (s, Color.White)).ToList(), BoldFont, tx, y, tw);
            y += 32;

            // Compared to what you wear.
            string vs = worn == null ? $"Empty {item.Slot} slot:" : $"vs your {worn.ItemName}:";
            int vsW = Math.Min(tw / 2, TextRenderer.MeasureText(g, vs, SmallFont, Size.Empty, TextFormatFlags.NoPadding).Width);
            TextRenderer.DrawText(g, vs, SmallFont, new Rectangle(tx, y, vsW, 26), Dim, left);
            var pieces = changes.Count == 0
                ? new List<(string, Color)> { ("No change", Dim) }
                : changes.Select(c => ($"{(c.Change > 0 ? "+" : "")}{c.Change} {c.Stat}", c.Change > 0 ? Gain : Loss)).ToList();
            DrawPieces(g, pieces, BoldFont, tx + vsW + 12, y, tw - vsW - 12);
        }

        /// <summary>Draws short bits of text left to right with a gap, stopping (with "…") when out of room.</summary>
        private static void DrawPieces(Graphics g, List<(string text, Color color)> pieces, Font font, int x, int y, int w)
        {
            int cx = x, end = x + w;
            var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            for (int i = 0; i < pieces.Count; i++)
            {
                var (text, color) = pieces[i];
                int pw = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding).Width;
                if (cx + pw > end)
                {
                    TextRenderer.DrawText(g, "…", font, new Rectangle(cx, y, 30, 26), Dim, flags);
                    return;
                }
                TextRenderer.DrawText(g, text, font, new Rectangle(cx, y, pw + 4, 26), color, flags);
                cx += pw + 22;
            }
        }

        /// <summary>A beveled item square in the rarity colour with the slot's gear icon, like the Inventory's squares.</summary>
        private static void PaintIconSquare(Graphics g, Rectangle sq, Color color, string icon)
        {
            var o = new Rectangle(sq.X, sq.Y, sq.Width - 1, sq.Height - 1);
            using (var ink = new SolidBrush(MmoSkin.Ink)) { using var path = MmoSkin.Rounded(o, 7); g.FillPath(ink, path); }
            using (var rim = new LinearGradientBrush(new Rectangle(sq.X, sq.Y - 1, sq.Width, sq.Height + 2), MmoSkin.Lighten(color, .45f), MmoSkin.Scale(color, .35f), 90f))
            { using var path = MmoSkin.Rounded(Rectangle.Inflate(o, -2, -2), 6); g.FillPath(rim, path); }
            var face = Rectangle.Inflate(o, -6, -6);
            using (var path = MmoSkin.Rounded(face, 5))
            using (var body = new PathGradientBrush(path)
            {
                CenterPoint = new PointF(face.X + face.Width / 2f, face.Y + face.Height * .4f),
                CenterColor = MmoSkin.Scale(color, .5f),
                SurroundColors = new[] { Color.FromArgb(10, 8, 7) },
                FocusScales = new PointF(.2f, .2f),
            })
                g.FillPath(body, path);
            int size = (int)(face.Width * .6f);
            UiArt.DrawGlowingIcon(g, icon, new Rectangle(face.X + (face.Width - size) / 2, face.Y + (face.Height - size) / 2, size, size),
                MmoSkin.Lighten(color, .5f), color);
        }

        /// <summary>A gold-brown heading strip like the Character and Inventory pages, with optional text on the right.</summary>
        private static void Heading(Graphics g, string title, int x, int y, int w, string right = "")
        {
            var head = new Rectangle(x, y, w, 46);
            using (var b = new LinearGradientBrush(head, Color.FromArgb(110, 82, 36), Color.FromArgb(0, 40, 30, 20), 0f)) g.FillRectangle(b, head);
            using (var line = new Pen(Color.FromArgb(120, MmoSkin.Gold), 1)) g.DrawLine(line, x, y, x + w, y);
            DrawShadowText(g, title, HeadFont, UiArt.WowYellow, new Rectangle(x + 16, y, w - 32, 46), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (right.Length > 0)
                TextRenderer.DrawText(g, right, SmallFont, new Rectangle(x, y, w - 16, 46), Cream,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}

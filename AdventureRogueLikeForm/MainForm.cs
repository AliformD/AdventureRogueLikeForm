using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLike;
using AdventureRogueLike.Items;
using AdventureRogueLike.Spells;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The single persistent game window.  All "screens" are Panels managed here;
    /// only one is visible at a time.  Combat is delegated to Form1 shown as a dialog.
    /// </summary>
    public class MainForm : Form
    {
        // ── Active run state ───────────────────────────────────────────────
        private GameRun _run;
        private List<Spell> _allSpells = new();
        private readonly Random _rng = new();

        // ── Screen panels ──────────────────────────────────────────────────
        private Panel _pnlClassSelect;
        private Panel _pnlMainMenu;
        private Panel _pnlPostCombat;
        private Panel _pnlRest;
        private Panel _pnlInventory;
        private Panel _pnlSpellBook;
        private Panel _pnlStats;
        private Panel _pnlBossIntro;
        private Panel _pnlRunEnd;

        // Reusable labels updated each time a screen is shown
        private Label _lblMMBiome, _lblMMPlayer, _lblMMKills;
        private Button _btnMMRest;
        private Panel _pnlPostCombatContent;
        private Panel _pnlInventoryList;
        private Panel _pnlItemDetail;
        private Panel _pnlSpellBookList;
        private Panel _pnlStatsList;
        private Label _lblBossInfo;
        private Button _btnBossFight;
        private Label _lblRunEndSummary;
        private string _lastUnlockedClass;
        private GearItem _hoveredItem;

        // ──────────────────────────────────────────────────────────────────
        public MainForm()
        {
            DebugLogger.Log();
            Text = "Adventure Rogue-Like";
            Size = new Size(1100, 780);
            MinimumSize = new Size(900, 680);
            BackColor = UITheme.COL_BG;
            ForeColor = UITheme.COL_TEXT;
            Font = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            LoadGameData();
            BuildAllScreens();
            InitClassSelectScreen();
            ShowScreen(_pnlClassSelect);
        }

        // ══════════════════════════════════════════════════════════════════
        //  GAME DATA
        // ══════════════════════════════════════════════════════════════════
        private void LoadGameData()
        {
            DebugLogger.Log();
            try
            {
                string spellPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "spells.json");
                _allSpells = SpellLoader.LoadSpellsFromJsonFile(spellPath);
            }
            catch { _allSpells = new List<Spell>(); }

            try
            {
                string gearPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Gear.json");
                var gear = GearLoader.LoadFromJson(gearPath);
                LootTable.Initialize(gear);
            }
            catch { LootTable.Initialize(new List<GearItem>()); }
        }

        // ══════════════════════════════════════════════════════════════════
        //  SCREEN MANAGEMENT
        // ══════════════════════════════════════════════════════════════════
        private void ShowScreen(Panel target)
        {
            DebugLogger.Log();
            foreach (Control c in Controls)
                if (c is Panel p) p.Visible = false;
            target.Visible = true;
            target.BringToFront();
        }

        private void InitializeComponent()
        {
            DebugLogger.Log();
        }

        // ══════════════════════════════════════════════════════════════════
        //  BUILD ALL SCREENS
        // ══════════════════════════════════════════════════════════════════
        private void BuildAllScreens()
        {
            DebugLogger.Log();
            _pnlClassSelect = BuildClassSelectScreen();
            _pnlMainMenu = BuildMainMenuScreen();
            _pnlPostCombat = BuildPostCombatScreen();
            _pnlRest = BuildRestScreen();
            _pnlInventory = BuildInventoryScreen();
            _pnlSpellBook = BuildSpellBookScreen();
            _pnlStats = BuildStatsScreen();
            _pnlBossIntro = BuildBossIntroScreen();
            _pnlRunEnd = BuildRunEndScreen();

            foreach (var p in new[] {
                _pnlClassSelect, _pnlMainMenu, _pnlPostCombat, _pnlRest,
                _pnlInventory, _pnlSpellBook, _pnlStats, _pnlBossIntro, _pnlRunEnd })
            {
                p.Dock = DockStyle.Fill;
                p.Visible = false;
                Controls.Add(p);
            }
        }

        // ── CLASS SELECTION ───────────────────────────────────────────────
        // Stored references to the two class choice buttons so we can re-roll them
        private Button _btnClassA, _btnClassB;
        private string _classChoiceA, _classChoiceB;

        private Panel BuildClassSelectScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();

            AddTitle(pnl, "⚔  CHOOSE YOUR CLASS", 60);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 100), Size = new Size(1100, 1) };
            pnl.Controls.Add(sep);

            var lblSub = UITheme.MakeLabel(
                "Two classes have been revealed. Choose wisely — your choice is permanent for this run.",
                0, 115, 1100, 24, new Font("Segoe UI", 10f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(lblSub);

            _btnClassA = MakeClassButton(pnl, 180, 200, 320, 300, "???", "");
            _btnClassB = MakeClassButton(pnl, 600, 200, 320, 300, "???", "");

            _btnClassA.Click += (s, e) => OnClassSelected(_classChoiceA);
            _btnClassB.Click += (s, e) => OnClassSelected(_classChoiceB);

            return pnl;
        }

        /// <summary>Call each time the class selection screen is displayed to re-roll the choices.</summary>
        private void InitClassSelectScreen()
        {
            DebugLogger.Log();
            var choices = GameRun.PickClassChoices(_rng);
            _classChoiceA = choices.Count > 0 ? choices[0] : "Monk";
            _classChoiceB = choices.Count > 1 ? choices[1] : "Warrior";

            _btnClassA.Text = _classChoiceA + "\n\n" + GameRun.ClassDescription(_classChoiceA);
            _btnClassB.Text = _classChoiceB + "\n\n" + GameRun.ClassDescription(_classChoiceB);
        }

        private Button MakeClassButton(Panel parent, int x, int y, int w, int h, string name, string desc)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.COL_PANEL2,
                ForeColor = UITheme.COL_TEXT,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                Text = name + "\n\n" + desc,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor = UITheme.COL_GOLD;
            btn.FlatAppearance.BorderSize = 2;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(35, 35, 55);
            parent.Controls.Add(btn);
            return btn;
        }

        private void OnClassSelected(string className)
        {
            DebugLogger.Log();
            _lastUnlockedClass = null;
            _run = GameRun.StartNewRun(className);

            // Give the player their first 4 class spells as a starting kit (no level gate at run start)
            var classSpells = _allSpells
                .Where(s => s.SpellClass == className)
                .OrderBy(s => s.UnlockLevel)
                .Take(4)
                .ToList();
            _run.Player.EquippedSpells = classSpells;

            RefreshMainMenu();
            ShowScreen(_pnlMainMenu);
        }

        // ── MAIN MENU ─────────────────────────────────────────────────────
        private Panel BuildMainMenuScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();

            AddTitle(pnl, "⚔  ADVENTURE ROGUE-LIKE", 20);

            _lblMMBiome = UITheme.MakeLabel("Biome: —", 40, 75, 600, 22,
                new Font("Segoe UI", 10f), UITheme.COL_GOLD, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMBiome);

            _lblMMPlayer = UITheme.MakeLabel("— select class —", 40, 100, 700, 20,
                new Font("Segoe UI", 9f), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMPlayer);

            _lblMMKills = UITheme.MakeLabel("Kills this camp: 0/3", 40, 122, 400, 18,
                new Font("Segoe UI", 8.5f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMKills);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 148), Size = new Size(1100, 1) };
            pnl.Controls.Add(sep);

            // Big action buttons
            int btnY = 200, btnW = 340, btnH = 90, gap = 40;
            int totalW = 3 * btnW + 2 * gap;
            int startX = (1100 - totalW) / 2;

            var btnAdventure = MakeBigButton("⚔  Adventure",
                "Venture forth — combat, loot, or surprises await.", startX, btnY, btnW, btnH,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnAdventure.Click += (s, e) => DoAdventure();
            pnl.Controls.Add(btnAdventure);

            _btnMMRest = MakeBigButton("🏕  Rest",
                "Manage spells, inventory & gear.\nRequires 3 kills.", startX + btnW + gap, btnY, btnW, btnH,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            _btnMMRest.Click += (s, e) => DoRest();
            pnl.Controls.Add(_btnMMRest);

            var btnBoss = MakeBigButton("💀  Boss Battle",
                "Challenge the world boss.\nLevel requirement shown.", startX + 2 * (btnW + gap), btnY, btnW, btnH,
                UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
            btnBoss.Click += (s, e) => ShowBossIntro();
            pnl.Controls.Add(btnBoss);

            // Inline message label (for non-combat adventure results)
            var lblEvent = UITheme.MakeLabel("", 40, btnY + btnH + 40, 1020, 60,
                new Font("Segoe UI", 10f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            lblEvent.Name = "lblEvent";
            pnl.Controls.Add(lblEvent);

            return pnl;
        }

        private Button MakeBigButton(string title, string sub, int x, int y, int w, int h,
            Color accentColor, Color backColor)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = accentColor,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Text = title + "\n" + sub,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor = accentColor;
            btn.FlatAppearance.BorderSize = 2;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 30, 48);
            return btn;
        }

        private void RefreshMainMenu()
        {
            DebugLogger.Log();
            if (_run == null) return;
            _lblMMBiome.Text = $"Biome: {_run.CurrentBiome.Name}  |  World Boss {_run.CurrentBiomeIndex + 1} of 3";
            bool atCap = _run.Player.MaxLevel > 0 && _run.Player.Level >= _run.Player.MaxLevel;
            string xpText = atCap ? "MAX LEVEL" : $"XP {_run.Player.XP}/{_run.Player.XPToNextLevel}";
            _lblMMPlayer.Text = $"{_run.Player.Name}  ·  {_run.Player.ClassType}  Lv.{_run.Player.Level}" +
                                $"  ·  HP {_run.Player.Hp}/{_run.Player.MaxHp}" +
                                $"  ·  {xpText}" +
                                $"  ·  Gold {_run.Player.GoldCoins}";
            _lblMMKills.Text = _run.CanRest
                ? $"Camp ready  ✓ ({_run.KillCounter} kills)"
                : $"Kills until rest: {_run.KillCounter}/3";
            _btnMMRest.Enabled = _run.CanRest;
            _btnMMRest.ForeColor = _run.CanRest ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT_DIM;
        }

        // ── ADVENTURE ─────────────────────────────────────────────────────
        private void DoAdventure()
        {
            DebugLogger.Log();
            if (_run == null) return;

            var result = AdventureResolver.Resolve(
                _run.Player.Level, _run.CurrentBiome, _run.Player, _rng);

            switch (result.OutcomeType)
            {
                case AdventureOutcomeType.StandardCombat:
                case AdventureOutcomeType.EliteCombat:
                case AdventureOutcomeType.LegendaryCombat:
                    StartCombat(result.Enemy, result.IsElite);
                    break;

                case AdventureOutcomeType.LootFind:
                    foreach (var item in result.FoundItems)
                        InventoryHelper.TryAddItem(_run.Player, item);
                    _run.Player.GoldCoins += result.Gold;
                    ShowEventMessage($"🎒 {result.Message}\n" +
                        (result.FoundItems.Count > 0
                            ? "Found: " + string.Join(", ", result.FoundItems.Select(i => i.ItemName))
                            : "Nothing of value.") +
                        $"  +{result.Gold} gold");
                    RefreshMainMenu();
                    break;

                case AdventureOutcomeType.GoldFind:
                    _run.Player.GoldCoins += result.Gold;
                    ShowEventMessage($"💰 {result.Message}");
                    RefreshMainMenu();
                    break;

                case AdventureOutcomeType.NPC:
                    ShowEventMessage($"💬 {result.Message}");
                    break;
            }
        }

        private void ShowEventMessage(string msg)
        {
            DebugLogger.Log();
            var lbl = _pnlMainMenu.Controls.Find("lblEvent", false).FirstOrDefault() as Label;
            if (lbl != null) lbl.Text = msg;
        }

        private void StartCombat(Enemy enemy, bool isElite)
        {
            DebugLogger.Log();
            var combatForm = new CombatForm();
            combatForm.LoadSpellsForCombat(_allSpells);
            combatForm.BeginCombat(_run.Player, enemy);
            combatForm.ShowDialog(this);

            var res = combatForm.LastCombatResult;
            if (res == null) return;

            if (res.Victory)
            {
                _run.KillCounter++;
                _run.TotalKills++;
                var loot = LootTable.GenerateLoot(enemy, _run.Player.Level, isElite, _rng);
                _run.Player.GainXP(loot.XPGained);
                _run.Player.GoldCoins += loot.GoldGained;
                foreach (var item in loot.DroppedItems)
                    InventoryHelper.TryAddItem(_run.Player, item);

                ShowPostCombat(enemy, loot);
            }
            else
            {
                ShowRunEnd(false);
            }
        }

        // ── POST-COMBAT ───────────────────────────────────────────────────
        private Panel BuildPostCombatScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "⚔  VICTORY!", 40);

            _pnlPostCombatContent = new Panel
            {
                Location = new Point(100, 110),
                Size = new Size(900, 400),
                BackColor = Color.Transparent,
            };
            pnl.Controls.Add(_pnlPostCombatContent);

            var btnContinue = UITheme.MakeActionButton("Continue →", 450, 540, 200, 44,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnContinue.Click += (s, e) => { RefreshMainMenu(); ShowScreen(_pnlMainMenu); };
            pnl.Controls.Add(btnContinue);

            return pnl;
        }

        private void ShowPostCombat(Enemy enemy, LootResult loot)
        {
            DebugLogger.Log();
            _pnlPostCombatContent.Controls.Clear();
            int y = 0;

            Add(_pnlPostCombatContent, $"{enemy.Name} has been defeated!", 0, y, 900, 30,
                new Font("Segoe UI", 14f, FontStyle.Bold), UITheme.COL_GOLD_LIGHT);
            y += 40;

            Add(_pnlPostCombatContent, $"XP gained:  +{loot.XPGained}", 0, y, 500, 22,
                new Font("Segoe UI", 10f), UITheme.COL_HP_GREEN);
            y += 26;

            Add(_pnlPostCombatContent, $"Gold gained:  +{loot.GoldGained}", 0, y, 500, 22,
                new Font("Segoe UI", 10f), UITheme.COL_GOLD);
            y += 26;

            bool _atCap = _run.Player.MaxLevel > 0 && _run.Player.Level >= _run.Player.MaxLevel;
            string _xpStr = _atCap ? "MAX LEVEL" : $"{_run.Player.XP}/{_run.Player.XPToNextLevel} XP";
            Add(_pnlPostCombatContent, $"Level: {_run.Player.Level}  ({_xpStr})", 0, y, 500, 22,
                new Font("Segoe UI", 10f), UITheme.COL_TEXT_DIM);
            y += 40;

            if (loot.HasItems)
            {
                Add(_pnlPostCombatContent, "Items dropped:", 0, y, 500, 22,
                    new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT);
                y += 28;
                foreach (var item in loot.DroppedItems)
                {
                    Add(_pnlPostCombatContent, $"  ·  {item.ItemName}  [{item.Rarity}]  ({item.Slot})",
                        0, y, 700, 22, new Font("Segoe UI", 10f), UITheme.RarityColor(item.Rarity));
                    y += 24;
                }
            }
            else
            {
                Add(_pnlPostCombatContent, "No items dropped.", 0, y, 500, 22,
                    new Font("Segoe UI", 10f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }

            ShowScreen(_pnlPostCombat);
        }

        // ── REST ──────────────────────────────────────────────────────────
        private Panel BuildRestScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "🏕  MAKE CAMP", 40);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 88), Size = new Size(1100, 1) };
            pnl.Controls.Add(sep);

            int btnY = 120, btnW = 180, btnH = 50, gap = 20, startX = 40;
            string[] labels = { "✨  Spells", "🎒  Inventory", "📊  Stats", "🏪  Shop (soon)", "⚒  Craft (soon)" };
            Action[] handlers =
            {
                () => { RefreshSpellBook(); ShowScreen(_pnlSpellBook); },
                () => { RefreshInventory(); ShowScreen(_pnlInventory); },
                () => { RefreshStats();     ShowScreen(_pnlStats); },
                () => ShowEventMsg(pnl, "Shop coming in a future update."),
                () => ShowEventMsg(pnl, "Crafting coming in a future update."),
            };
            Color[] colors = { UITheme.COL_GOLD, UITheme.COL_HP_GREEN, UITheme.COL_MANA_BLUE,
                                UITheme.COL_TEXT_DIM, UITheme.COL_TEXT_DIM };

            for (int i = 0; i < labels.Length; i++)
            {
                int ii = i;
                var btn = UITheme.MakeActionButton(labels[i],
                    startX + i * (btnW + gap), btnY, btnW, btnH, colors[i], UITheme.COL_PANEL2);
                btn.Click += (s, e) => handlers[ii]();
                pnl.Controls.Add(btn);
            }

            // Stub message label
            var lblMsg = new Label
            {
                Name = "lblRestMsg",
                Location = new Point(40, btnY + btnH + 16),
                Size = new Size(900, 28),
                Font = new Font("Segoe UI", 10f, FontStyle.Italic),
                ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            pnl.Controls.Add(lblMsg);
            // Footer bar at the bottom (always visible)
            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 70,
                BackColor = Color.Transparent,
            };
            pnl.Controls.Add(footer);

            var btnLeave = UITheme.MakeActionButton("↩  Leave Rest", 40, 12, 200, 44,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);

            btnLeave.Click += (s, e) => LeaveRest();
            footer.Controls.Add(btnLeave);


            return pnl;
        }

        private void ShowEventMsg(Panel pnl, string msg)
        {
            DebugLogger.Log();
            var lbl = pnl.Controls.Find("lblRestMsg", false).FirstOrDefault() as Label;
            if (lbl != null) lbl.Text = msg;
        }

        private void DoRest()
        {
            DebugLogger.Log();
            if (_run == null || !_run.CanRest) return;
            ShowScreen(_pnlRest);
        }

        private void LeaveRest()
        {
            DebugLogger.Log();
            if (_run == null) return;
            // Heal 10% MaxHp on leaving rest
            int heal = Math.Max(1, _run.Player.MaxHp / 10);
            _run.Player.Hp = Math.Min(_run.Player.MaxHp, _run.Player.Hp + heal);
            _run.KillCounter = 0;
            RefreshMainMenu();
            ShowScreen(_pnlMainMenu);
        }

        // ── INVENTORY ─────────────────────────────────────────────────────
        private Panel BuildInventoryScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "🎒  INVENTORY", 40);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 88), Size = new Size(1100, 1) };
            pnl.Controls.Add(sep);

            _pnlInventoryList = new Panel
            {
                Location = new Point(40, 100),
                Size = new Size(680, 560),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlInventoryList);

            // Item detail panel on the right
            _pnlItemDetail = new Panel
            {
                Location = new Point(750, 100),
                Size = new Size(320, 560),
                BackColor = UITheme.COL_PANEL2,
                AutoScroll = true,
                Padding = new Padding(12),
            };
            pnl.Controls.Add(_pnlItemDetail);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => ShowScreen(_pnlRest);
            footer.Controls.Add(btnDone);

            return pnl;
        }

        private void RefreshInventory()
        {
            DebugLogger.Log();
            _pnlInventoryList.Controls.Clear();
            if (_run == null) return;

            int y = 0;

            // Bag counter at the top
            Add(_pnlInventoryList, $"Bag: {_run.Player.Bag.Count} / {_run.Player.InventorySize} slots", 0, y, 600, 20,
                new Font("Segoe UI", 8.5f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
            y += 24;

            // Equipped gear
            if (_run.Player.EquippedGear?.Count > 0)
            {
                Add(_pnlInventoryList, "EQUIPPED", 0, y, 400, 20,
                    new Font("Segoe UI", 8f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
                y += 24;
                foreach (var g in _run.Player.EquippedGear)
                {
                    AddItemRow(_pnlInventoryList, ref y, g, equipped: true);
                }
                y += 12;
            }

            // Bag items
            var gearInBag = _run.Player.Bag.OfType<GearItem>().ToList();
            if (gearInBag.Count > 0)
            {
                Add(_pnlInventoryList, "BAG", 0, y, 400, 20,
                    new Font("Segoe UI", 8f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
                y += 24;
                foreach (var g in gearInBag)
                {
                    AddItemRow(_pnlInventoryList, ref y, g, equipped: false);
                }
            }

            if (y == 24)
            {
                Add(_pnlInventoryList, "No items in inventory.", 0, y, 600, 30,
                    new Font("Segoe UI", 10f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }

            // Clear detail panel when inventory refreshes
            _hoveredItem = null;
            _pnlItemDetail.Controls.Clear();
        }

        private void AddItemRow(Panel parent, ref int y, GearItem item, bool equipped)
        {
            DebugLogger.Log();
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(650, 28),
                BackColor = Color.Transparent,
            };

            var name = new Label
            {
                Text = (equipped ? "[E] " : "     ") + item.ItemName,
                Location = new Point(0, 4),
                Size = new Size(300, 20),
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = UITheme.RarityColor(item.Rarity),
                BackColor = Color.Transparent,
                AutoSize = false,
            };
            row.Controls.Add(name);

            var slot = new Label
            {
                Text = $"{item.Slot}  ·  LvReq {item.LevelRequired}",
                Location = new Point(310, 4),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            row.Controls.Add(slot);

            string btnLabel = equipped ? "Unequip" : (item.CanEquip(_run.Player) ? "Equip" : "Can't equip");
            var btnAct = UITheme.MakeActionButton(btnLabel, 540, 2, 110, 24,
                equipped ? UITheme.COL_TEXT_DIM : UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnAct.Enabled = item.CanEquip(_run.Player) || equipped;
            btnAct.Click += (s, e) =>
            {
                if (equipped) InventoryHelper.UnequipGearItem(_run.Player, item);
                else InventoryHelper.EquipGearItem(_run.Player, item);
                RefreshInventory();
            };
            row.Controls.Add(btnAct);

            // Hover event handlers
            EventHandler enterRow = (s, e) => ShowItemDetail(item);
            EventHandler leaveRow = (s, e) => { };

            row.MouseEnter += enterRow;
            row.MouseLeave += leaveRow;
            name.MouseEnter += enterRow;
            slot.MouseEnter += enterRow;
            btnAct.MouseEnter += enterRow;

            parent.Controls.Add(row);
            y += 30;
        }

        private void ShowItemDetail(GearItem item)
        {
            DebugLogger.Log();
            if (item == _hoveredItem) return;
            _hoveredItem = item;

            _pnlItemDetail.Controls.Clear();
            int dy = 0;

            // Item name with rarity color
            var lblName = new Label
            {
                Text = item.ItemName,
                Location = new Point(0, dy),
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = UITheme.RarityColor(item.Rarity),
                BackColor = Color.Transparent,
            };
            _pnlItemDetail.Controls.Add(lblName);
            dy += 28;

            // Rarity + Slot
            var lblRaritySlot = new Label
            {
                Text = $"{item.Rarity}  ·  {item.Slot}",
                Location = new Point(0, dy),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            _pnlItemDetail.Controls.Add(lblRaritySlot);
            dy += 20;

            // Level Required
            var lblLevel = new Label
            {
                Text = $"Level Required: {item.LevelRequired}",
                Location = new Point(0, dy),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            _pnlItemDetail.Controls.Add(lblLevel);
            dy += 20;

            // Armor
            if (item.Armor > 0)
            {
                var lblArmor = new Label
                {
                    Text = $"Armor: {item.Armor}",
                    Location = new Point(0, dy),
                    AutoSize = true,
                    Font = new Font("Segoe UI", 8.5f),
                    ForeColor = UITheme.COL_HP_GREEN,
                    BackColor = Color.Transparent,
                };
                _pnlItemDetail.Controls.Add(lblArmor);
                dy += 20;
            }

            // Stats
            if (item.Stats != null && item.Stats.Count > 0)
            {
                foreach (var stat in item.Stats)
                {
                    if (stat.Value.HasValue && stat.Value.Value != 0)
                    {
                        var lblStat = new Label
                        {
                            Text = $"{stat.Stat}: {stat.Value.Value}",
                            Location = new Point(0, dy),
                            AutoSize = true,
                            Font = new Font("Segoe UI", 8.5f),
                            ForeColor = stat.Value.Value > 0 ? UITheme.COL_HP_GREEN : UITheme.COL_RED_LIGHT,
                            BackColor = Color.Transparent,
                        };
                        _pnlItemDetail.Controls.Add(lblStat);
                        dy += 18;
                    }
                }
            }

            // Divider
            dy += 8;
            var sep = new Panel
            {
                Location = new Point(0, dy),
                Size = new Size(290, 1),
                BackColor = UITheme.COL_BORDER,
            };
            _pnlItemDetail.Controls.Add(sep);
            dy += 12;

            // Archetype
            if (!string.IsNullOrEmpty(item.Archetype))
            {
                var lblArch = new Label
                {
                    Text = item.Archetype,
                    Location = new Point(0, dy),
                    AutoSize = true,
                    Font = new Font("Segoe UI", 8f, FontStyle.Italic),
                    ForeColor = UITheme.COL_TEXT_DIM,
                    BackColor = Color.Transparent,
                };
                _pnlItemDetail.Controls.Add(lblArch);
                dy += 18;
            }

            // Source
            if (!string.IsNullOrEmpty(item.Source))
            {
                var lblSource = new Label
                {
                    Text = item.Source,
                    Location = new Point(0, dy),
                    AutoSize = true,
                    Font = new Font("Segoe UI", 8f, FontStyle.Italic),
                    ForeColor = UITheme.COL_TEXT_DIM,
                    BackColor = Color.Transparent,
                };
                _pnlItemDetail.Controls.Add(lblSource);
            }
        }

        // ── SPELL BOOK ────────────────────────────────────────────────────
        private Panel BuildSpellBookScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "✨  SPELL BOOK", 40);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 88), Size = new Size(1100, 1) };
            pnl.Controls.Add(sep);

            _pnlSpellBookList = new Panel
            {
                Location = new Point(40, 100),
                Size = new Size(1020, 560),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlSpellBookList);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => ShowScreen(_pnlRest);
            footer.Controls.Add(btnDone);

            return pnl;
        }

        private void RefreshSpellBook()
        {
            DebugLogger.Log();
            _pnlSpellBookList.Controls.Clear();
            if (_run == null) return;

            var loadout = _run.Player.EquippedSpells ?? new List<Spell>();
            var available = _allSpells
                .Where(s => s.SpellClass == _run.Player.ClassType && s.UnlockLevel <= _run.Player.Level)
                .OrderBy(s => s.UnlockLevel)
                .ThenBy(s => s.SpellName)
                .ToList();

            int y = 0;

            Add(_pnlSpellBookList, $"Current Loadout ({loadout.Count}/6): reorder with ↑/↓",
                0, y, 900, 22, new Font("Segoe UI", 9f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 28;

            if (loadout.Count == 0)
            {
                Add(_pnlSpellBookList, "No spells equipped.", 0, y, 700, 22,
                    new Font("Segoe UI", 9.5f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
                y += 30;
            }
            else
            {
                for (int i = 0; i < loadout.Count; i++)
                    AddLoadoutRow(_pnlSpellBookList, ref y, loadout, i);
            }

            y += 10;
            Add(_pnlSpellBookList, "Unlocked Spells: Equip/Remove while resting",
                0, y, 900, 22, new Font("Segoe UI", 9f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 28;

            foreach (var spell in available)
            {
                bool isEquipped = loadout.Contains(spell);
                AddAvailableSpellRow(_pnlSpellBookList, ref y, spell, isEquipped);
            }

            if (available.Count == 0)
            {
                Add(_pnlSpellBookList, "No spells unlocked yet.", 0, y, 600, 28,
                    new Font("Segoe UI", 10f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }
        }

        private void AddLoadoutRow(Panel parent, ref int y, List<Spell> loadout, int index)
        {
            DebugLogger.Log();
            var spell = loadout[index];
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(1000, 42),
                BackColor = Color.FromArgb(20, 40, 20),
            };

            var lbl = new Label
            {
                Text = $"{index + 1}. {spell.SpellName} (Lv {spell.UnlockLevel})",
                Location = new Point(4, 10),
                Size = new Size(580, 22),
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = UITheme.COL_HP_GREEN,
                BackColor = Color.Transparent,
            };
            row.Controls.Add(lbl);

            var btnUp = UITheme.MakeActionButton("↑", 620, 7, 40, 28,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnUp.Enabled = index > 0;
            btnUp.Click += (s, e) =>
            {
                (loadout[index - 1], loadout[index]) = (loadout[index], loadout[index - 1]);
                _run.Player.EquippedSpells = loadout;
                RefreshSpellBook();
            };
            row.Controls.Add(btnUp);

            var btnDown = UITheme.MakeActionButton("↓", 666, 7, 40, 28,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDown.Enabled = index < loadout.Count - 1;
            btnDown.Click += (s, e) =>
            {
                (loadout[index + 1], loadout[index]) = (loadout[index], loadout[index + 1]);
                _run.Player.EquippedSpells = loadout;
                RefreshSpellBook();
            };
            row.Controls.Add(btnDown);

            var sp = spell;
            bool canRemove = loadout.Count > 2;
            var btnRemove = UITheme.MakeActionButton("Remove", 714, 7, 100, 28,
                canRemove ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnRemove.Enabled = canRemove;
            btnRemove.Click += (s, e) =>
            {
                if (loadout.Count > 2)
                {
                    loadout.Remove(sp);
                    _run.Player.EquippedSpells = loadout;
                    RefreshSpellBook();
                }
            };
            row.Controls.Add(btnRemove);

            parent.Controls.Add(row);
            y += 44;
        }

        private void AddAvailableSpellRow(Panel parent, ref int y, Spell spell, bool isEquipped)
        {
            DebugLogger.Log();
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(1000, 42),
                BackColor = isEquipped ? Color.FromArgb(20, 40, 20) : Color.Transparent,
            };

            string dmg = spell.Damage.HasValue && spell.Damage > 0 ? $"  [{spell.Damage} dmg]" : "";
            string heal = spell.HealAmount.HasValue && spell.HealAmount > 0 ? $"  [+{spell.HealAmount} HP]" : "";
            string cc = !string.IsNullOrEmpty(spell.CrowdControlEffect) ? $"  [{spell.CrowdControlEffect}]" : "";
            string cd = $"  CD:{spell.Cooldown}t";

            var lbl = new Label
            {
                Text = (isEquipped ? "✓ " : "  ") + spell.SpellName + $" (Lv {spell.UnlockLevel})" + dmg + heal + cc + cd,
                Location = new Point(4, 10),
                Size = new Size(700, 22),
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = isEquipped ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT,
                BackColor = Color.Transparent,
            };
            row.Controls.Add(lbl);

            var currentLoadout = _run.Player.EquippedSpells ?? new List<Spell>();
            bool wouldRemove = isEquipped;
            bool canAct = !wouldRemove || currentLoadout.Count > 2;
            var btnToggle = UITheme.MakeActionButton(isEquipped ? "Remove" : "Equip",
                740, 7, 100, 28,
                canAct ? (isEquipped ? UITheme.COL_RED_LIGHT : UITheme.COL_HP_GREEN) : UITheme.COL_TEXT_DIM,
                UITheme.COL_PANEL2);
            btnToggle.Enabled = canAct;

            var sp = spell;
            btnToggle.Click += (s, e) =>
            {
                var loadout = _run.Player.EquippedSpells ?? new List<Spell>();
                if (loadout.Contains(sp))
                {
                    if (loadout.Count > 2)
                        loadout.Remove(sp);
                }
                else if (loadout.Count < 6)
                    loadout.Add(sp);
                _run.Player.EquippedSpells = loadout;
                RefreshSpellBook();
            };
            row.Controls.Add(btnToggle);

            parent.Controls.Add(row);
            y += 44;
        }

        // ── STATS ─────────────────────────────────────────────────────────
        private Panel BuildStatsScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "📊  CHARACTER STATS", 40);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 88), Size = new Size(1100, 1) };
            pnl.Controls.Add(sep);

            _pnlStatsList = new Panel
            {
                Location = new Point(60, 110),
                Size = new Size(980, 550),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlStatsList);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => ShowScreen(_pnlMainMenu);
            footer.Controls.Add(btnDone);

            return pnl;
        }

        private void RefreshStats()
        {
            DebugLogger.Log();
            _pnlStatsList.Controls.Clear();
            if (_run?.Player == null) return;
            var p = _run.Player;
            int y = 0;

            (string label, string value)[] rows =
            {
                ("Class",         p.ClassType),
                ("Level",         p.Level.ToString()),
                ("XP",            (p.MaxLevel > 0 && p.Level >= p.MaxLevel) ? "MAX LEVEL (XP → Gold)" : $"{p.XP} / {p.XPToNextLevel}"),
                ("HP",            $"{p.Hp} / {p.MaxHp}"),
                ("Mana",          $"{p.Mana} / {p.MaxMana}"),
                ("Armor",         p.Armor.ToString()),
                ("Block",         p.Block.ToString()),
                ("Crit Chance",   $"{(int)(p.Crit * 100)}%"),
                ("Crit Effect",   $"{p.CritEffect:F2}x"),
                ("Haste",         p.Haste.ToString("F0")),
                ("Versatility",   $"{(int)(p.Versatility * 100)}%"),
                ("Speed",         p.EffectiveSpeed.ToString("F0")),
                ("Dodge",         $"{(int)(p.Dodge * 100)}%"),
                ("Parry",         $"{(int)(p.Parry * 100)}%"),
                ("Mastery",       p.Mastery.ToString("F2")),
                ("Leech",         p.Leech.ToString("F0")),
                ("Strength",      p.Strength.ToString()),
                ("Intellect",     p.Intellect.ToString()),
                ("Dexterity",     p.Dexterity.ToString()),
                ("Attack Power",  p.AttackPower.ToString()),
                ("Spell Power",   p.SpellPower.ToString()),
                ("Gold",          p.GoldCoins.ToString()),
                ("Talent Points", p.TalenPoints.ToString()),
            };

            foreach (var (label, value) in rows)
            {
                AddStatRow(_pnlStatsList, ref y, label, value);
            }
        }

        private void AddStatRow(Panel parent, ref int y, string label, string value)
        {
            DebugLogger.Log();
            var lbl = new Label
            {
                Text = label,
                Location = new Point(0, y),
                Size = new Size(220, 22),
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            parent.Controls.Add(lbl);
            var val = new Label
            {
                Text = value,
                Location = new Point(230, y),
                Size = new Size(300, 22),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = UITheme.COL_TEXT,
                BackColor = Color.Transparent,
            };
            parent.Controls.Add(val);
            y += 26;
        }

        // ── BOSS INTRO ────────────────────────────────────────────────────
        private Panel BuildBossIntroScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "💀  BOSS BATTLE", 40);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 88), Size = new Size(1100, 1) };
            pnl.Controls.Add(sep);

            _lblBossInfo = UITheme.MakeLabel("", 0, 140, 1100, 120,
                new Font("Segoe UI", 13f), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(_lblBossInfo);

            _btnBossFight = UITheme.MakeActionButton("⚔  Fight Boss", 430, 320, 240, 52,
                UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
            _btnBossFight.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            _btnBossFight.Click += (s, e) => StartBossFight();
            pnl.Controls.Add(_btnBossFight);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => ShowScreen(_pnlMainMenu);
            footer.Controls.Add(btnDone);

            return pnl;
        }

        private void ShowBossIntro()
        {
            DebugLogger.Log();
            if (_run == null) return;

            bool isFinal = _run.WorldBossesDefeated >= 3;

            if (isFinal)
            {
                int req = BossRegistry.GetLevelRequirement(BiomeType.Forest, 0);
                _lblBossInfo.Text = $"THE FINAL BOSS\n\n\"The Void Sovereign\"\n\nLevel Requirement: {req}   Your Level: {_run.Player.Level}";
                _btnBossFight.Enabled = _run.Player.Level >= req;
                _btnBossFight.ForeColor = _run.Player.Level >= req ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM;
            }
            else
            {
                var biome = _run.CurrentBiome;
                int tier = _run.WorldBossesDefeated + 1;
                int req = BossRegistry.GetLevelRequirement(biome.Type, tier);
                string bossNames = string.Join(" / ", biome.BossPool);

                _lblBossInfo.Text = $"Biome: {biome.Name}  |  World Boss {tier} of 3\n\n" +
                                    $"Boss: {bossNames}  (one chosen at random)\n\n" +
                                    $"Level Requirement: {req}   Your Level: {_run.Player.Level}";
                _btnBossFight.Enabled = _run.Player.Level >= req;
                _btnBossFight.ForeColor = _run.Player.Level >= req ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM;
            }

            ShowScreen(_pnlBossIntro);
        }

        private void StartBossFight()
        {
            DebugLogger.Log();
            if (_run == null) return;

            bool isFinal = _run.WorldBossesDefeated >= 3;
            Enemy boss = isFinal
                ? BossRegistry.GetFinalBoss()
                : BossRegistry.GetBoss(_run.CurrentBiome.Type, _run.WorldBossesDefeated + 1);

            var combatForm = new CombatForm();
            combatForm.LoadSpellsForCombat(_allSpells);
            combatForm.BeginCombat(_run.Player, boss);
            combatForm.ShowDialog(this);

            var res = combatForm.LastCombatResult;
            if (res == null) return;

            if (res.Victory)
            {
                var loot = isFinal
                    ? LootTable.GenerateFinalBossLoot(_run.Player.Level, _rng)
                    : LootTable.GenerateBossLoot(_run.Player.Level, _run.WorldBossesDefeated + 1, _rng);
                _run.Player.GainXP(loot.XPGained);
                _run.Player.GoldCoins += loot.GoldGained;
                foreach (var item in loot.DroppedItems)
                    InventoryHelper.TryAddItem(_run.Player, item);

                if (isFinal)
                {
                    _run.FinalBossDefeated = true;
                    _lastUnlockedClass = GameRun.UnlockNextClassFromLockedPool();
                    ShowRunEnd(true);
                }
                else
                {
                    _run.WorldBossesDefeated++;
                    if (_run.CurrentBiomeIndex < 2) _run.CurrentBiomeIndex++;
                    ShowPostCombat(boss, loot);
                }
            }
            else
            {
                ShowRunEnd(false);
            }
        }

        // ── RUN END ───────────────────────────────────────────────────────
        private Panel BuildRunEndScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();

            _lblRunEndSummary = UITheme.MakeLabel("", 0, 80, 1100, 500,
                new Font("Segoe UI", 12f), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(_lblRunEndSummary);

            var btnNewRun = UITheme.MakeActionButton("⚔  Start a New Run", 430, 620, 240, 52,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnNewRun.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            btnNewRun.Anchor = AnchorStyles.Bottom;
            btnNewRun.Click += (s, e) =>
            {
                _run = null;
                _lastUnlockedClass = null;
                InitClassSelectScreen(); // re-roll the class choices
                ShowScreen(_pnlClassSelect);
            };
            pnl.Controls.Add(btnNewRun);
            // Footer bar at the bottom (always visible)
            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 70,
                BackColor = Color.Transparent,
            };
            pnl.Controls.Add(footer);

            // "Done" button in the footer (matches your other screens)
            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);

            btnDone.Click += (s, e) =>
            {
                // Go back to class select (new run flow)
                _run = null;
                _lastUnlockedClass = null;
                InitClassSelectScreen();
                ShowScreen(_pnlClassSelect);
            };

            footer.Controls.Add(btnDone);
            footer.BringToFront();
            return pnl;
        }

        private void ShowRunEnd(bool victory)
        {
            DebugLogger.Log();
            if (_run == null) return;
            var p = _run.Player;

            string header = victory ? "🏆  RUN COMPLETE!" : "☠  YOU HAVE FALLEN";
            Color hdrColor = victory ? UITheme.COL_GOLD : UITheme.COL_RED_LIGHT;

            _lblRunEndSummary.Text =
                header + "\n\n" +
                $"Class:   {p.ClassType}\n" +
                $"Level:   {p.Level}\n" +
                $"Kills:   {_run.TotalKills}\n" +
                $"Biomes cleared:  {_run.WorldBossesDefeated} / 3\n" +
                $"Gold earned:   {p.GoldCoins}\n\n" +
                (victory
                    ? (_lastUnlockedClass != null
                        ? $"The Void Sovereign has been defeated. New class unlocked: {_lastUnlockedClass}!"
                        : "The Void Sovereign has been defeated. All available classes are already unlocked.")
                    : "Better luck next run.");
            _lblRunEndSummary.ForeColor = hdrColor;

            ShowScreen(_pnlRunEnd);
        }

        // ══════════════════════════════════════════════════════════════════
        //  SHARED UI HELPERS
        // ══════════════════════════════════════════════════════════════════
        private Panel MakeScreenPanel()
        {
            DebugLogger.Log();
            return new Panel
            {
                BackColor = UITheme.COL_BG,
                Visible = false,
            };
        }

        private void AddTitle(Panel parent, string text, int y)
        {
            DebugLogger.Log();
            var lbl = UITheme.MakeLabel(text, 0, y, 1100, 36,
                new Font("Segoe UI", 16f, FontStyle.Bold), UITheme.COL_GOLD, ContentAlignment.MiddleCenter);
            parent.Controls.Add(lbl);
        }

        private void Add(Panel parent, string text, int x, int y, int w, int h,
            Font font, Color color)
        {
            DebugLogger.Log();
            parent.Controls.Add(new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = font,
                ForeColor = color,
                BackColor = Color.Transparent,
            });
        }
    }
}

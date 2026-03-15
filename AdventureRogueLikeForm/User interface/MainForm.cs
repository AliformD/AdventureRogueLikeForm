using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The single persistent game window.  All "screens" are Panels managed here;
    /// only one is visible at a time.  Combat is delegated to Form1 shown as a dialog.
    /// </summary>
    public class MainForm : Form
    {
        // ── Active run state ───────────────────────────────────────────────
        private GameRun _run = null!;
        private List<Spell> _allSpells = new();
        private ProfileStateDto _profile = new ProfileStateDto();
        private readonly Random _rng = new();

        // ── Screen panels ──────────────────────────────────────────────────
        private Panel _pnlClassSelect = null!;
        private Panel _pnlTitleMenu = null!;
        private Panel _pnlLoadSaves = null!;
        private Panel _pnlSettings = null!;
        private Panel _pnlMainMenu = null!;
        private Panel _pnlPostCombat = null!;
        private Panel _pnlRest = null!;
        private Panel _pnlInventory = null!;
        private Panel _pnlSpellBook = null!;
        private Panel _pnlStats = null!;
        private Panel _pnlBossIntro = null!;
        private Panel _pnlRunEnd = null!;

        // Reusable labels updated each time a screen is shown
        private Label _lblMMBiome = null!, _lblMMPlayer = null!, _lblMMKills = null!;
        private Button _btnMMRest = null!;
        private Panel _pnlPostCombatContent = null!;
        private Panel _inventoryReturnScreen = null!;
        private Panel _pnlInventoryList = null!;
        private Panel _pnlItemDetail = null!;
        private Panel _pnlSpellBookList = null!;
        private Panel _pnlStatsList = null!;
        private Panel _sepInventory = null!;
        private Panel _sepStats = null!;
        private Label _lblBossInfo = null!;
        private Button _btnBossFight = null!;
        private Label _lblRunEndSummary = null!;
        private Button _btnDevModeToggle = null!;
        private string? _lastUnlockedClass;
        private readonly ToolTip _itemTooltip = new ToolTip { ShowAlways = true, AutoPopDelay = 8000, InitialDelay = 300, ReshowDelay = 100 };
       
        // SpellBook layout constants
        private const int SpellBookListX = 40;
        private const int SpellBookListY = 130;
        private const int SpellBookListW = 1800;
        private const int SpellBookListH = 800;

        private const int SpellBookHeaderW = 1000;
        private const int SpellBookHeaderH = 36;
        private const int SpellBookSectionGap = 16;

        private const int SpellBookRowH = 60;
        private const int SpellBookRowGap = 8;
        private const int SpellBookRowStep = SpellBookRowH + SpellBookRowGap;

        private const int SpellBookTextX = 8;
        private const int SpellBookLabelY = 18;

        private const int SpellBookLoadoutRowW = 1500;
        private const int SpellBookAvailableRowW = 1500;
        private const int SpellBookLoadoutLabelW = 1000;
        private const int SpellBookAvailableLabelW = 1180;

       
        
        private const int SpellBookActionBtnW = 150;
        private const int SpellBookActionBtnH = 44;
        private const int SpellBookBtnGap = 9;
        private const int SpellBookBtnY = 7;// unrelated to gap, coincides with gap value
        private const int SpellBookRowButtonX = 1200;
        private const int SpellBookArrowBtnW = 60;
        private const int SpellBookArrowBtnH = 42;

        private const float SpellBookHeaderFontSize = 16f;
        private const float SpellBookRowFontSize = 13f;
        private const float SpellBookEmptyFontSize = 12f;



        // Developer UI helpers: safe to remove when no longer needed.
        private bool _debugModeEnabled;

        private int ScreenWidth = 1920; private int ScreenHeight = 1080;
        private int _activeSaveSlot = 1;
        private string SaveFilePath => GetSavePath(_activeSaveSlot);

        // ──────────────────────────────────────────────────────────────────
        public MainForm()
        {
            DebugLogger.Log();
            Text = "Adventure Rogue-Like";
            Size = new Size(ScreenWidth, ScreenHeight);
            // OG size was 1440,1080 
            MinimumSize = new Size(1536,864);
            BackColor = UITheme.COL_BG;
            ForeColor = UITheme.COL_TEXT;
            Font = new Font("Segoe UI", 11f);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            KeyPreview = true;
            KeyDown += MainForm_KeyDown;

            LoadGameData();
            BuildAllScreens();
            ShowScreen(_pnlTitleMenu);

            Resize += (s, e) =>
            {
                int w = ClientSize.Width;
                int h = ClientSize.Height;
                const int detailW = 340;
                const int margin = 20;

                if (_pnlStatsList != null)
                {
                    _pnlStatsList.Width  = w - 120;
                    _pnlStatsList.Height = h - 180;
                }
                if (_sepStats != null)
                    _sepStats.Width = w;

                if (_pnlInventoryList != null)
                {
                    _pnlInventoryList.Width  = w - detailW - margin * 3;
                    _pnlInventoryList.Height = h - 170;
                }
                if (_pnlItemDetail != null)
                {
                    _pnlItemDetail.Left   = w - detailW - margin;
                    _pnlItemDetail.Height = h - 170;
                }
                if (_sepInventory != null)
                    _sepInventory.Width = w;

                // Refresh visible screens to recalculate layouts based on new sizes
                if (_pnlInventory.Visible && _run != null)
                    RefreshInventory();
                else if (_pnlPostCombat.Visible && _pnlPostCombatContent != null && _pnlPostCombatContent.Controls.Count > 0)
                {
                    // Re-populate post-combat if it's showing (triggers re-layout with new widths)
                    var firstControl = _pnlPostCombatContent.Controls[0];
                    if (firstControl is Label lbl && lbl.Text.Contains("defeated"))
                    {
                        // If we can detect it's a post-combat display, refresh it
                        // This is a simplification - a better approach would be to store the last enemy/loot
                    }
                }
            };
        }

        private string GetSavePath(int slot)
        {
            DebugLogger.Log();
            slot = Math.Clamp(slot, 1, 3);
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Saves", $"save_slot_{slot}.arlsave.json");
        }

        private bool HasAnySaveFile()
        {
            DebugLogger.Log();
            for (int i = 1; i <= 3; i++)
                if (File.Exists(GetSavePath(i))) return true;
            return false;
        }

        private int FirstEmptySaveSlotOrDefault()
        {
            DebugLogger.Log();
            for (int i = 1; i <= 3; i++)
                if (!File.Exists(GetSavePath(i))) return i;
            return 1;
        }

        private Panel BuildTitleMenuScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();

            AddTitle(pnl, "⚔  ADVENTURE ROGUE-LIKE", 70);

            var lblSub = UITheme.MakeLabel(
                "Choose an option to begin.",
                0, 170, ScreenWidth, 40,
                new Font("Segoe UI", 16f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(lblSub);

            var btnPlay = UITheme.MakeActionButton("▶  Play", 760, 280, 400, 70,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnPlay.Click += (s, e) =>
            {
                _activeSaveSlot = FirstEmptySaveSlotOrDefault();
                _profile = SaveSystem.LoadFromFile(GetSavePath(_activeSaveSlot), _allSpells).Profile;
                InitClassSelectScreen();
                ShowScreen(_pnlClassSelect);
            };
            pnl.Controls.Add(btnPlay);

            var btnLoad = UITheme.MakeActionButton("📂  Load Save", 760, 380, 400, 70,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnLoad.Click += (s, e) =>
            {
                if (!HasAnySaveFile())
                {
                    MessageBox.Show("No save files found. Start a new run with Play.", "Load Save",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                RefreshLoadSaveButtons();
                ShowScreen(_pnlLoadSaves);
            };
            pnl.Controls.Add(btnLoad);

            var btnSettings = UITheme.MakeActionButton("⚙  Settings", 760, 480, 400, 70,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnSettings.Click += (s, e) => ShowScreen(_pnlSettings);
            pnl.Controls.Add(btnSettings);

            var btnExit = UITheme.MakeActionButton("✖  Exit", 760, 580, 400, 70,
                UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
            btnExit.Click += (s, e) => Close();
            pnl.Controls.Add(btnExit);

            return pnl;
        }

        private readonly List<Button> _btnLoadSlots = new List<Button>();

        private Panel BuildLoadSavesScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "📂  LOAD SAVE", 50);

            _btnLoadSlots.Clear();
            for (int i = 1; i <= 3; i++)
            {
                int slot = i;
                var btn = UITheme.MakeActionButton($"Slot {slot}", 660, 210 + ((i - 1) * 110), 600, 80,
                    UITheme.COL_GOLD, UITheme.COL_PANEL2);
                btn.Click += (s, e) => LoadFromSlot(slot);
                _btnLoadSlots.Add(btn);
                pnl.Controls.Add(btn);
            }

            var btnBack = UITheme.MakeActionButton("← Back", 40, 30, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnBack.Click += (s, e) => ShowScreen(_pnlTitleMenu);
            pnl.Controls.Add(btnBack);

            return pnl;
        }

        private Panel BuildSettingsScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "⚙  SETTINGS", 50);

            var lbl = UITheme.MakeLabel(
                "Settings are coming soon.",
                0, 250, ScreenWidth, 50,
                new Font("Segoe UI", 18f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(lbl);

            var btnBack = UITheme.MakeActionButton("← Back", 40, 30, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnBack.Click += (s, e) => ShowScreen(_pnlTitleMenu);
            pnl.Controls.Add(btnBack);

            return pnl;
        }

        private void RefreshLoadSaveButtons()
        {
            DebugLogger.Log();
            for (int i = 1; i <= 3; i++)
            {
                if (i - 1 >= _btnLoadSlots.Count) break;
                string path = GetSavePath(i);
                bool exists = File.Exists(path);
                string stamp = exists ? File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm") : "Empty";
                _btnLoadSlots[i - 1].Text = exists
                    ? $"Slot {i}  •  {stamp}"
                    : $"Slot {i}  •  Empty";
                _btnLoadSlots[i - 1].ForeColor = exists ? UITheme.COL_GOLD : UITheme.COL_TEXT_DIM;
            }
        }

        private void LoadFromSlot(int slot)
        {
            DebugLogger.Log();
            string path = GetSavePath(slot);
            if (!File.Exists(path))
            {
                MessageBox.Show($"Save slot {slot} is empty.", "Load Save",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                _activeSaveSlot = slot;
                var loaded = SaveSystem.LoadFromFile(path, _allSpells);
                _profile = loaded.Profile;

                if (loaded.Run == null)
                {
                    MessageBox.Show($"Slot {slot} does not contain an active run.", "Load Save",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                _run = loaded.Run;
                RefreshMainMenu();
                ShowScreen(_pnlMainMenu);
                ShowEventMessage($"📂 Loaded Save Slot {slot}.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load slot {slot}.\n\n{ex.Message}", "Load Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  GAME DATA
        // ══════════════════════════════════════════════════════════════════
        private void LoadGameData()
        {
            DebugLogger.Log();

            // Class definitions must load first — CreatePlayerForClass() and ClassDescription() depend on them.
            try
            {
                string classPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "ClassDefinitions.json");
                ClassDefinitionLoader.LoadFromJson(classPath);
            }
            catch { /* ClassDefinitionLoader returns empty list internally; hardcoded fallback will apply */ }

            try
            {
                string spellPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "spells.json");
                _allSpells = SpellLoader.LoadSpellsFromJsonFile(spellPath);
            }
            catch { _allSpells = new List<Spell>(); }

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
            _pnlTitleMenu = BuildTitleMenuScreen();
            _pnlLoadSaves = BuildLoadSavesScreen();
            _pnlSettings = BuildSettingsScreen();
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
                _pnlTitleMenu, _pnlLoadSaves, _pnlSettings,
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
        private Button _btnClassA = null!, _btnClassB = null!;
        private string _classChoiceA = null!, _classChoiceB = null!;

        private Panel BuildClassSelectScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();

            AddTitle(pnl, "⚔  CHOOSE YOUR CLASS", 15  );

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 100), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(sep);

            var lblSub = UITheme.MakeLabel(
                "Two classes have been revealed. Choose wisely — your choice is permanent.",
                (ScreenWidth-1600), 125, 1250, 40, new Font("Segoe UI", 18f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(lblSub);

            _btnClassA = MakeClassButton(pnl, 180-5, 250, 700, 600, "???", "");
            _btnClassB = MakeClassButton(pnl, 800+180+5, 250, 700, 600, "???", "");

            _btnClassA.Click += (s, e) => OnClassSelected(_classChoiceA);
            _btnClassB.Click += (s, e) => OnClassSelected(_classChoiceB);

            return pnl;
        }

        /// <summary>Call each time the class selection screen is displayed to re-roll the choices.</summary>
        /// 
        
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
                Font = new Font("Segoe UI", 24f, FontStyle.Bold),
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

            _lblMMBiome = UITheme.MakeLabel("Biome: —", 40, 130, 700, 35,
                new Font("Segoe UI", 12f), UITheme.COL_GOLD, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMBiome);

            _lblMMPlayer = UITheme.MakeLabel("— select class —", 40, 170, 600, 45,
                new Font("Segoe UI", 12f), UITheme.COL_GOLD, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMPlayer);

            _lblMMKills = UITheme.MakeLabel("Kills this camp: 0/3", 820, 180, 800, 60,
                new Font("Segoe UI", 18f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMKills);

            _btnDevModeToggle = UITheme.MakeActionButton("Dev Mode: OFF", ScreenWidth - 220, 130, 180, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            _btnDevModeToggle.Click += (s, e) => ToggleDevMode();
            pnl.Controls.Add(_btnDevModeToggle);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(sep);

            // Big action buttons
            int btnY = 250, gap = 25, btnW = ((ScreenWidth - (gap *4)) / 3) , btnH = 250; 
            int totalW = ScreenWidth + (4 * gap);
            int startX = gap;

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

            // Second row: Stats and Inventory (accessible without rest requirement)
            int btn2Y = btnY + btnH + gap;
            int btn2H = 120;
            int startX2 = (ScreenWidth - 2 * btnW - gap) / 2;

            var btnStats = MakeBigButton("📊  Stats",
                "View your character stats.", startX2, btn2Y, btnW, btn2H,
                UITheme.COL_MANA_BLUE, UITheme.COL_PANEL2);
            btnStats.Click += (s, e) => { RefreshStats(); ShowScreen(_pnlStats); };
            pnl.Controls.Add(btnStats);

            var btnInventory = MakeBigButton("🎒  Inventory",
                "Manage gear and equipment.", startX2 + btnW + gap, btn2Y, btnW, btn2H,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnInventory.Click += (s, e) => { _inventoryReturnScreen = _pnlMainMenu; RefreshInventory(); ShowScreen(_pnlInventory); };
            pnl.Controls.Add(btnInventory);

            var btnSave = UITheme.MakeActionButton("💾 Save Run", 40, 80, 180, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnSave.Click += (s, e) => SaveCurrentGame();
            pnl.Controls.Add(btnSave);

            var btnLoad = UITheme.MakeActionButton("📂 Load Slot", 230, 80, 180, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnLoad.Click += (s, e) =>
            {
                RefreshLoadSaveButtons();
                ShowScreen(_pnlLoadSaves);
            };
            pnl.Controls.Add(btnLoad);

            // Inline message label (for non-combat adventure results)
            int eventY = btn2Y + btn2H + gap;
            int eventW = ScreenWidth - 200;
            int eventX = (ScreenWidth - eventW) / 2;
            var lblEvent = UITheme.MakeLabel("", eventX, eventY, eventW, 120,
                new Font("Segoe UI", 16f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.MiddleCenter);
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

            if (_btnDevModeToggle != null)
            {
                _btnDevModeToggle.Text = _debugModeEnabled ? "Dev Mode: ON" : "Dev Mode: OFF";
                _btnDevModeToggle.ForeColor = _debugModeEnabled ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT_DIM;
            }
        }

        private void SaveCurrentGame()
        {
            DebugLogger.Log();
            if (_run == null)
            {
                MessageBox.Show("No active run to save.", "Save Game",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                SaveSystem.SaveToFile(SaveFilePath, _run, _allSpells, _profile);
                ShowEventMessage($"💾 Saved to Slot {_activeSaveSlot}: {SaveFilePath}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save game.\n\n{ex.Message}", "Save Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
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
                var loot = LootTable.GenerateLoot(enemy, _run.Player.Level, isElite, _rng, _run.Player);
                int levelBefore = _run.Player.Level;
                _run.Player.GainXP(loot.XPGained);
                int levelAfter = _run.Player.Level;
                _run.Player.GoldCoins += loot.GoldGained;
                foreach (var item in loot.DroppedItems)
                    InventoryHelper.TryAddItem(_run.Player, item);

                ShowPostCombat(enemy, loot, levelBefore, levelAfter);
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
            AddTitle(pnl, "⚔  VICTORY!", 20);

            _pnlPostCombatContent = new Panel
            {
                Location = new Point(100, 120),
                Size = new Size(1300, 600),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlPostCombatContent);

            var btnContinue = UITheme.MakeActionButton("Continue →", 900, 540, 200, 60,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            
            btnContinue.Click += (s, e) => { RefreshMainMenu(); ShowScreen(_pnlMainMenu); };
            pnl.Controls.Add(btnContinue);
            btnContinue.Dock = DockStyle.Bottom; 

            return pnl;
        }

        private void ShowPostCombat(Enemy enemy, LootResult loot, int levelBefore, int levelAfter)
        {
            DebugLogger.Log();
            _pnlPostCombatContent.Controls.Clear();
            if (_pnlPostCombatContent == null) return;

            int y = 0;
            int panelWidth = _pnlPostCombatContent.Width > 0 ? _pnlPostCombatContent.Width - 20 : 1920;

            Add(_pnlPostCombatContent, $"{enemy.Name} has been defeated!", 0, y, panelWidth, 40,
                new Font("Segoe UI", 18f, FontStyle.Bold), UITheme.COL_GOLD_LIGHT);
            y += 48;

            Add(_pnlPostCombatContent, $"XP gained:  +{loot.XPGained}", 0, y, panelWidth, 40,
                new Font("Segoe UI", 16f), UITheme.COL_HP_GREEN);
            y += 48;

            Add(_pnlPostCombatContent, $"Gold gained:  +{loot.GoldGained}", 0, y, panelWidth, 40,
                new Font("Segoe UI", 16f), UITheme.COL_GOLD);
            y += 48;

            bool _atCap = _run.Player.MaxLevel > 0 && _run.Player.Level >= _run.Player.MaxLevel;
            string _xpStr = _atCap ? "MAX LEVEL" : $"{_run.Player.XP}/{_run.Player.XPToNextLevel} XP";
            Add(_pnlPostCombatContent, $"Level: {_run.Player.Level}  ({_xpStr})", 0, y, panelWidth, 40,
                new Font("Segoe UI", 16f), UITheme.COL_TEXT_DIM);
            y += 48;

            // ── LEVEL UP CELEBRATION ─────────────────────────────────────
            if (levelAfter > levelBefore)
            {
                int levelsGained = levelAfter - levelBefore;
                y += 8;
                Add(_pnlPostCombatContent,
                    levelsGained == 1
                        ? $"🎉  LEVEL UP!  You are now Level {levelAfter}!"
                        : $"🎉  LEVEL UP x{levelsGained}!  You are now Level {levelAfter}!",
                    0, y, panelWidth, 48,
                    new Font("Segoe UI", 20f, FontStyle.Bold), UITheme.COL_GOLD);
                y += 56;

                // Talent point notification
                Add(_pnlPostCombatContent,
                    levelsGained == 1 ? "+1 Talent Point" : $"+{levelsGained} Talent Points",
                    20, y, panelWidth - 20, 32,
                    new Font("Segoe UI", 14f, FontStyle.Bold), UITheme.COL_GOLD_LIGHT);
                y += 36;

                // Stat gains from growth template
                var gt = _run.Player.GrowthTemplate;
                if (gt != null)
                {
                    Add(_pnlPostCombatContent, "Stat gains per level:", 20, y, panelWidth - 20, 32,
                        new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT);
                    y += 32;

                    var statGains = new System.Collections.Generic.List<string>();
                    if (gt.Hp > 0)          statGains.Add($"+{gt.Hp * levelsGained} HP");
                    if (gt.Mana > 0)        statGains.Add($"+{gt.Mana * levelsGained} Mana");
                    if (gt.Armor > 0)       statGains.Add($"+{gt.Armor * levelsGained} Armor");
                    if (gt.Strength > 0)    statGains.Add($"+{gt.Strength * levelsGained} Strength");
                    if (gt.Intellect > 0)   statGains.Add($"+{gt.Intellect * levelsGained} Intellect");
                    if (gt.Dexterity > 0)   statGains.Add($"+{gt.Dexterity * levelsGained} Dexterity");
                    if (gt.Block > 0)       statGains.Add($"+{gt.Block * levelsGained} Block");
                    if (gt.Haste > 0)       statGains.Add($"+{gt.Haste * levelsGained} Haste");
                    if (gt.Dodge > 0)       statGains.Add($"+{(gt.Dodge * levelsGained * 0.1f):0.#}% Dodge");
                    if (gt.Crit > 0)        statGains.Add($"+{(gt.Crit * levelsGained * 0.1f):0.#}% Crit");
                    if (gt.Versatility > 0) statGains.Add($"+{(gt.Versatility * levelsGained * 0.1f):0.#}% Versatility");
                    if (gt.Mastery > 0)     statGains.Add($"+{(gt.Mastery * levelsGained * 0.1f):0.#}% Mastery");

                    string statsLine = string.Join("   ", statGains);
                    Add(_pnlPostCombatContent, statsLine, 40, y, panelWidth - 40, 32,
                        new Font("Segoe UI", 12f), UITheme.COL_HP_GREEN);
                    y += 36;
                }

                // Newly unlocked spells
                if (_allSpells != null)
                {
                    var newSpells = _allSpells
                        .Where(s => s.SpellClass == _run.Player.ClassType
                                 && s.UnlockLevel > levelBefore
                                 && s.UnlockLevel <= levelAfter)
                        .OrderBy(s => s.UnlockLevel)
                        .ThenBy(s => s.SpellName)
                        .ToList();

                    if (newSpells.Count > 0)
                    {
                        Add(_pnlPostCombatContent, "New spells unlocked:", 20, y, panelWidth - 20, 32,
                            new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT);
                        y += 32;

                        foreach (var spell in newSpells)
                        {
                            Add(_pnlPostCombatContent,
                                $"✨  NEW SPELL: {spell.SpellName}  (Lv {spell.UnlockLevel})",
                                40, y, panelWidth - 40, 32,
                                new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_MANA_BLUE);
                            y += 36;
                        }
                    }
                }
                y += 8;
            }

            if (loot.HasItems)
            {
                Add(_pnlPostCombatContent, "Items dropped:", 0, y, panelWidth, 40,
                    new Font("Segoe UI", 16f, FontStyle.Bold), UITheme.COL_TEXT);
                y += 48;
                foreach (var item in loot.DroppedItems)
                {
                    var lbl = new Label
                    {
                        Text      = $"  ·  {item.ItemName}  [{item.Rarity}]  ({item.Slot})  Lv{item.LevelRequired}",
                        Location  = new Point(0, y),
                        Size      = new Size(panelWidth, 40),
                        Font      = new Font("Segoe UI", 16f),
                        ForeColor = UITheme.RarityColor(item.Rarity),
                        BackColor = Color.Transparent,
                        Cursor    = Cursors.Default,
                        AutoSize  = false,
                        TextAlign = ContentAlignment.MiddleLeft,
                    };
                    string tipText = BuildItemTooltipText(item);
                    lbl.MouseEnter += (s, e) => _itemTooltip.Show(tipText, lbl, 0, lbl.Height);
                    lbl.MouseLeave += (s, e) => _itemTooltip.Hide(lbl);
                    _pnlPostCombatContent.Controls.Add(lbl);
                    y += 48;
                }
            }
            else
            {
                Add(_pnlPostCombatContent, "No items dropped.", 0, y, panelWidth, 40,
                    new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }

            ShowScreen(_pnlPostCombat);
        }

        // ── REST ──────────────────────────────────────────────────────────
        private Panel BuildRestScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "🏕  MAKE CAMP", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(sep);

            int btnY = 300, btnW = 340, btnH = 100, gap = 20, startX = 20;
            string[] labels = { "✨  Spells", "🏪  Shop (soon)", "⚒  Craft (soon)" };
            Action[] handlers =
            {
                () => { RefreshSpellBook(); ShowScreen(_pnlSpellBook); },
                () => ShowEventMsg(pnl, "Shop coming in a future update."),
                () => ShowEventMsg(pnl, "Crafting coming in a future update."),
            };
            Color[] colors = { UITheme.COL_GOLD, UITheme.COL_TEXT_DIM, UITheme.COL_TEXT_DIM };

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

        private void ToggleDevMode()
        {
            DebugLogger.Log();
            _debugModeEnabled = !_debugModeEnabled;
            RefreshMainMenu();
        }

        private void MainForm_KeyDown(object? sender, KeyEventArgs e)
        {
            DebugLogger.Log();

            // Spacebar: advance from victory screen (no debug mode required)
            if (e.KeyCode == Keys.Space && _run != null
                && _pnlPostCombat != null && _pnlPostCombat.Visible)
            {
                RefreshMainMenu();
                ShowScreen(_pnlMainMenu);
                e.Handled = true;
                return;
            }

            if (!_debugModeEnabled || _run == null) return;

            switch (e.KeyCode)
            {
                case Keys.F1:
                    RefreshMainMenu();
                    ShowScreen(_pnlMainMenu);
                    e.Handled = true;
                    break;
                case Keys.F2:
                    ShowScreen(_pnlRest);
                    e.Handled = true;
                    break;
                case Keys.F3:
                    RefreshSpellBook();
                    ShowScreen(_pnlSpellBook);
                    e.Handled = true;
                    break;
                case Keys.F4:
                    RefreshInventory();
                    ShowScreen(_pnlInventory);
                    e.Handled = true;
                    break;
                case Keys.F5:
                    RefreshStats();
                    ShowScreen(_pnlStats);
                    e.Handled = true;
                    break;
                case Keys.F8:
                    _run.KillCounter = 3;
                    RefreshMainMenu();
                    ShowScreen(_pnlMainMenu);
                    e.Handled = true;
                   
                    break;
            }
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
            AddTitle(pnl, "🎒  INVENTORY", 20);

            _sepInventory = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(_sepInventory);

            const int detailW = 700;
            const int margin  = 20;
            int listW = ScreenWidth - detailW - margin ;

            _pnlInventoryList = new Panel
            {
                Location   = new Point(margin, 150),
                Size       = new Size(listW, 700),
                BackColor  = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlInventoryList);

            // Right-side item detail panel
            _pnlItemDetail = new Panel
            {
                Location  = new Point(ScreenWidth - detailW - margin, 150),
                Size      = new Size(detailW, 560),
                BackColor = UITheme.COL_PANEL2,
            };
            var placeholder = UITheme.MakeLabel(
                "Click an item\nto view details",
                0, 20, detailW, 120,
                new Font("Segoe UI", 14f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM,
                ContentAlignment.TopCenter);
            _pnlItemDetail.Controls.Add(placeholder);
            pnl.Controls.Add(_pnlItemDetail);          
            //_pnlItemDetail.Dock = DockStyle.Right;

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => ShowScreen(_inventoryReturnScreen ?? _pnlRest);
            footer.Controls.Add(btnDone);

            return pnl;
        }

        private void RefreshInventory()
        {
            DebugLogger.Log();
            _pnlInventoryList.Controls.Clear();
            if (_run == null) return;

            int y = 0;
            int bagCount = _run.Player.Bag.OfType<GearItem>().Count();
            int bagMax   = _run.Player.InventorySize;

            // Slot counter
            Add(_pnlInventoryList, $"Bag: {bagCount} / {bagMax} slots", 0, y, 400, 40,
                new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 55;

            // Equipped gear
            if (_run.Player.EquippedGear?.Count > 0)
            {
                Add(_pnlInventoryList, "EQUIPPED", 0, y, 400, 30,
                    new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
                y += 28;
                foreach (var g in _run.Player.EquippedGear
                    .OrderBy(g => g.LevelRequired)
                    .ThenBy(g => g.Slot)
                    .ThenByDescending(g => g.RarityTier)
                    .ThenBy(g => g.ItemName))
                {
                    AddItemRow(_pnlInventoryList, ref y, g, equipped: true);
                }
                y += 28;
            }

            // Bag items
            var gearInBag = _run.Player.Bag.OfType<GearItem>()
                .OrderBy(g => g.LevelRequired)
                .ThenBy(g => g.Slot)
                .ThenByDescending(g => g.RarityTier)
                .ThenBy(g => g.ItemName)
                .ToList();
            if (gearInBag.Count > 0)
            {
                Add(_pnlInventoryList, "BAG", 0, y, 400, 24,
                    new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
                y += 28;
                foreach (var g in gearInBag)
                {
                    AddItemRow(_pnlInventoryList, ref y, g, equipped: false);
                }
            }

            if (bagCount == 0 && (_run.Player.EquippedGear == null || _run.Player.EquippedGear.Count == 0))
            {
                Add(_pnlInventoryList, "No items in inventory.", 0, y, 600, 30,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }
        }

        private void AddItemRow(Panel parent, ref int y, GearItem item, bool equipped)
        {
            DebugLogger.Log();
            int rowWidth = parent.Width > 0 ? parent.Width - 4 : 700;

            var row = new Panel
            {
                Location  = new Point(0, y),
                Size      = new Size(rowWidth, 50),
                BackColor = Color.Transparent,
            };

            // Calculate proportional widths
            int nameWidth = (int)(rowWidth * 0.40);      // 40% for item name
            int slotWidth = (int)(rowWidth * 0.26);      // 26% for slot info
            int btnWidth  = (int)(rowWidth * 0.15);      // 15% for each button
            int btnEquipX = (int)(rowWidth * 0.68);      // Start at 68%
            int btnDelX   = (int)(rowWidth * 0.84);      // Start at 84%

            var name = new Label
            {
                Text       = (equipped ? "[E] " : "     ") + item.ItemName,
                Location   = new Point(0, 6),
                Size       = new Size(nameWidth, 40),
                Font       = new Font("Segoe UI", 14f),
                ForeColor  = UITheme.RarityColor(item.Rarity),
                BackColor  = Color.Transparent,
                Cursor     = Cursors.Hand,
                AutoSize   = false,
                TextAlign  = ContentAlignment.MiddleLeft,
            };
            // Click shows detail panel
            name.Click += (s, e) => ShowItemDetail(item);
            row.Controls.Add(name);

            var slot = new Label
            {
                Text       = $"{item.Slot} · Lv{item.LevelRequired}",
                Location   = new Point(nameWidth + 5, 8),
                Size       = new Size(slotWidth, 40),
                Font       = new Font("Segoe UI", 14f),
                ForeColor  = UITheme.COL_TEXT_DIM,
                BackColor  = Color.Transparent,
                AutoSize   = false,
                TextAlign  = ContentAlignment.MiddleLeft,
            };
            row.Controls.Add(slot);

            // Hover tooltip with stats – use Show() overload to avoid AutoScroll coordinate bug
            string tipText = BuildItemTooltipText(item);
            name.MouseEnter += (s, e) => _itemTooltip.Show(tipText, name, 0, name.Height);
            name.MouseLeave += (s, e) => _itemTooltip.Hide(name);
            slot.MouseEnter += (s, e) => _itemTooltip.Show(tipText, slot, 0, slot.Height);
            slot.MouseLeave += (s, e) => _itemTooltip.Hide(slot);

            string btnLabel = equipped ? "Unequip" : (item.CanEquip(_run.Player) ? "Equip" : "Can't equip");
            var btnAct = UITheme.MakeActionButton(btnLabel, btnEquipX, 4, btnWidth, 40,
                equipped ? UITheme.COL_TEXT_DIM : UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnAct.Enabled = item.CanEquip(_run.Player) || equipped;
            btnAct.Click += (s, e) =>
            {
                if (equipped) InventoryHelper.UnequipGearItem(_run.Player, item);
                else InventoryHelper.EquipGearItem(_run.Player, item);
                RefreshInventory();
            };
            row.Controls.Add(btnAct);

            // Delete button — only for bag items (not currently equipped)
            if (!equipped)
            {
                var btnDelete = UITheme.MakeActionButton("Delete", btnDelX, 4, btnWidth, 40,
                    Color.FromArgb(180, 60, 60), UITheme.COL_PANEL2);
                btnDelete.Click += (s, e) =>
                {
                    var confirm = MessageBox.Show(
                        $"Delete \"{item.ItemName}\"?\nThis cannot be undone.",
                        "Confirm Delete",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (confirm == DialogResult.Yes)
                    {
                        _run.Player.Bag.Remove(item);
                        if (_pnlItemDetail != null)
                        {
                            _pnlItemDetail.Controls.Clear();
                            var ph = UITheme.MakeLabel("Click an item\nto view details", 0, 20, 340, 60,
                                new Font("Segoe UI", 10f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopCenter);
                            _pnlItemDetail.Controls.Add(ph);
                        }
                        RefreshInventory();
                    }
                };
                row.Controls.Add(btnDelete);
            }

            parent.Controls.Add(row);
            y += 36;
        }

        private string BuildItemTooltipText(GearItem item)
        {
            var sb = new StringBuilder();
            sb.AppendLine(item.ItemName);
            sb.AppendLine($"{item.Rarity}  |  {item.Slot}  |  LvReq {item.LevelRequired}");
            if (item.Armor > 0) sb.AppendLine($"Armor: {item.Armor}");
            if (item.Stats?.Count > 0)
                foreach (var s in item.Stats)
                {
                    if (string.IsNullOrWhiteSpace(s.Stat)) continue;
                    sb.AppendLine($"{s.Stat}: {s.Value}");
                }
            return sb.ToString().TrimEnd();
        }

        private void ShowItemDetail(GearItem item)
        {
            if (_pnlItemDetail == null) return;
            _pnlItemDetail.Controls.Clear();

            int y = 12;
            int w = _pnlItemDetail.Width > 0 ? _pnlItemDetail.Width : 340;

            // Item name
            var lblName = new Label
            {
                Text      = item.ItemName,
                Location  = new Point(20, y),
                Size      = new Size(w - 20, 28),
                Font      = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = UITheme.RarityColor(item.Rarity),
                BackColor = Color.Transparent,
                AutoSize  = true,
                TextAlign = ContentAlignment.TopLeft,
                MaximumSize = new Size(w - 20, 0),
            };
            _pnlItemDetail.Controls.Add(lblName);
            y += lblName.Height + 8;

            // Rarity + slot
            var lblMeta = UITheme.MakeLabel($"{item.Rarity}  ·  {item.Slot}", 20, y, w - 20, 28,
                new Font("Segoe UI", 11f, FontStyle.Italic),
                UITheme.RarityColor(item.Rarity),
                ContentAlignment.TopLeft);
            _pnlItemDetail.Controls.Add(lblMeta);
            y += 26;

            // Level requirement
            var lblLevel = UITheme.MakeLabel($"Level Required: {item.LevelRequired}", 20, y, w - 20, 28,
                new Font("Segoe UI", 11f),
                UITheme.COL_TEXT_DIM,
                ContentAlignment.TopLeft);
            _pnlItemDetail.Controls.Add(lblLevel);
            y += 30;

            // Divider
            var div = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) };
            _pnlItemDetail.Controls.Add(div);
            y += 10;

            // Armor
            if (item.Armor > 0)
            {
                var lbl = UITheme.MakeLabel($"Armor:  {item.Armor}", 20, y, w - 20, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.TopLeft);
                _pnlItemDetail.Controls.Add(lbl);
                y += 34;
            }

            // Stats
            if (item.Stats?.Count > 0)
            {
                foreach (var s in item.Stats)
                {
                    if (string.IsNullOrWhiteSpace(s.Stat)) continue;
                    var lbl = UITheme.MakeLabel($"{s.Stat}:  {s.Value}", 20, y, w - 20, 30,
                        new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.TopLeft);
                    _pnlItemDetail.Controls.Add(lbl);
                    y += 34;
                }
            }

            if (item.Armor == 0 && (item.Stats == null || item.Stats.Count == 0))
            {
                var lbl = UITheme.MakeLabel("No stats", 20, y, w - 20, 30,
                    new Font("Segoe UI", 13f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft);
                _pnlItemDetail.Controls.Add(lbl);
                y += 34;
            }

            // Source / archetype (if present)
            if (!string.IsNullOrWhiteSpace(item.Source) || !string.IsNullOrWhiteSpace(item.Archetype))
            {
                y += 4;
                var div2 = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) };
                _pnlItemDetail.Controls.Add(div2);
                y += 8;
                string extra = string.Join("  |  ", new[] { item.Archetype, item.Source }.Where(x => !string.IsNullOrWhiteSpace(x)));
                var lblSrc = UITheme.MakeLabel(extra, 22, y, w - 20, 30,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft);
                _pnlItemDetail.Controls.Add(lblSrc);
            }
        }

        // ── SPELL BOOK ────────────────────────────────────────────────────
        private Panel BuildSpellBookScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "✨  SPELL BOOK", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(sep);

            _pnlSpellBookList = new Panel
            {
                Location = new Point(40, 130),
                Size = new Size(1800, 800),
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
        //          REFRESH SPELL BOOK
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
                0, y, 900, 28, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_GOLD);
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
                0, y, 900, 30, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 30;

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
        //            ADD LOADOUT ROW    
        private void AddLoadoutRow(Panel parent, ref int y, List<Spell> loadout, int index)
        {
            DebugLogger.Log();
            var spell = loadout[index];
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(SpellBookLoadoutRowW, SpellBookRowH),
                BackColor = Color.FromArgb(20, 40, 20),
            };

            var lbl = new Label
            {
                Text = $"{index + 1}. {spell.SpellName} (Lv {spell.UnlockLevel})",
                Location = new Point(4, 10),
                Size = new Size(500, 30),
                Font = new Font("Segoe UI", 12f),
                ForeColor = UITheme.COL_HP_GREEN,
                BackColor = Color.Transparent,
            };
            row.Controls.Add(lbl);

            var btnUp = UITheme.MakeActionButton("↑", SpellBookRowButtonX, 7, SpellBookArrowBtnW, SpellBookArrowBtnH,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnUp.Enabled = index > 0;
            btnUp.Click += (s, e) =>
            {
                (loadout[index - 1], loadout[index]) = (loadout[index], loadout[index - 1]);
                _run.Player.EquippedSpells = loadout;
                RefreshSpellBook();
            };
            row.Controls.Add(btnUp);

            var btnDown = UITheme.MakeActionButton("↓", SpellBookRowButtonX + SpellBookArrowBtnW+SpellBookBtnGap, SpellBookBtnY, SpellBookArrowBtnW, SpellBookArrowBtnH,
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
            var btnRemove = UITheme.MakeActionButton("Remove", SpellBookRowButtonX + (SpellBookArrowBtnW*2) +(SpellBookBtnGap*2), SpellBookBtnY, SpellBookActionBtnW, SpellBookActionBtnH,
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
            y += (SpellBookRowH + SpellBookRowGap);
        }
        //            ADD Available SPell ROW  
        private void AddAvailableSpellRow(Panel parent, ref int y, Spell spell, bool isEquipped)
        {
            DebugLogger.Log();
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(SpellBookAvailableRowW, SpellBookRowH),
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
                Size = new Size(700, 30),
                Font = new Font("Segoe UI", 12f),
                ForeColor = isEquipped ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT,
                BackColor = Color.Transparent,
            };
            row.Controls.Add(lbl);

            var currentLoadout = _run.Player.EquippedSpells ?? new List<Spell>();
            bool wouldRemove = isEquipped;
            bool canAct = !wouldRemove || currentLoadout.Count > 2;
            var btnToggle = UITheme.MakeActionButton(isEquipped ? "Remove" : "Equip",
                SpellBookRowButtonX + (SpellBookArrowBtnW * 2) + (SpellBookBtnGap * 2), SpellBookBtnY, SpellBookActionBtnW, SpellBookActionBtnH,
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
            y += (SpellBookRowH + SpellBookRowGap);
        }

        // ── STATS ─────────────────────────────────────────────────────────
        private Panel BuildStatsScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "📊  CHARACTER STATS", 20);

            _sepStats = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(_sepStats);

            _pnlStatsList = new Panel
            {
                Location   = new Point(60, 130),
                Size       = new Size(1300, 800),
                BackColor  = Color.Transparent,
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
                ("Crit Chance",   $"{(int)Math.Round(p.Crit * 100)}%"),
                ("Crit Effect",   $"{p.CritEffect:F2}x"),
                ("Haste",         p.Haste.ToString()),
                ("Versatility",   $"{p.Versatility * 100:F1}%"),
                ("Dodge",         $"{p.Dodge * 100:F1}%"),
                ("Parry",         $"{p.Parry * 100:F1}%"),
                ("Mastery",       $"{p.Mastery * 100:F1}%"),
                ("Leech",         $"{p.Leech} ({Math.Min(35, (p.Leech / 15) * 2)}% on-hit)"),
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
                Text      = label,
                Location  = new Point(0, y),
                Size      = new Size(240, 36),
                Font      = new Font("Segoe UI", 14f),
                ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            parent.Controls.Add(lbl);
            var val = new Label
            {
                Text      = value,
                Location  = new Point(400, y),
                Size      = new Size(320, 36),
                Font      = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = UITheme.COL_TEXT,
                BackColor = Color.Transparent,
            };
            parent.Controls.Add(val);
            y += 40;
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
                    ? LootTable.GenerateFinalBossLoot(_run.Player.Level, _rng, _run.Player)
                    : LootTable.GenerateBossLoot(_run.Player.Level, _run.WorldBossesDefeated + 1, _rng, _run.Player);
                int levelBefore = _run.Player.Level;
                _run.Player.GainXP(loot.XPGained);
                int levelAfter = _run.Player.Level;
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
                    ShowPostCombat(boss, loot, levelBefore, levelAfter);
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
                _run = null!;
                _lastUnlockedClass = null;
                ShowScreen(_pnlTitleMenu);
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
                // Go back to title menu
                _run = null!;
                _lastUnlockedClass = null;
                ShowScreen(_pnlTitleMenu);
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
            var lbl = UITheme.MakeLabel(text, 410, y, 1100, 80,
                new Font("Segoe UI", 36f, FontStyle.Bold), UITheme.COL_GOLD, ContentAlignment.MiddleCenter);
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

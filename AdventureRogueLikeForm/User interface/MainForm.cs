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
        private Panel _pnlStartup = null!;
        private Panel _pnlMainMenu = null!;
        private Panel _pnlPostCombat = null!;
        private Panel _pnlRest = null!;
        private Panel _pnlInventory = null!;
        private Panel _pnlSpellBook = null!;
        private Panel _pnlStats = null!;
        private Panel _pnlBossIntro = null!;
        private Panel _pnlRunEnd = null!;
        private Panel _pnlShop = null!;
        private Panel _pnlSaveSlots = null!;
        private Panel _pnlSettings = null!;

        /// <summary>Tracks which screen opened the settings panel so Back returns correctly.</summary>
        private Panel? _settingsReturnScreen;

        // Save slot state
        private int _activeSaveSlot = 0; // 0 = none, 1–3 = active slot
        private bool _saveSlotsForNewGame = false;
        private Label _lblSaveSlotContext = null!;
        private (Panel card, Label info, Button load, Button delete)[] _slotCards = null!;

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
        private Button _btnStartupContinue = null!;
        private string? _lastUnlockedClass;

        // Shop UI fields
        private Panel _pnlShopItems = null!;
        private Panel _pnlShopDetail = null!;
        private Label _lblShopGold = null!;
        private bool _shopSellMode;
        private List<GearItem> _shopGearItems = new();
        private List<ConsumableItem> _shopPotionItems = new();
        private int _killsAtLastShopRefresh = -5; // force generation on first visit

        private readonly ToolTip _itemTooltip = new ToolTip { ShowAlways = true, AutoPopDelay = 8000, InitialDelay = 300, ReshowDelay = 100 };

        // Tooltip hover sound cooldown to prevent rapid-fire spam
        private DateTime _lastTooltipSoundTime = DateTime.MinValue;
        private const int TooltipSoundCooldownMs = 200;
       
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
        private string LegacySaveFilePath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Saves", "savegame.arlsave.json");
        private string GetSaveFilePath(int slot) =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Saves", $"saveslot{slot}.arlsave.json");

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
            InitializeAudio();
            BuildAllScreens();

            FormClosing += (s, e) => { if (AudioManager.IsInitialized) AudioManager.Instance.Dispose(); };

            // Attempt to auto-load a saved profile/run at boot.
            TryAutoLoadGame();
            RefreshStartupScreen();
            ShowScreen(_pnlStartup);

            // Play the game start song — loop until the player enters a run
            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlayMusic(SoundRole.GameStartSong, loop: true);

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
                    _pnlInventoryList.Height = h - 240;
                }
                if (_pnlItemDetail != null)
                {
                    _pnlItemDetail.Left   = w - detailW - margin;
                    _pnlItemDetail.Height = h - 240;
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
            _pnlClassSelect = BuildClassSelectScreen();
            _pnlStartup = BuildStartupScreen();
            _pnlSaveSlots = BuildSaveSlotScreen();
            _pnlMainMenu = BuildMainMenuScreen();
            _pnlPostCombat = BuildPostCombatScreen();
            _pnlRest = BuildRestScreen();
            _pnlInventory = BuildInventoryScreen();
            _pnlSpellBook = BuildSpellBookScreen();
            _pnlStats = BuildStatsScreen();
            _pnlBossIntro = BuildBossIntroScreen();
            _pnlRunEnd = BuildRunEndScreen();
            _pnlShop = BuildShopScreen();
            _pnlSettings = BuildSettingsScreen();

            foreach (var p in new[] {
                _pnlClassSelect, _pnlStartup, _pnlSaveSlots, _pnlMainMenu, _pnlPostCombat, _pnlRest,
                _pnlInventory, _pnlSpellBook, _pnlStats, _pnlBossIntro, _pnlRunEnd, _pnlShop, _pnlSettings })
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
            // Reset purchased spell unlocks — death is permanent, spells don't carry over between runs
            SaveSystem.ResetSpellOwnership(_profile, _allSpells);
            _run = GameRun.StartNewRun(className);

            // Give the player their first 1 class spells as a starting kit (no level gate at run start)
            var classSpells = _allSpells
                .Where(s => s.SpellClass == className)
                .OrderBy(s => s.UnlockLevel)
                .Take(1)
                .ToList();
            _run.Player.EquippedSpells = classSpells;
            InventoryHelper.TryAddConsumable(_run.Player, new ConsumableItem {ItemName = "Lesser Health Potion",Description = "Restores 40 HP.",ItemType = ConsumableType.HealthPotion,HealAmount = 40,BuyPrice = 25,SellPrice = 3,MinPlayerLevel = 0});
            InventoryHelper.TryAddConsumable(_run.Player, new ConsumableItem { ItemName = "Lesser Health Potion", Description = "Restores 40 HP.", ItemType = ConsumableType.HealthPotion, HealAmount = 40, BuyPrice = 25, SellPrice = 31, MinPlayerLevel = 0 });
            InventoryHelper.TryAddConsumable(_run.Player, new ConsumableItem { ItemName = "Lesser Health Potion", Description = "Restores 40 HP.", ItemType = ConsumableType.HealthPotion, HealAmount = 40, BuyPrice = 25, SellPrice = 3, MinPlayerLevel = 0 });
            InventoryHelper.TryAddConsumable(_run.Player, new ConsumableItem { ItemName = "Lesser Health Potion", Description = "Restores 40 HP.", ItemType = ConsumableType.HealthPotion, HealAmount = 40, BuyPrice = 25, SellPrice = 3, MinPlayerLevel = 0 });
            InventoryHelper.TryAddConsumable(_run.Player, new ConsumableItem { ItemName = "Lesser Mana Potion", Description = "Restores 40 HP.", ItemType = ConsumableType.ManaPotion, ManaAmount = 40, BuyPrice = 25, SellPrice = 3, MinPlayerLevel = 0 });
            InventoryHelper.TryAddConsumable(_run.Player, new ConsumableItem { ItemName = "Lesser Mana Potion", Description = "Restores 40 HP.", ItemType = ConsumableType.ManaPotion, ManaAmount = 40, BuyPrice = 25, SellPrice = 3, MinPlayerLevel = 0 });
            InventoryHelper.TryAddConsumable(_run.Player, new ConsumableItem { ItemName = "Lesser Mana Potion", Description = "Restores 40 HP.", ItemType = ConsumableType.ManaPotion, ManaAmount = 40, BuyPrice = 25, SellPrice = 3, MinPlayerLevel = 0 });
            // Immediately persist to the chosen slot so the run survives a restart
            if (_activeSaveSlot >= 1 && _activeSaveSlot <= 3)
            {
                try { SaveSystem.SaveToFile(GetSaveFilePath(_activeSaveSlot), _run, _allSpells, _profile); }
                catch { /* non-fatal on new game start */ }
            }

            RefreshMainMenu();
            RefreshStartupScreen();
            if (AudioManager.IsInitialized)
                AudioManager.Instance.StopMusic();
            ShowScreen(_pnlMainMenu);
        }

        private Panel BuildStartupScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();

            AddTitle(pnl, "⚔  ADVENTURE ROGUE-LIKE", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(sep);

            var lblSub = UITheme.MakeLabel(
                "Start a new run, load a save, or continue your current in-memory run.",
                160, 160, ScreenWidth - 320, 45, new Font("Segoe UI", 14f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(lblSub);

            // ── Two big center buttons ───────────────────────────────────────
            int bigBtnY = 280;
            int bigBtnW = 700;
            int bigBtnH = 220;
            int bigBtnGap = 40;
            int totalBigW = bigBtnW * 2 + bigBtnGap;
            int bigBtnStartX = (ScreenWidth - totalBigW) / 2;

            _btnStartupContinue = MakeBigButton("▶  Continue Run",
                "Return to your active run.", bigBtnStartX, bigBtnY, bigBtnW, bigBtnH,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            _btnStartupContinue.Click += (s, e) =>
            {
                if (_run == null) return;
                RefreshMainMenu();
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.StopMusic();
                ShowScreen(_pnlMainMenu);
            };
            pnl.Controls.Add(_btnStartupContinue);

            var btnNewGame = MakeBigButton("✨  New Game",
                "Start a brand-new run — choose your save slot.", bigBtnStartX + bigBtnW + bigBtnGap, bigBtnY, bigBtnW, bigBtnH,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnNewGame.Click += (s, e) => OnNewGameClicked();
            pnl.Controls.Add(btnNewGame);

            // ── Settings button (top right) ────────────────────────────────
            var btnSettings = UITheme.MakeActionButton("⚙  Settings", ScreenWidth - 220, 80, 180, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnSettings.Click += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.OpenSettingsMenu);
                _settingsReturnScreen = _pnlStartup;
                ShowScreen(_pnlSettings);
            };
            pnl.Controls.Add(btnSettings);

            // ── Load Run button — anchored to bottom ──────────────────────────
            var LoadbottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 80, // enough space for buttons
                BackColor = Color.Transparent
            };
            pnl.Controls.Add(LoadbottomPanel);
            int bottomY = 0;
            int loadBtnW = 400;
            int loadBtnX = (ScreenWidth - loadBtnW)/2;

            var btnLoad = UITheme.MakeActionButton("📂  Load Run — Choose a Save Slot", loadBtnX, bottomY, loadBtnW, 80,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnLoad.Click += (s, e) => ShowSaveSlots(forNewGame: false);
            pnl.Controls.Add(btnLoad);
            LoadbottomPanel.Controls.Add(btnLoad);


            // ── Exit Game button — bottom right ───────────────────────────────
            var btnExit = UITheme.MakeActionButton("🚪  Exit Game", (ScreenWidth - 230) , bottomY, 200, 60,
                UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
            btnExit.Click += (s, e) => Application.Exit();
            pnl.Controls.Add(btnExit);
            LoadbottomPanel.Controls.Add(btnExit);

            return pnl;
        }

        private void RefreshStartupScreen()
        {
            DebugLogger.Log();
            if (_btnStartupContinue == null) return;

            bool hasRun = _run != null;
            _btnStartupContinue.Enabled = hasRun;
            _btnStartupContinue.ForeColor = hasRun ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT_DIM;
            _btnStartupContinue.Text = hasRun
                ? "▶  Continue Run\nReturn to your active run."
                : "▶  Continue Run\nNo active run loaded.";
        }

        // ── SAVE SLOT SCREEN ──────────────────────────────────────────────
        private Panel BuildSaveSlotScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();

            AddTitle(pnl, "💾  SAVE SLOTS", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(sep);

            _lblSaveSlotContext = UITheme.MakeLabel(
                "Select a slot to load your run.",
                160, 140, ScreenWidth - 320, 40,
                new Font("Segoe UI", 14f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(_lblSaveSlotContext);

            // Back button
            var btnBack = UITheme.MakeActionButton("← Back", 40, 80, 140, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnBack.Click += (s, e) => ShowScreen(_pnlStartup);
            pnl.Controls.Add(btnBack);

            // Build 3 slot cards
            int cardW = 560;
            int cardH = 280;
            int cardGap = 50;
            int totalW = cardW * 3 + cardGap * 2;
            int startX = (ScreenWidth - totalW) / 2;
            int cardY = 220;

            _slotCards = new (Panel, Label, Button, Button)[3];

            for (int i = 0; i < 3; i++)
            {
                int slotNum = i + 1;
                int cardX = startX + i * (cardW + cardGap);

                var card = new Panel
                {
                    Location = new Point(cardX, cardY),
                    Size = new Size(cardW, cardH),
                    BackColor = UITheme.COL_PANEL2,
                };
                pnl.Controls.Add(card);

                var lblSlotTitle = UITheme.MakeLabel($"SAVE SLOT {slotNum}", 10, 10, cardW - 20, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_GOLD, ContentAlignment.MiddleCenter);
                card.Controls.Add(lblSlotTitle);

                var sep2 = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 46), Size = new Size(cardW, 2) };
                card.Controls.Add(sep2);

                var lblInfo = UITheme.MakeLabel("Empty", 10, 58, cardW - 20, 130,
                    new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
                card.Controls.Add(lblInfo);

                var btnLoad = UITheme.MakeActionButton("▶  Load", 20, 210, (cardW / 2) - 30, 44,
                    UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
                int capturedSlot = slotNum;
                btnLoad.Click += (s, e) =>
                {
                    if (_saveSlotsForNewGame)
                        StartNewGameInSlot(capturedSlot);
                    else
                        LoadSlot(capturedSlot);
                };
                card.Controls.Add(btnLoad);

                var btnDelete = UITheme.MakeActionButton("🗑  Delete", (cardW / 2) + 10, 210, (cardW / 2) - 30, 44,
                    UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
                btnDelete.Click += (s, e) => DeleteSlot(capturedSlot);
                card.Controls.Add(btnDelete);

                _slotCards[i] = (card, lblInfo, btnLoad, btnDelete);
            }

            return pnl;
        }

        private void ShowSaveSlots(bool forNewGame)
        {
            _saveSlotsForNewGame = forNewGame;
            RefreshSaveSlotScreen();
            ShowScreen(_pnlSaveSlots);
        }

        private void RefreshSaveSlotScreen()
        {
            DebugLogger.Log();
            if (_slotCards == null) return;

            bool forNewGame = _saveSlotsForNewGame;
            bool allFull = Enumerable.Range(1, 3)
                .All(i => SaveSystem.GetSlotInfo(GetSaveFilePath(i)).HasSave);

            if (forNewGame)
            {
                _lblSaveSlotContext.Text = allFull
                    ? "All slots are full. Delete a save slot to start a new game, or go back to cancel."
                    : "Choose an empty slot for your new run, or overwrite an existing one.";
                _lblSaveSlotContext.ForeColor = allFull ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM;
            }
            else
            {
                _lblSaveSlotContext.Text = "Select a slot to load your run.";
                _lblSaveSlotContext.ForeColor = UITheme.COL_TEXT_DIM;
            }

            for (int i = 0; i < 3; i++)
            {
                int slotNum = i + 1;
                var (card, lblInfo, btnLoad, btnDelete) = _slotCards[i];
                var info = SaveSystem.GetSlotInfo(GetSaveFilePath(slotNum));

                if (info.HasSave)
                {
                    string progress = info.WorldBossesDefeated >= 3
                        ? "Final boss cleared!"
                        : $"World Boss {info.WorldBossesDefeated}/3 defeated";
                    lblInfo.Text = $"{info.CharacterName}  ·  {info.ClassName}\n" +
                                   $"Level {info.Level}  ·  {progress}\n" +
                                   $"Last saved: {info.LastSaved.ToLocalTime():MMM d, yyyy h:mm tt}";
                    lblInfo.ForeColor = UITheme.COL_TEXT;

                    btnLoad.Visible = true;
                    btnLoad.Text = forNewGame ? "▶  Start Here" : "▶  Load";
                    btnLoad.ForeColor = forNewGame ? UITheme.COL_GOLD : UITheme.COL_HP_GREEN;
                    btnLoad.FlatAppearance.BorderColor = forNewGame ? UITheme.COL_GOLD : UITheme.COL_HP_GREEN;
                    btnDelete.Visible = true;

                    card.Tag = "occupied";
                }
                else
                {
                    lblInfo.Text = "— Empty —";
                    lblInfo.ForeColor = UITheme.COL_TEXT_DIM;

                    btnLoad.Visible = forNewGame; // only show in new-game mode for empty slots
                    btnLoad.Text = "▶  Start Here";
                    btnLoad.ForeColor = UITheme.COL_HP_GREEN;
                    btnLoad.FlatAppearance.BorderColor = UITheme.COL_HP_GREEN;
                    btnDelete.Visible = false;

                    card.Tag = "empty";
                }

                // Border highlight: gold for active slot, dim otherwise
                card.Paint -= OnSlotCardPaint;
                card.Tag = (info.HasSave ? "occupied" : "empty") + (slotNum == _activeSaveSlot ? ":active" : "");
                card.Paint += OnSlotCardPaint;
                card.Invalidate();
            }
        }

        private void OnSlotCardPaint(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel card) return;
            string tag = card.Tag as string ?? "";
            Color borderColor = tag.Contains(":active") ? UITheme.COL_HP_GREEN
                              : tag.StartsWith("occupied") ? UITheme.COL_GOLD
                              : UITheme.COL_BORDER;
            using var pen = new Pen(borderColor, 2);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        }

        // ── MAIN MENU ─────────────────────────────────────────────────────
        private Panel BuildMainMenuScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 80, // enough space for buttons
                BackColor = Color.Transparent
            };

            pnl.Controls.Add(bottomPanel);

            AddTitle(pnl, "⚔  ADVENTURE ROGUE-LIKE", 20);

            _lblMMBiome = UITheme.MakeLabel("Biome: —", 40, 130, 700, 35,
                new Font("Segoe UI", 12f), UITheme.COL_GOLD, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMBiome);

            _lblMMPlayer = UITheme.MakeLabel("— select class —", 60, 170, 850, 45,
                new Font("Segoe UI", 12f), UITheme.COL_GOLD, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMPlayer);

            _lblMMKills = UITheme.MakeLabel("Kills this camp: 0/3", 820, 180, 800, 60,
                new Font("Segoe UI", 18f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            pnl.Controls.Add(_lblMMKills);

            _btnDevModeToggle = UITheme.MakeActionButton("Dev Mode: OFF", ScreenWidth - 220, 130, 180, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            _btnDevModeToggle.Click += (s, e) => ToggleDevMode();
            pnl.Controls.Add(_btnDevModeToggle);

            var btnMMSettings = UITheme.MakeActionButton("⚙  Settings", ScreenWidth - 220, 80, 180, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnMMSettings.Click += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.OpenSettingsMenu);
                _settingsReturnScreen = _pnlMainMenu;
                ShowScreen(_pnlSettings);
            };
            pnl.Controls.Add(btnMMSettings);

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

            int bottomBtnY = ScreenHeight - 48 - 20;
            int ButtomPanelButtonWidth = 420;
            int BottomPanelButtonX = ((ScreenWidth - (ButtomPanelButtonWidth * 2)) - 10) /2;
            var btnSave = UITheme.MakeActionButton("💾 Save Run", BottomPanelButtonX, 0, ButtomPanelButtonWidth, 80,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnSave.Click += (s, e) => SaveCurrentGame();
            pnl.Controls.Add(btnSave);
            bottomPanel.Controls.Add(btnSave);


            var btnReturnToStartup = UITheme.MakeActionButton("↩ Return to Main Menu", BottomPanelButtonX +10 + ButtomPanelButtonWidth, 0, ButtomPanelButtonWidth, 80,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnReturnToStartup.Click += (s, e) =>
            {
                RefreshStartupScreen();
                ShowScreen(_pnlStartup);
            };
            pnl.Controls.Add(btnReturnToStartup);
            bottomPanel.Controls.Add(btnReturnToStartup);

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
                                $"  ·  {_run.Player.ResourceName} {_run.Player.Mana}/{_run.Player.MaxMana}" +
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

        private bool TryAutoLoadGame()
        {
            DebugLogger.Log();
            try
            {
                // Migrate legacy single save file to slot 1 if needed
                string legacyPath = LegacySaveFilePath;
                string slot1Path = GetSaveFilePath(1);
                if (File.Exists(legacyPath) && !File.Exists(slot1Path))
                {
                    string? dir = Path.GetDirectoryName(slot1Path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);
                    File.Copy(legacyPath, slot1Path);
                }

                // Load profile from slot 1 for spell ownership tracking, but don't auto-load a run
                if (File.Exists(slot1Path))
                {
                    var loaded = SaveSystem.LoadFromFile(slot1Path, _allSpells);
                    _profile = loaded.Profile;
                }

                return false; // Always let player choose a slot explicitly
            }
            catch
            {
                return false;
            }
        }

        private void SaveCurrentGame()
        {
            DebugLogger.Log();
            if (_activeSaveSlot < 1 || _activeSaveSlot > 3)
            {
                MessageBox.Show("No save slot selected. Load or start a game through the Save Slots menu.",
                    "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string path = GetSaveFilePath(_activeSaveSlot);
                SaveSystem.SaveToFile(path, _run, _allSpells, _profile);
                ShowEventMessage($"💾 Game saved to slot {_activeSaveSlot}.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save game.\n\n{ex.Message}", "Save Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ── SAVE SLOT ACTIONS ─────────────────────────────────────────────

        private void OnNewGameClicked()
        {
            ShowSaveSlots(forNewGame: true);
        }

        private void StartNewGameInSlot(int slot)
        {
            var info = SaveSystem.GetSlotInfo(GetSaveFilePath(slot));
            if (info.HasSave)
            {
                var result = MessageBox.Show(
                    $"Slot {slot} already has a save ({info.CharacterName}, Lv.{info.Level} {info.ClassName}).\n\nOverwrite it with a new game?",
                    "Overwrite Save?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result != DialogResult.Yes) return;
            }
            _activeSaveSlot = slot;
            InitClassSelectScreen();
            ShowScreen(_pnlClassSelect);
        }

        private void LoadSlot(int slot)
        {
            DebugLogger.Log();
            try
            {
                var loaded = SaveSystem.LoadFromFile(GetSaveFilePath(slot), _allSpells);
                _profile = loaded.Profile;

                if (loaded.Run == null)
                {
                    MessageBox.Show("No run data found in that slot.", "Load Game",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                _activeSaveSlot = slot;
                _run = loaded.Run;
                RefreshMainMenu();
                RefreshStartupScreen();
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.StopMusic();
                ShowScreen(_pnlMainMenu);
                ShowEventMessage($"📂 Slot {slot} loaded successfully.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load game.\n\n{ex.Message}", "Load Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DeleteSlot(int slot)
        {
            var info = SaveSystem.GetSlotInfo(GetSaveFilePath(slot));
            string desc = info.HasSave
                ? $"{info.CharacterName} (Lv.{info.Level} {info.ClassName})"
                : $"Slot {slot}";

            var result = MessageBox.Show(
                $"Delete save slot {slot} — {desc}?\n\nThis cannot be undone.",
                "Delete Save", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes) return;

            string path = GetSaveFilePath(slot);
            if (File.Exists(path)) File.Delete(path);

            if (_activeSaveSlot == slot)
            {
                _run = null!;
                _activeSaveSlot = 0;
                RefreshStartupScreen();
            }

            RefreshSaveSlotScreen();

            // If we're in new-game mode and just freed a slot, let the player start there
            if (_saveSlotsForNewGame)
            {
                var freed = MessageBox.Show(
                    $"Slot {slot} deleted. Start a new game in this slot?",
                    "Start New Game?", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (freed == DialogResult.Yes)
                    StartNewGameInSlot(slot);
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
                    if (AudioManager.IsInitialized)
                    {
                        if (result.OutcomeType == AdventureOutcomeType.LegendaryCombat)
                            AudioManager.Instance.PlayMusic(SoundRole.LegendaryEnemyEnters);
                        else if (result.OutcomeType == AdventureOutcomeType.EliteCombat)
                            AudioManager.Instance.PlayMusic(SoundRole.EliteEnemyEnters);
                    }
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
            combatForm.DevMode = _debugModeEnabled;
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

                // Every 5 kills, 90% chance to refresh the shop inventory
                if (_run.TotalKills - _killsAtLastShopRefresh >= 5 && _rng.NextDouble() < 0.90)
                    GenerateShopInventory();

                ShowPostCombat(enemy, loot, levelBefore, levelAfter, res.CombatLogRtf);
            }
            else
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlayMusic(SoundRole.PlayerDeathSong);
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
                Location = new Point(100, 100),
                Size = new Size(1300, 750),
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

        private void ShowPostCombat(Enemy enemy, LootResult loot, int levelBefore, int levelAfter, string combatLogRtf = "")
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
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlayMusic(SoundRole.PlayerLevelUpSong);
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
                    if (gt.Mana > 0)        statGains.Add($"+{gt.Mana * levelsGained} {_run.Player.ResourceName}");
                    if (gt.Armor > 0)       statGains.Add($"+{gt.Armor * levelsGained} Armor");
                    if (gt.Strength > 0)    statGains.Add($"+{gt.Strength * levelsGained} Strength");
                    if (gt.Intellect > 0)   statGains.Add($"+{gt.Intellect * levelsGained} Intellect");
                    if (gt.Dexterity > 0)   statGains.Add($"+{gt.Dexterity * levelsGained} Dexterity");
                    if (gt.Block > 0)       statGains.Add($"+{gt.Block * levelsGained} Block");
                    if (gt.Haste > 0)       statGains.Add($"+{gt.Haste * levelsGained} Haste");
                    if (gt.Dodge > 0)       statGains.Add($"+{gt.Dodge * levelsGained} Dodge Rating");
                    if (gt.Crit > 0)        statGains.Add($"+{gt.Crit * levelsGained} Crit Rating");
                    if (gt.Versatility > 0) statGains.Add($"+{gt.Versatility * levelsGained} Versatility");
                    if (gt.Mastery > 0)     statGains.Add($"+{gt.Mastery * levelsGained} Mastery Rating");

                    string statsLine = string.Join("   ", statGains);
                    Add(_pnlPostCombatContent, statsLine, 40, y, panelWidth - 40, 32,
                        new Font("Segoe UI", 12f), UITheme.COL_HP_GREEN);
                    y += 36;
                }

                // Newly available spells (must be purchased in Spellbook)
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
                        Add(_pnlPostCombatContent, "Spells now available to purchase:", 20, y, panelWidth - 20, 32,
                            new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT);
                        y += 32;

                        foreach (var spell in newSpells)
                        {
                            int cost = SaveSystem.GetSpellPurchaseCost(spell);
                            Add(_pnlPostCombatContent,
                                $"📖  {spell.SpellName}  (Lv {spell.UnlockLevel}) — {cost}g  [visit Spellbook to learn]",
                                40, y, panelWidth - 40, 32,
                                new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_GOLD);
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
                    lbl.MouseEnter += (s, e) => { PlayTooltipSound(); _itemTooltip.Show(tipText, lbl, 0, lbl.Height); };
                    lbl.MouseLeave += (s, e) => _itemTooltip.Hide(lbl);
                    _pnlPostCombatContent.Controls.Add(lbl);
                    y += 48;
                }
            }
            else
            {
                Add(_pnlPostCombatContent, "No items dropped.", 0, y, panelWidth, 40,
                    new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
                y += 48;
            }

            // ── COMBAT LOG TOGGLE ──────────────────────────────────────────
            if (!string.IsNullOrEmpty(combatLogRtf))
            {
                y += 24;

                // Thin separator line before toggle button
                var sepLog = new Panel
                {
                    Location  = new Point(0, y),
                    Size      = new Size(panelWidth, 1),
                    BackColor = UITheme.COL_BORDER,
                };
                _pnlPostCombatContent.Controls.Add(sepLog);
                y += 12;

                var rtbCombatLog = new RichTextBox
                {
                    Location    = new Point(0, y + 44),
                    Size        = new Size(panelWidth, 350),
                    ReadOnly    = true,
                    ScrollBars  = RichTextBoxScrollBars.Vertical,
                    BackColor   = UITheme.COL_PANEL2,
                    ForeColor   = UITheme.COL_TEXT,
                    BorderStyle = BorderStyle.FixedSingle,
                    Visible     = false,
                };
                try { rtbCombatLog.Rtf = combatLogRtf; }
                catch { rtbCombatLog.Text = "(Combat log unavailable)"; }

                var btnToggleLog = new Button
                {
                    Text      = "▶  Show Combat Log",
                    Location  = new Point(0, y),
                    Size      = new Size(280, 36),
                    Font      = new Font("Segoe UI", 11f),
                    ForeColor = UITheme.COL_TEXT_DIM,
                    BackColor = UITheme.COL_PANEL2,
                    FlatStyle = FlatStyle.Flat,
                    Cursor    = Cursors.Hand,
                };
                btnToggleLog.FlatAppearance.BorderColor = UITheme.COL_BORDER;
                btnToggleLog.Click += (s, e) =>
                {
                    rtbCombatLog.Visible = !rtbCombatLog.Visible;
                    btnToggleLog.Text = rtbCombatLog.Visible ? "▼  Hide Combat Log" : "▶  Show Combat Log";
                };

                _pnlPostCombatContent.Controls.Add(btnToggleLog);
                _pnlPostCombatContent.Controls.Add(rtbCombatLog);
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
            string[] labels = { "✨  Spells", "🏪  Shop", "⚒  Craft (soon)" };
            Action[] handlers =
            {
                () => { RefreshSpellBook(); ShowScreen(_pnlSpellBook); },
                () => { _shopSellMode = false; RefreshShop(); ShowScreen(_pnlShop); },
                () => ShowEventMsg(pnl, "Crafting coming in a future update."),
            };
            Color[] colors = { UITheme.COL_GOLD, UITheme.COL_GOLD, UITheme.COL_TEXT_DIM };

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
            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlaySound(SoundRole.EnterRestMenu);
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
            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlaySound(SoundRole.LeaveRestMenu);
            // Heal 40% MaxHp on leaving rest
            int heal = Math.Max(1, (int)(_run.Player.MaxHp * 0.40));
            _run.Player.Hp = Math.Min(_run.Player.MaxHp, _run.Player.Hp + heal);
            // Warriors (Anger) reset anger to 0 after resting; others restore 40% resource
            if (_run.Player.ResourceType == AdventureRogueLikeForm.Logic.ResourceType.Anger)
                _run.Player.Mana = 0;
            else
            {
                int resourceRestore = Math.Max(1, (int)(_run.Player.MaxMana * 0.40));
                _run.Player.Mana = Math.Min(_run.Player.MaxMana, _run.Player.Mana + resourceRestore);
            }
            _run.KillCounter = 0;
            RefreshMainMenu();
            ShowScreen(_pnlMainMenu);
        }

        // ── SHOP ──────────────────────────────────────────────────────────
        private Panel BuildShopScreen()
        {
            DebugLogger.Log();
            var pnl = MakeScreenPanel();
            AddTitle(pnl, "🏪  SHOP", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(sep);

            // Gold display
            _lblShopGold = UITheme.MakeLabel("Gold: 0", ScreenWidth - 300, 80, 260, 30,
                new Font("Segoe UI", 14f, FontStyle.Bold), UITheme.COL_GOLD, ContentAlignment.MiddleRight);
            pnl.Controls.Add(_lblShopGold);

            const int detailW = 500;
            const int margin = 20;
            int listW = ScreenWidth - detailW - margin * 3;

            _pnlShopItems = new Panel
            {
                Location = new Point(margin, 140),
                Size = new Size(listW, ScreenHeight - 270),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlShopItems);

            _pnlShopDetail = new Panel
            {
                Location = new Point(ScreenWidth - detailW - margin, 140),
                Size = new Size(detailW, ScreenHeight - 240),
                BackColor = UITheme.COL_PANEL2,
            };
            var placeholder = UITheme.MakeLabel("Click an item\nto view details", 0, 20, detailW, 120,
                new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopCenter);
            _pnlShopDetail.Controls.Add(placeholder);
            pnl.Controls.Add(_pnlShopDetail);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => ShowScreen(_pnlRest);
            footer.Controls.Add(btnDone);

            return pnl;
        }

        private void GenerateShopInventory()
        {
            if (_run == null) return;

            _shopPotionItems.Clear();
            _shopGearItems.Clear();

            var available = ConsumableDefinitions.GetAvailablePotions(_run.Player.Level);
            for (int i = 0; i < 6; i++)
            {
                var template = available[_rng.Next(available.Count)];
                _shopPotionItems.Add(template.Clone());
            }

            var gen = new LootGenerator(_rng);
            for (int i = 0; i < 6; i++)
            {
                var gear = gen.Generate(_run.Player);
                gear.BuyPrice = ShopPricing.GetGearBuyPrice(gear, _rng);
                gear.SellPrice = ShopPricing.GetGearSellPrice(gear, _rng);
                _shopGearItems.Add(gear);
            }

            _killsAtLastShopRefresh = _run.TotalKills;
        }

        private void RefreshShop()
        {
            DebugLogger.Log();
            _pnlShopItems.Controls.Clear();
            if (_run == null) return;

            // Generate inventory on first visit or if not yet populated
            if (_shopGearItems.Count == 0 && _shopPotionItems.Count == 0)
                GenerateShopInventory();

            _lblShopGold.Text = $"Gold: {_run.Player.GoldCoins}";

            int y = 0;

            // ── BUY / SELL toggle ──
            var btnToggle = UITheme.MakeActionButton("Sell Items", 0, y, 160, 36,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnToggle.Click += (s, e) =>
            {
                _shopSellMode = !_shopSellMode;
                RefreshShop();
            };
            _pnlShopItems.Controls.Add(btnToggle);
            y += 44;

            if (_shopSellMode)
            {
                RefreshShopSellMode(y);
                return;
            }

            // ── POTIONS section ──
            Add(_pnlShopItems, "POTIONS", 0, y, 400, 28,
                new Font("Segoe UI", 11f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
            y += 32;

            foreach (var potion in _shopPotionItems)
                AddShopPotionRow(_pnlShopItems, ref y, potion);
            y += 16;

            // ── GEAR section ──
            Add(_pnlShopItems, "GEAR", 0, y, 400, 28,
                new Font("Segoe UI", 11f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
            y += 32;

            foreach (var gear in _shopGearItems)
                AddShopGearRow(_pnlShopItems, ref y, gear);

            ResetShopDetailPanel();
        }

        private void RefreshShopSellMode(int startY)
        {
            int y = startY;

            // Update toggle button text
            var toggle = _pnlShopItems.Controls[0] as Button;
            if (toggle != null) toggle.Text = "Buy Items";

            Add(_pnlShopItems, "YOUR INVENTORY — Click [Sell] to sell", 0, y, 600, 28,
                new Font("Segoe UI", 11f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
            y += 32;

            // Gear in bag
            var gearInBag = _run.Player.Bag.OfType<GearItem>()
                .OrderBy(g => g.LevelRequired).ThenBy(g => g.Slot)
                .ThenByDescending(g => g.RarityTier).ThenBy(g => g.ItemName).ToList();

            foreach (var gear in gearInBag)
            {
                gear.SellPrice = ShopPricing.GetGearSellPrice(gear, _rng);
                AddShopSellGearRow(_pnlShopItems, ref y, gear);
            }

            // Consumables in bag
            var consumables = InventoryHelper.GetConsumablesInBag(_run.Player);
            foreach (var c in consumables)
            {
                if (!c.IsSellable) continue;
                   
                AddShopSellConsumableRow(_pnlShopItems, ref y, c);
            }

            if (gearInBag.Count == 0 && consumables.Count == 0)
            {
                Add(_pnlShopItems, "Nothing to sell.", 0, y, 400, 28,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }

            ResetShopDetailPanel();
        }

        private void AddShopPotionRow(Panel parent, ref int y, ConsumableItem potion)
        {
            int rowW = parent.Width > 0 ? parent.Width - 20 : 900;
            var row = new Panel { Location = new Point(0, y), Size = new Size(rowW, 44), BackColor = Color.Transparent };

            int nameW = (int)(rowW * 0.45);
            int priceW = (int)(rowW * 0.20);
            int btnW = (int)(rowW * 0.15);
            int btnX = (int)(rowW * 0.70);

            var potionColor = potion.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;
            var lblName = new Label
            {
                Text = potion.ItemName, Location = new Point(0, 4), Size = new Size(nameW, 36),
                Font = new Font("Segoe UI", 13f), ForeColor = potionColor,
                BackColor = Color.Transparent, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft,
            };
            lblName.Click += (s, e) => ShowConsumableShopDetail(potion);
            row.Controls.Add(lblName);

            var lblPrice = new Label
            {
                Text = $"{potion.BuyPrice} gold", Location = new Point(nameW + 5, 4), Size = new Size(priceW, 36),
                Font = new Font("Segoe UI", 12f), ForeColor = UITheme.COL_GOLD,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            };
            row.Controls.Add(lblPrice);

            var btnBuy = UITheme.MakeActionButton("Buy", btnX, 4, btnW, 36,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnBuy.Click += (s, e) =>
            {
                if (_run.Player.GoldCoins < potion.BuyPrice)
                {
                    ShowShopMsg("Not enough gold!");
                    return;
                }
                if (InventoryHelper.BagIsFull(_run.Player) && !HasExistingStack(potion.ItemName))
                {
                    ShowShopMsg("Inventory is full!");
                    return;
                }
                _run.Player.GoldCoins -= potion.BuyPrice;
                var purchased = potion.Clone();
                InventoryHelper.TryAddConsumable(_run.Player, purchased);
                _lblShopGold.Text = $"Gold: {_run.Player.GoldCoins}";
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.PurchaseItem);
                ShowShopMsg($"Purchased {potion.ItemName}!");
            };
            row.Controls.Add(btnBuy);

            parent.Controls.Add(row);
            y += 44;
        }

        private void AddShopGearRow(Panel parent, ref int y, GearItem gear)
        {
            int rowW = parent.Width > 0 ? parent.Width - 20 : 900;
            var row = new Panel { Location = new Point(0, y), Size = new Size(rowW, 44), BackColor = Color.Transparent };

            int nameW = (int)(rowW * 0.45);
            int priceW = (int)(rowW * 0.20);
            int btnW = (int)(rowW * 0.15);
            int btnX = (int)(rowW * 0.70);

            var lblName = new Label
            {
                Text = $"{gear.ItemName} (Lv{gear.LevelRequired})", Location = new Point(0, 4), Size = new Size(nameW, 36),
                Font = new Font("Segoe UI", 13f), ForeColor = UITheme.RarityColor(gear.Rarity),
                BackColor = Color.Transparent, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft,
            };
            lblName.Click += (s, e) => ShowGearShopDetail(gear);
            row.Controls.Add(lblName);

            var lblPrice = new Label
            {
                Text = $"{gear.BuyPrice} gold", Location = new Point(nameW + 5, 4), Size = new Size(priceW, 36),
                Font = new Font("Segoe UI", 12f), ForeColor = UITheme.COL_GOLD,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            };
            row.Controls.Add(lblPrice);

            var btnBuy = UITheme.MakeActionButton("Buy", btnX, 4, btnW, 36,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnBuy.Click += (s, e) =>
            {
                if (_run.Player.GoldCoins < gear.BuyPrice)
                {
                    ShowShopMsg("Not enough gold!");
                    return;
                }
                if (InventoryHelper.BagIsFull(_run.Player))
                {
                    ShowShopMsg("Inventory is full!");
                    return;
                }
                _run.Player.GoldCoins -= gear.BuyPrice;
                InventoryHelper.TryAddItem(_run.Player, gear);
                _shopGearItems.Remove(gear);
                _lblShopGold.Text = $"Gold: {_run.Player.GoldCoins}";
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.PurchaseItem);
                ShowShopMsg($"Purchased {gear.ItemName}!");
                btnBuy.Enabled = false;
                btnBuy.Text = "Sold";
            };
            row.Controls.Add(btnBuy);

            parent.Controls.Add(row);
            y += 44;
        }

        private void AddShopSellGearRow(Panel parent, ref int y, GearItem gear)
        {
            int rowW = parent.Width > 0 ? parent.Width - 20 : 900;
            var row = new Panel { Location = new Point(0, y), Size = new Size(rowW, 44), BackColor = Color.Transparent };

            int nameW = (int)(rowW * 0.45);
            int priceW = (int)(rowW * 0.20);
            int btnW = (int)(rowW * 0.15);
            int btnX = (int)(rowW * 0.70);

            var lblName = new Label
            {
                Text = $"{gear.ItemName}", Location = new Point(0, 4), Size = new Size(nameW, 36),
                Font = new Font("Segoe UI", 13f), ForeColor = UITheme.RarityColor(gear.Rarity),
                BackColor = Color.Transparent, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft,
            };
            lblName.Click += (s, e) => ShowGearShopDetail(gear);
            row.Controls.Add(lblName);

            var lblPrice = new Label
            {
                Text = $"Sell: {gear.SellPrice} gold", Location = new Point(nameW + 5, 4), Size = new Size(priceW, 36),
                Font = new Font("Segoe UI", 12f), ForeColor = UITheme.COL_GOLD,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            };
            row.Controls.Add(lblPrice);

            if (gear.IsSellable)
            {
                var btnSell = UITheme.MakeActionButton("Sell", btnX, 4, btnW, 36,
                    UITheme.COL_GOLD, UITheme.COL_PANEL2);
                btnSell.Click += (s, e) =>
                {
                    _run.Player.GoldCoins += gear.SellPrice;
                    _run.Player.Bag.Remove(gear);
                    _lblShopGold.Text = $"Gold: {_run.Player.GoldCoins}";
                    _shopSellMode = true;
                    RefreshShop();
                };
                row.Controls.Add(btnSell);
            }

            parent.Controls.Add(row);
            y += 44;
        }

        private void AddShopSellConsumableRow(Panel parent, ref int y, ConsumableItem item)
        {
            int rowW = parent.Width > 0 ? parent.Width - 20 : 900;
            var row = new Panel { Location = new Point(0, y), Size = new Size(rowW, 44), BackColor = Color.Transparent };

            int nameW = (int)(rowW * 0.45);
            int priceW = (int)(rowW * 0.20);
            int btnW = (int)(rowW * 0.15);
            int btnX = (int)(rowW * 0.70);

            var potionColor = item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;
            var lblName = new Label
            {
                Text = item.DisplayName, Location = new Point(0, 4), Size = new Size(nameW, 36),
                Font = new Font("Segoe UI", 13f), ForeColor = potionColor,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            };
            row.Controls.Add(lblName);

            int totalSellPrice = item.SellPrice * item.StackCount;
            var lblPrice = new Label
            {
                Text = $"Sell: {item.SellPrice} gold ea ({totalSellPrice} total)", Location = new Point(nameW + 5, 4), Size = new Size(priceW + 60, 36),
                Font = new Font("Segoe UI", 12f), ForeColor = UITheme.COL_GOLD,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            };
            row.Controls.Add(lblPrice);

            var btnSell = UITheme.MakeActionButton("Sell 1", btnX, 4, btnW, 36,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnSell.Click += (s, e) =>
            {
                _run.Player.GoldCoins += item.SellPrice;
                item.StackCount--;
                if (item.StackCount <= 0) _run.Player.Bag.Remove(item);
                _lblShopGold.Text = $"Gold: {_run.Player.GoldCoins}";
                _shopSellMode = true;
                RefreshShop();
            };
            row.Controls.Add(btnSell);

            parent.Controls.Add(row);
            y += 44;
        }

        private bool HasExistingStack(string itemName)
        {
            return _run.Player.Bag.OfType<ConsumableItem>()
                .Any(c => c.ItemName == itemName && c.StackCount < c.MaxStack);
        }

        private void ShowConsumableShopDetail(ConsumableItem item)
        {
            if (_pnlShopDetail == null) return;
            _pnlShopDetail.Controls.Clear();
            int y = 12;
            int w = _pnlShopDetail.Width > 0 ? _pnlShopDetail.Width : 500;

            var potionColor = item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;

            var lblName = new Label
            {
                Text = item.ItemName, Location = new Point(20, y), Size = new Size(w - 40, 28),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = potionColor,
                BackColor = Color.Transparent, AutoSize = true, MaximumSize = new Size(w - 40, 0),
            };
            _pnlShopDetail.Controls.Add(lblName);
            y += lblName.Height + 8;

            var lblDesc = UITheme.MakeLabel(item.Description, 20, y, w - 40, 28,
                new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.TopLeft);
            _pnlShopDetail.Controls.Add(lblDesc);
            y += 30;

            var div = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) };
            _pnlShopDetail.Controls.Add(div);
            y += 12;

            if (item.HealAmount > 0)
            {
                _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Heals: {item.HealAmount} HP", 20, y, w - 40, 28,
                    new Font("Segoe UI", 12f, FontStyle.Bold), UITheme.COL_HP_GREEN, ContentAlignment.TopLeft));
                y += 30;
            }
            if (item.ManaAmount > 0)
            {
                _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Restores: {item.ManaAmount} Mana", 20, y, w - 40, 28,
                    new Font("Segoe UI", 12f, FontStyle.Bold), UITheme.COL_MANA_BLUE, ContentAlignment.TopLeft));
                y += 30;
            }

            y += 8;
            _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Buy Price: {item.BuyPrice} gold", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_GOLD, ContentAlignment.TopLeft));
            y += 26;
            _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Sell Price: {item.SellPrice} gold", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 26;
            _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Stacks up to: {item.MaxStack}", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
        }

        private void ShowGearShopDetail(GearItem item)
        {
            if (_pnlShopDetail == null) return;
            _pnlShopDetail.Controls.Clear();

            int y = 12;
            int w = _pnlShopDetail.Width > 0 ? _pnlShopDetail.Width : 500;

            var lblName = new Label
            {
                Text = item.ItemName, Location = new Point(20, y), Size = new Size(w - 40, 28),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = UITheme.RarityColor(item.Rarity),
                BackColor = Color.Transparent, AutoSize = true, MaximumSize = new Size(w - 40, 0),
            };
            _pnlShopDetail.Controls.Add(lblName);
            y += lblName.Height + 8;

            string materialSuffix = (!item.IsWeapon && !string.IsNullOrEmpty(item.Material))
                ? $"  ·  {item.Material}" : "";
            _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"{item.Rarity}  ·  {item.Slot}{materialSuffix}", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.RarityColor(item.Rarity), ContentAlignment.TopLeft));
            y += 26;

            _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Level Required: {item.LevelRequired}", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 30;

            var div = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) };
            _pnlShopDetail.Controls.Add(div);
            y += 10;

            if (item.Armor > 0)
            {
                _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Armor:  {item.Armor}", 20, y, w - 40, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.TopLeft));
                y += 34;
            }

            if (item.Stats?.Count > 0)
            {
                foreach (var s in item.Stats)
                {
                    if (string.IsNullOrWhiteSpace(s.Stat)) continue;
                    _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"{s.Stat}:  {s.Value}", 20, y, w - 40, 30,
                        new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT, ContentAlignment.TopLeft));
                    y += 34;
                }
            }

            y += 8;
            _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Buy Price: {item.BuyPrice} gold", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_GOLD, ContentAlignment.TopLeft));
            y += 26;
            _pnlShopDetail.Controls.Add(UITheme.MakeLabel($"Sell Price: {item.SellPrice} gold", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 32;

            // ── Equipped comparison ──
            AppendGearComparison(_pnlShopDetail, item, ref y, w);
        }

        private int GetGearStatValue(GearItem item, string statName)
        {
            if (string.Equals(statName, "Armor", StringComparison.OrdinalIgnoreCase))
                return item.Armor;
            var match = item.Stats?.FirstOrDefault(s => string.Equals(s.Stat, statName, StringComparison.OrdinalIgnoreCase));
            return match?.Value ?? 0;
        }

        /// <summary>
        /// Appends a "EQUIPPED IN THIS SLOT" comparison section to the given panel,
        /// showing per-stat deltas (green = gain, red = loss) vs. the currently equipped item
        /// in the same slot. Used by both the shop detail panel and the inventory detail panel.
        /// </summary>
        private void AppendGearComparison(Panel panel, GearItem item, ref int y, int w)
        {
            var div = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) };
            panel.Controls.Add(div);
            y += 10;

            panel.Controls.Add(UITheme.MakeLabel("EQUIPPED IN THIS SLOT", 20, y, w - 40, 24,
                new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
            y += 28;

            var equipped = _run?.Player?.EquippedGear?.FirstOrDefault(e =>
                string.Equals(e.Slot, item.Slot, StringComparison.OrdinalIgnoreCase));

            if (equipped == null)
            {
                panel.Controls.Add(UITheme.MakeLabel("Nothing equipped in this slot", 20, y, w - 40, 28,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
                return;
            }

            var lblEquipName = new Label
            {
                Text = equipped.ItemName, Location = new Point(20, y), Size = new Size(w - 40, 28),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = UITheme.RarityColor(equipped.Rarity),
                BackColor = Color.Transparent, AutoSize = true, MaximumSize = new Size(w - 40, 0),
            };
            panel.Controls.Add(lblEquipName);
            y += lblEquipName.Height + 6;

            // Collect all stat names from both items
            var allStatNames = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (item.Armor > 0 || equipped.Armor > 0) allStatNames.Add("Armor");
            foreach (var s in item.Stats ?? new System.Collections.Generic.List<StatEntry>())
                if (!string.IsNullOrWhiteSpace(s.Stat)) allStatNames.Add(s.Stat);
            foreach (var s in equipped.Stats ?? new System.Collections.Generic.List<StatEntry>())
                if (!string.IsNullOrWhiteSpace(s.Stat)) allStatNames.Add(s.Stat);

            foreach (var statName in allStatNames)
            {
                int newVal = GetGearStatValue(item, statName);
                int equippedVal = GetGearStatValue(equipped, statName);
                int delta = newVal - equippedVal;

                string deltaText = delta == 0 ? "" : (delta > 0 ? $"  (+{delta})" : $"  ({delta})");
                Color deltaColor = delta > 0 ? Color.LimeGreen : (delta < 0 ? Color.Tomato : UITheme.COL_TEXT);

                var row = new Panel { Location = new Point(20, y), Size = new Size(w - 40, 28), BackColor = Color.Transparent };
                var lblStat = new Label
                {
                    Text = $"{statName}:  {newVal}", Location = new Point(0, 0), Size = new Size((int)((w - 40) * 0.65), 28),
                    Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = UITheme.COL_TEXT,
                    BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                };
                var lblDelta = new Label
                {
                    Text = deltaText, Location = new Point((int)((w - 40) * 0.65), 0), Size = new Size((int)((w - 40) * 0.35), 28),
                    Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = deltaColor,
                    BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                };
                row.Controls.Add(lblStat);
                row.Controls.Add(lblDelta);
                panel.Controls.Add(row);
                y += 30;
            }
        }

        private void ShowShopMsg(string msg)
        {
            if (_pnlShopDetail == null) return;
            // Find or create a message label at the bottom of the detail panel
            var existing = _pnlShopDetail.Controls.Find("lblShopMsg", false).FirstOrDefault() as Label;
            if (existing != null)
            {
                existing.Text = msg;
                return;
            }
            var lbl = new Label
            {
                Name = "lblShopMsg",
                Text = msg,
                Location = new Point(20, _pnlShopDetail.Height - 40),
                Size = new Size(_pnlShopDetail.Width - 40, 30),
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = UITheme.COL_GOLD_LIGHT,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
            };
            _pnlShopDetail.Controls.Add(lbl);
        }

        private void ResetShopDetailPanel()
        {
            if (_pnlShopDetail == null) return;
            _pnlShopDetail.Controls.Clear();
            var ph = UITheme.MakeLabel("Click an item\nto view details", 0, 20, _pnlShopDetail.Width, 120,
                new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM, ContentAlignment.TopCenter);
            _pnlShopDetail.Controls.Add(ph);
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
                Size       = new Size(listW, ScreenHeight - 270),
                BackColor  = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlInventoryList);

            // Right-side item detail panel
            _pnlItemDetail = new Panel
            {
                Location  = new Point(ScreenWidth - detailW - margin, 150),
                Size      = new Size(detailW, ScreenHeight - 240),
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
            btnDone.Click += (s, e) =>
            {
                var target = _inventoryReturnScreen ?? _pnlRest;
                if (target == _pnlMainMenu) RefreshMainMenu();
                ShowScreen(target);
            };
            footer.Controls.Add(btnDone);

            return pnl;
        }

        private void RefreshInventory()
        {
            DebugLogger.Log();
            _pnlInventoryList.Controls.Clear();
            if (_run == null) return;

            int y = 0;
            int bagCount = _run.Player.Bag.Count;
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
                var equippedSlotOrder = new[] { "Helm", "Chest", "Gloves", "Pants", "Boots", "Weapon", "Ring" };
                foreach (var g in _run.Player.EquippedGear
                    .OrderBy(g => { int i = System.Array.IndexOf(equippedSlotOrder, g.Slot); return i < 0 ? 99 : i; })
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

            // Consumables in bag
            var consumablesInBag = _run.Player.Bag.OfType<ConsumableItem>()
                .OrderBy(c => c.ItemName).ToList();
            if (consumablesInBag.Count > 0)
            {
                Add(_pnlInventoryList, "CONSUMABLES", 0, y+13, 400, 24,
                    new Font("Segoe UI", 10f, FontStyle.Bold), UITheme.COL_TEXT_DIM);
                y += 28;
                foreach (var c in consumablesInBag)
                    AddConsumableRow(_pnlInventoryList, ref y, c);
                y += 12;
            }

            if (bagCount == 0 && (_run.Player.EquippedGear == null || _run.Player.EquippedGear.Count == 0))
            {
                Add(_pnlInventoryList, "No items in inventory.", 0, y, 600, 30,
                    new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            }
        }

        private void AddConsumableRow(Panel parent, ref int y, ConsumableItem item)
        {
            DebugLogger.Log();
            int rowWidth = parent.Width > 0 ? parent.Width - 4 : 700;

            var row = new Panel
            {
                Location = new Point(0, y), Size = new Size(rowWidth, 50), BackColor = Color.Transparent,
            };

            int nameWidth = (int)(rowWidth * 0.45);
            int infoWidth = (int)(rowWidth * 0.20);
            int btnWidth  = (int)(rowWidth * 0.15);
            int btnUseX   = (int)(rowWidth * 0.68);
            int btnDelX   = (int)(rowWidth * 0.84);

            var potionColor = item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;

            var name = new Label
            {
                Text = item.DisplayName, Location = new Point(0, 6), Size = new Size(nameWidth, 40),
                Font = new Font("Segoe UI", 14f), ForeColor = potionColor,
                BackColor = Color.Transparent, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft,
            };
            name.Click += (s, e) => ShowConsumableDetail(item);
            row.Controls.Add(name);

            string info = item.HealAmount > 0 ? $"+{item.HealAmount} HP" : $"+{item.ManaAmount} Mana";
            var lblInfo = new Label
            {
                Text = info, Location = new Point(nameWidth + 5, 8), Size = new Size(infoWidth, 40),
                Font = new Font("Segoe UI", 12f), ForeColor = UITheme.COL_TEXT_DIM,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            };
            row.Controls.Add(lblInfo);

            var btnUse = UITheme.MakeActionButton("Use", btnUseX, 4, btnWidth, 40,
                UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnUse.Click += (s, e) =>
            {
                InventoryHelper.UseConsumable(_run.Player, item);
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.UseConsumable);
                RefreshInventory();
            };
            row.Controls.Add(btnUse);

            var btnDel = UITheme.MakeActionButton("Delete", btnDelX, 4, btnWidth, 40,
                Color.FromArgb(180, 60, 60), UITheme.COL_PANEL2);
            btnDel.Click += (s, e) =>
            {
                var confirm = MessageBox.Show(
                    $"Delete \"{item.DisplayName}\"?\nThis cannot be undone.",
                    "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirm == DialogResult.Yes)
                {
                    _run.Player.Bag.Remove(item);
                    RefreshInventory();
                }
            };
            row.Controls.Add(btnDel);

            parent.Controls.Add(row);
            y += 36;
        }

        private void ShowConsumableDetail(ConsumableItem item)
        {
            if (_pnlItemDetail == null) return;
            _pnlItemDetail.Controls.Clear();
            int y = 12;
            int w = _pnlItemDetail.Width > 0 ? _pnlItemDetail.Width : 340;

            var potionColor = item.ItemType == ConsumableType.HealthPotion ? UITheme.COL_HP_GREEN : UITheme.COL_MANA_BLUE;

            var lblName = new Label
            {
                Text = item.DisplayName, Location = new Point(20, y), Size = new Size(w - 40, 28),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = potionColor,
                BackColor = Color.Transparent, AutoSize = true, MaximumSize = new Size(w - 40, 0),
            };
            _pnlItemDetail.Controls.Add(lblName);
            y += lblName.Height + 8;

            _pnlItemDetail.Controls.Add(UITheme.MakeLabel(item.Description, 20, y, w - 40, 28,
                new Font("Segoe UI", 11f, FontStyle.Italic), UITheme.COL_TEXT, ContentAlignment.TopLeft));
            y += 30;

            var div = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(10, y), Size = new Size(w - 20, 4) };
            _pnlItemDetail.Controls.Add(div);
            y += 12;

            if (item.HealAmount > 0)
            {
                _pnlItemDetail.Controls.Add(UITheme.MakeLabel($"Heals: {item.HealAmount} HP", 20, y, w - 40, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_HP_GREEN, ContentAlignment.TopLeft));
                y += 34;
            }
            if (item.ManaAmount > 0)
            {
                _pnlItemDetail.Controls.Add(UITheme.MakeLabel($"Restores: {item.ManaAmount} Mana", 20, y, w - 40, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_MANA_BLUE, ContentAlignment.TopLeft));
                y += 34;
            }

            _pnlItemDetail.Controls.Add(UITheme.MakeLabel($"Stack: {item.StackCount} / {item.MaxStack}", 20, y, w - 40, 28,
                new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.TopLeft));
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
            name.MouseEnter += (s, e) => { PlayTooltipSound(); _itemTooltip.Show(tipText, name, 0, name.Height); };
            name.MouseLeave += (s, e) => _itemTooltip.Hide(name);
            slot.MouseEnter += (s, e) => { PlayTooltipSound(); _itemTooltip.Show(tipText, slot, 0, slot.Height); };
            slot.MouseLeave += (s, e) => _itemTooltip.Hide(slot);

            string btnLabel = equipped ? "Unequip" : (item.CanEquip(_run.Player) ? "Equip" : "Can't equip");
            var btnAct = UITheme.MakeActionButton(btnLabel, btnEquipX, 4, btnWidth, 40,
                equipped ? UITheme.COL_TEXT_DIM : UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
            btnAct.Enabled = item.CanEquip(_run.Player) || equipped;
            btnAct.Click += (s, e) =>
            {
                if (equipped) InventoryHelper.UnequipGearItem(_run.Player, item);
                else InventoryHelper.EquipGearItem(_run.Player, item);
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.EquipGear);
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

            // Rarity + slot + material
            string invMaterialSuffix = (!item.IsWeapon && !string.IsNullOrEmpty(item.Material))
                ? $"  ·  {item.Material}" : "";
            var lblMeta = UITheme.MakeLabel($"{item.Rarity}  ·  {item.Slot}{invMaterialSuffix}", 20, y, w - 20, 28,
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
                y += 34;
            }

            // ── Comparison vs. equipped item (bag items only) ──
            if (!item.IsEquipped)
                AppendGearComparison(_pnlItemDetail, item, ref y, w);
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
            var levelAvailable = _allSpells
                .Where(s => s.SpellClass == _run.Player.ClassType && s.UnlockLevel <= _run.Player.Level)
                .OrderBy(s => s.UnlockLevel)
                .ThenBy(s => s.SpellName)
                .ToList();

            var purchased = levelAvailable
                .Where(s => SaveSystem.IsSpellUsableForPlayer(s, _run.Player, _profile))
                .ToList();
            var forSale = levelAvailable
                .Where(s => !SaveSystem.IsSpellUsableForPlayer(s, _run.Player, _profile))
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
            Add(_pnlSpellBookList, "Owned Spells: Equip/Remove while resting",
                0, y, 900, 30, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 30;

            foreach (var spell in purchased)
            {
                bool isEquipped = loadout.Contains(spell);
                AddAvailableSpellRow(_pnlSpellBookList, ref y, spell, isEquipped);
            }

            if (purchased.Count == 0)
            {
                Add(_pnlSpellBookList, "No spells owned yet.", 0, y, 600, 28,
                    new Font("Segoe UI", 10f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
                y += 30;
            }

            if (forSale.Count > 0)
            {
                y += 10;
                Add(_pnlSpellBookList, "Available to Purchase:",
                    0, y, 900, 30, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_GOLD);
                y += 30;

                foreach (var spell in forSale)
                    AddPurchasableSpellRow(_pnlSpellBookList, ref y, spell);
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
        //            ADD PURCHASABLE SPELL ROW
        private void AddPurchasableSpellRow(Panel parent, ref int y, Spell spell)
        {
            DebugLogger.Log();
            int cost = SaveSystem.GetSpellPurchaseCost(spell);

            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(SpellBookAvailableRowW, SpellBookRowH),
                BackColor = Color.FromArgb(20, 20, 40),
            };

            string dmg = spell.Damage.HasValue && spell.Damage > 0 ? $"  [{spell.Damage} dmg]" : "";
            string heal = spell.HealAmount.HasValue && spell.HealAmount > 0 ? $"  [+{spell.HealAmount} HP]" : "";
            string cc = !string.IsNullOrEmpty(spell.CrowdControlEffect) ? $"  [{spell.CrowdControlEffect}]" : "";
            string cd = $"  CD:{spell.Cooldown}t";

            var lbl = new Label
            {
                Text = $"  {spell.SpellName} (Lv {spell.UnlockLevel})" + dmg + heal + cc + cd + $"  — {cost}g",
                Location = new Point(4, 10),
                Size = new Size(700, 30),
                Font = new Font("Segoe UI", 12f),
                ForeColor = UITheme.COL_GOLD,
                BackColor = Color.Transparent,
            };
            row.Controls.Add(lbl);

            bool canAfford = _run.Player.GoldCoins >= cost;
            var btnBuy = UITheme.MakeActionButton($"Buy ({cost}g)",
                SpellBookRowButtonX + (SpellBookArrowBtnW * 2) + (SpellBookBtnGap * 2), SpellBookBtnY,
                SpellBookActionBtnW + 20, SpellBookActionBtnH,
                canAfford ? UITheme.COL_MANA_BLUE : UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnBuy.Enabled = canAfford;

            var sp = spell;
            btnBuy.Click += (s, e) =>
            {
                if (SaveSystem.TryPurchaseSpell(sp, _run.Player, _profile))
                {
                    if (AudioManager.IsInitialized)
                        AudioManager.Instance.PlaySound(SoundRole.PurchaseItem);
                    RefreshSpellBook();
                    ShowEventMessage($"Learned {sp.SpellName}!");
                }
            };
            row.Controls.Add(btnBuy);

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
                (p.ResourceName,  $"{p.Mana} / {p.MaxMana}"),
                ("Armor",         p.Armor.ToString()),
                ("Block",         p.Block.ToString()),
                ("Crit Chance",   $"{(int)Math.Round(p.CritChance * 100)}%  [{p.CritRating} rating]"),
                ("Crit Effect",   $"{p.CritMultiplier:F2}x  [{p.CritEffectRating} rating]"),
                ("Haste",         p.Haste.ToString()),
                ("Versatility",   $"{p.Versatility}  (linear stat)"),
                ("Dodge",         $"{p.DodgeChance * 100:F1}%  [{p.DodgeRating} rating]"),
                ("Parry",         $"{p.ParryChance * 100:F1}%  [{p.ParryRating} rating]"),
                ("Mastery",       $"{p.MasteryRating} rating"),
                ("Hit",           $"{p.HitChance * 100:F1}%  [{p.HitRating} rating]"),
                ("Leech",         $"{p.LeechPercent * 100:F1}%  [{p.Leech} rating]"),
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

            // Play boss battle theme (looping), replaces any other music
            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlayMusic(SoundRole.BossBattleTheme, loop: true);

            var combatForm = new CombatForm();
            combatForm.DevMode = _debugModeEnabled;
            combatForm.LoadSpellsForCombat(_allSpells);
            combatForm.BeginCombat(_run.Player, boss);
            combatForm.ShowDialog(this);

            // Stop boss music after combat ends
            if (AudioManager.IsInitialized)
                AudioManager.Instance.StopMusic();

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
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlayMusic(SoundRole.PlayerDeathSong);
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
                _run = null!;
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
        //  AUDIO SYSTEM
        // ══════════════════════════════════════════════════════════════════

        private void InitializeAudio()
        {
            string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "audio_config.json");
            var audioConfig = AudioConfigLoader.Load(configPath);
            var audioSettings = AudioSettingsStore.Load();
            AudioManager.Initialize(audioConfig, audioSettings);
        }

        private Panel BuildSettingsScreen()
        {
            var pnl = MakeScreenPanel();

            AddTitle(pnl, "SETTINGS", 15);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 100), Size = new Size(ScreenWidth, 4) };
            pnl.Controls.Add(sep);

            int sliderX = 350, sliderW = 600, labelW = 250, pctW = 80;
            int startY = 180, rowH = 80;

            var settings = AudioManager.IsInitialized
                ? AudioManager.Instance.GetCurrentSettings()
                : new AudioSettingsDto();

            AddVolumeRow(pnl, "Master Volume", sliderX, startY, sliderW, labelW, pctW,
                (int)(settings.MasterVolume * 100), v =>
                {
                    if (AudioManager.IsInitialized) AudioManager.Instance.SetMasterVolume(v / 100f);
                });

            AddVolumeRow(pnl, "Music", sliderX, startY + rowH, sliderW, labelW, pctW,
                (int)(settings.MusicVolume * 100), v =>
                {
                    if (AudioManager.IsInitialized) AudioManager.Instance.SetChannelVolume(AudioChannel.Music, v / 100f);
                });

            AddVolumeRow(pnl, "Combat Sounds", sliderX, startY + rowH * 2, sliderW, labelW, pctW,
                (int)(settings.CombatVolume * 100), v =>
                {
                    if (AudioManager.IsInitialized) AudioManager.Instance.SetChannelVolume(AudioChannel.Combat, v / 100f);
                });

            AddVolumeRow(pnl, "UI Sounds", sliderX, startY + rowH * 3, sliderW, labelW, pctW,
                (int)(settings.UIVolume * 100), v =>
                {
                    if (AudioManager.IsInitialized) AudioManager.Instance.SetChannelVolume(AudioChannel.UI, v / 100f);
                });

            var btnBack = UITheme.MakeActionButton("Back", (ScreenWidth - 200) / 2, startY + rowH * 4 + 40, 200, 50,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnBack.Click += (s, e) =>
            {
                // Persist settings on leaving
                if (AudioManager.IsInitialized)
                    AudioSettingsStore.Save(AudioManager.Instance.GetCurrentSettings());
                ShowScreen(_settingsReturnScreen ?? _pnlStartup);
            };
            pnl.Controls.Add(btnBack);

            return pnl;
        }

        private void AddVolumeRow(Panel parent, string label, int sliderX, int y,
            int sliderW, int labelW, int pctW, int initialValue, Action<int> onValueChanged)
        {
            var lbl = UITheme.MakeLabel(label, sliderX - labelW - 20, y + 8, labelW, 30,
                new Font("Segoe UI", 14f), UITheme.COL_TEXT, ContentAlignment.MiddleRight);
            parent.Controls.Add(lbl);

            var pctLabel = UITheme.MakeLabel($"{initialValue}%", sliderX + sliderW + 10, y + 8, pctW, 30,
                new Font("Segoe UI", 14f), UITheme.COL_GOLD, ContentAlignment.MiddleLeft);
            parent.Controls.Add(pctLabel);

            var slider = new TrackBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = initialValue,
                TickFrequency = 10,
                SmallChange = 1,
                LargeChange = 10,
                Location = new Point(sliderX, y),
                Size = new Size(sliderW, 45),
                BackColor = UITheme.COL_BG,
            };
            slider.Scroll += (s, e) =>
            {
                int val = slider.Value;
                pctLabel.Text = $"{val}%";
                onValueChanged(val);
            };
            parent.Controls.Add(slider);
        }

        /// <summary>Adds a general hover sound to a button (for buttons without specific hover sounds).</summary>
        private void WireHoverSound(Button btn)
        {
            btn.MouseEnter += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.ButtonHover);
            };
        }

        /// <summary>Plays the tooltip hover sound with a cooldown to prevent rapid-fire spam.</summary>
        private void PlayTooltipSound()
        {
            if (!AudioManager.IsInitialized) return;
            var now = DateTime.UtcNow;
            if ((now - _lastTooltipSoundTime).TotalMilliseconds >= TooltipSoundCooldownMs)
            {
                _lastTooltipSoundTime = now;
                AudioManager.Instance.PlaySound(SoundRole.TooltipHover);
            }
        }

        /// <summary>Adds a general click sound to a button (for buttons without specific click sounds).</summary>
        private void WireClickSound(Button btn)
        {
            btn.Click += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.MenuButtonClick);
            };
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

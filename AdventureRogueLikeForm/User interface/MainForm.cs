using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using AdventureRogueLikeForm.Screens;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The single persistent game window. All "screens" are Panels managed here;
    /// only one is visible at a time. Screen UI and logic is delegated to screen classes
    /// in the Screens/ folder. This class owns game state and coordinates navigation.
    /// </summary>
    public class MainForm : Form
    {
        // ── Game state ─────────────────────────────────────────────────────
        private GameRun _run = null!;
        private List<Spell> _allSpells = new();
        private ProfileStateDto _profile = new ProfileStateDto();
        private Random _rng => GameRandom.Create("UI:Main");
        private int _activeSaveSlot = 0;
        private bool _debugModeEnabled;
        private string? _lastUnlockedClass;

        // ── Controllers ────────────────────────────────────────────────────
        private readonly ShopController _shopController = new();
        private readonly InventoryController _inventoryController = new();
        private readonly SpellBookController _spellBookController = new();
        private readonly CombatOrchestrator _combatOrchestrator = new();
        private readonly RunFlowController _runFlowController = new();

        // ── Screen objects ─────────────────────────────────────────────────
        private ClassSelectScreen _classSelectScreen = null!;
        private StartupScreen _startupScreen = null!;
        private SaveSlotScreen _saveSlotScreen = null!;
        private MainMenuScreen _mainMenuScreen = null!;
        private PostCombatScreen _postCombatScreen = null!;
        private RestScreen _restScreen = null!;
        private ShopScreen _shopScreen = null!;
        private InventoryScreen _inventoryScreen = null!;
        private SpellBookScreen _spellBookScreen = null!;
        private TalentScreen _talentScreen = null!;
        private CraftScreen _craftScreen = null!;
        private Panel _pnlCraft = null!;
        private Panel _pnlTalents = null!;
        private StatsScreen _statsScreen = null!;
        private BossIntroScreen _bossIntroScreen = null!;
        private RunEndScreen _runEndScreen = null!;
        private SettingsScreen _settingsScreen = null!;
        private MapScreen _mapScreen = null!;

        // ── Screen panels ──────────────────────────────────────────────────
        private Panel _pnlClassSelect = null!;
        private Panel _pnlStartup = null!;
        private Panel _pnlSaveSlots = null!;
        private Panel _pnlMainMenu = null!;
        private Panel _pnlPostCombat = null!;
        private Panel _pnlRest = null!;
        private Panel _pnlShop = null!;
        private Panel _pnlInventory = null!;
        private Panel _pnlSpellBook = null!;
        private Panel _pnlStats = null!;
        private Panel _pnlBossIntro = null!;
        private Panel _pnlRunEnd = null!;
        private Panel _pnlSettings = null!;
        private Panel _pnlMap = null!;

        // Small hero card shown in the top-left corner of the run screens (Phase 7C-5).
        private readonly HeroBar _heroCard = new HeroBar(compact: true) { Location = new System.Drawing.Point(16, 14), Visible = false };

        private Panel? _settingsReturnScreen;
        private Panel? _inventoryReturnScreen;
        // Where Continue after a fight, leaving camp, or backing out of the boss screen goes (the map or the hub).
        private Panel? _postCombatReturn;
        private Panel? _restReturn;
        private bool _restHeals;
        private Panel? _bossReturn;

        private int ScreenWidth => ClientSize.Width > 0 ? ClientSize.Width : 1920;
        private int ScreenHeight => ClientSize.Height > 0 ? ClientSize.Height : 1080;

        private string LegacySaveFilePath =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Saves", "savegame.arlsave.json");
        private string GetSaveFilePath(int slot) =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Saves", $"saveslot{slot}.arlsave.json");

        // ──────────────────────────────────────────────────────────────────
        public MainForm()
        {
            DebugLogger.Log();
            Text = "Adventure Rogue-Like";
            Size = new System.Drawing.Size(1920, 1080);
            BackColor = UITheme.COL_BG;
            ForeColor = UITheme.COL_TEXT;
            Font = new System.Drawing.Font("Segoe UI", 11f);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            KeyPreview = true;
            KeyDown += MainForm_KeyDown;

            LoadGameData();
            InitializeAudio();
            BuildAllScreens();
            UiFit.Apply(this);                 // full screen, text that ignores Windows display scaling
            UiFit.CenterDockedScreens(this);   // bigger screens: keep the 1920x1080 layout centred

            FormClosing += (s, e) => { if (AudioManager.IsInitialized) AudioManager.Instance.Dispose(); };

            TryAutoLoadGame();
            _startupScreen.Refresh(_run != null);
            ShowScreen(_pnlStartup);

            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlayMusic(SoundRole.GameStartSong, loop: true);
        }

        // ══════════════════════════════════════════════════════════════════
        //  INITIALIZATION
        // ══════════════════════════════════════════════════════════════════
        private void LoadGameData()
        {
            DebugLogger.Log();
            try
            {
                string classPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "ClassDefinitions.json");
                ClassDefinitionLoader.LoadFromJson(classPath);
            }
            catch { /* hardcoded fallback will apply */ }

            EnemyAttributes.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "enemy_attributes.json"));

            try
            {
                string spellPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "spells.json");
                _allSpells = SpellLoader.LoadSpellsFromJsonFile(spellPath);
            }
            catch { _allSpells = new List<Spell>(); }

            CraftingLibrary.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "recipes.json"));
            TalentLibrary.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "talents.json"));
            EnemySpellLibrary.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "enemy_spells.json"), _allSpells);
        }

        private void InitializeAudio()
        {
            string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "audio_config.json");
            var audioConfig = AudioConfigLoader.Load(configPath);
            var audioSettings = AudioSettingsStore.Load();
            AudioManager.Initialize(audioConfig, audioSettings);
        }

        private void InitializeComponent() { DebugLogger.Log(); }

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
            PlaceHeroCard(target);
            LayoutAudit.CheckSoon(target, target.GetType().Name + " " + (target.Name ?? ""));
        }

        /// <summary>Moves the hero card onto the screen being shown, if it is one of the run screens.</summary>
        private void PlaceHeroCard(Panel target)
        {
            bool wanted = _run != null && (target == _pnlShop || target == _pnlRest
                || target == _pnlSpellBook || target == _pnlTalents || target == _pnlCraft);
            if (!wanted) { _heroCard.SetRun(null); return; }
            if (_heroCard.Parent != target) target.Controls.Add(_heroCard);
            _heroCard.SetRun(_run);
            _heroCard.BringToFront();
        }

        private void BuildAllScreens()
        {
            DebugLogger.Log();

            // ── Class Select ──────────────────────────────────────────────
            _classSelectScreen = new ClassSelectScreen(_rng);
            _pnlClassSelect = _classSelectScreen.Build();
            _classSelectScreen.OnClassSelected += OnClassSelected;
            _classSelectScreen.OnBack += () =>
            {
                _startupScreen.Refresh(_run != null);
                ShowScreen(_pnlStartup);
            };

            // ── Startup ───────────────────────────────────────────────────
            _startupScreen = new StartupScreen();
            _pnlStartup = _startupScreen.Build(1920);
            _startupScreen.OnContinueRun += () =>
            {
                if (_run == null) return;
                _mainMenuScreen.Refresh(_run, _debugModeEnabled);
                if (AudioManager.IsInitialized) AudioManager.Instance.StopMusic();
                ShowScreen(_pnlMainMenu);
            };
            _startupScreen.OnNewGame += () => ShowSaveSlots(forNewGame: true);
            _startupScreen.OnLoadGame += () => ShowSaveSlots(forNewGame: false);
            _startupScreen.OnOpenSettings += () =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.OpenSettingsMenu);
                _settingsReturnScreen = _pnlStartup;
                ShowScreen(_pnlSettings);
            };

            // ── Save Slots ────────────────────────────────────────────────
            _saveSlotScreen = new SaveSlotScreen(GetSaveFilePath, _allSpells);
            _pnlSaveSlots = _saveSlotScreen.Build(1920);
            _saveSlotScreen.OnBack += () => ShowScreen(_pnlStartup);
            _saveSlotScreen.OnSlotLoaded += (slot, run, profile) =>
            {
                _activeSaveSlot = slot;
                _run = run;
                _profile = profile;
                _mainMenuScreen.Refresh(_run, _debugModeEnabled);
                _startupScreen.Refresh(true);
                if (AudioManager.IsInitialized) AudioManager.Instance.StopMusic();
                ShowScreen(_pnlMainMenu);
                _mainMenuScreen.ShowEventMessage($"📂 Slot {slot} loaded successfully.");
            };
            _saveSlotScreen.OnNewGameInSlot += (slot) =>
            {
                _activeSaveSlot = slot;
                _classSelectScreen.RollChoices();
                ShowScreen(_pnlClassSelect);
            };
            _saveSlotScreen.OnSlotDeleted += (slot, wasActive) =>
            {
                if (wasActive)
                {
                    _run = null!;
                    _activeSaveSlot = 0;
                    _startupScreen.Refresh(false);
                }
            };

            // ── Main Menu ─────────────────────────────────────────────────
            _mainMenuScreen = new MainMenuScreen();
            _pnlMainMenu = _mainMenuScreen.Build(1920, 1080);
            _mainMenuScreen.OnAdventure += DoAdventure;
            _mainMenuScreen.OnRest += DoRest;
            _mainMenuScreen.OnBoss += () =>
            {
                // The boss waits at the end of the map: walk a whole path first.
                if (_run == null) return;
                if (!_run.EnsureMap().AtBossGate) { ShowMap("Walk a whole path to reach the boss."); return; }
                _bossReturn = null;
                ShowBossIntro();
            };
            _mainMenuScreen.OnStats += () =>
            {
                _inventoryReturnScreen = _pnlMainMenu;
                _statsScreen.Show(_run);
                ShowScreen(_pnlStats);
            };
            _mainMenuScreen.OnInventory += () =>
            {
                _inventoryReturnScreen = _pnlMainMenu;
                _inventoryScreen.Show(_run);
                ShowScreen(_pnlInventory);
            };
            _mainMenuScreen.OnSave += SaveCurrentGame;
            _mainMenuScreen.OnReturnToStartup += () =>
            {
                _startupScreen.Refresh(_run != null);
                ShowScreen(_pnlStartup);
            };
            _mainMenuScreen.OnOpenSettings += () =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.OpenSettingsMenu);
                _settingsReturnScreen = _pnlMainMenu;
                ShowScreen(_pnlSettings);
            };
            _mainMenuScreen.OnToggleDevMode += ToggleDevMode;

            // ── Post Combat ───────────────────────────────────────────────
            _postCombatScreen = new PostCombatScreen();
            _pnlPostCombat = _postCombatScreen.Build();
            _postCombatScreen.OnContinue += AfterPostCombat;

            // ── Rest ──────────────────────────────────────────────────────
            _restScreen = new RestScreen();
            _pnlRest = _restScreen.Build();
            _restScreen.OnOpenSpells += () =>
            {
                _spellBookScreen.Show(_run, _allSpells, _profile);
                ShowScreen(_pnlSpellBook);
            };
            _restScreen.OnOpenTalents += () =>
            {
                _talentScreen.Show(_run);
                ShowScreen(_pnlTalents);
            };
            _restScreen.OnOpenInventory += () =>
            {
                _inventoryReturnScreen = _pnlRest;
                _inventoryScreen.Show(_run);
                ShowScreen(_pnlInventory);
            };
            _restScreen.OnOpenCraft += () =>
            {
                _craftScreen.Show(_run);
                ShowScreen(_pnlCraft);
            };
            _restScreen.OnOpenShop += () =>
            {
                _shopScreen.Show(_run, sellMode: false);
                ShowScreen(_pnlShop);
            };
            _restScreen.OnLeave += LeaveRest;

            // ── Shop ──────────────────────────────────────────────────────
            _shopScreen = new ShopScreen(_shopController, _rng);
            _pnlShop = _shopScreen.Build(1920, 1080);
            _shopScreen.OnBack += () => ShowScreen(_pnlRest);

            // ── Inventory ─────────────────────────────────────────────────
            _inventoryScreen = new InventoryScreen(_inventoryController);
            _pnlInventory = _inventoryScreen.Build(1920, 1080);
            _inventoryScreen.OnBack += () =>
            {
                var target = _inventoryReturnScreen ?? _pnlRest;
                if (target == _pnlMainMenu) _mainMenuScreen.Refresh(_run, _debugModeEnabled);
                ShowScreen(target);
            };
            _inventoryScreen.OnCharacter += () =>
            {
                _statsScreen.Show(_run);
                ShowScreen(_pnlStats);
            };

            // ── SpellBook ─────────────────────────────────────────────────
            _spellBookScreen = new SpellBookScreen(_spellBookController);
            _pnlSpellBook = _spellBookScreen.Build();
            _spellBookScreen.OnBack += () => ShowScreen(_pnlRest);
            _spellBookScreen.OnSpellPurchased += (spellName) =>
                _mainMenuScreen.ShowEventMessage($"Learned {spellName}!");

            // ── Talents ───────────────────────────────────────────────────
            _talentScreen = new TalentScreen();
            _pnlTalents = _talentScreen.Build();
            _talentScreen.OnBack += () => ShowScreen(_pnlRest);

            // ── Crafting ──────────────────────────────────────────────────
            _craftScreen = new CraftScreen();
            _pnlCraft = _craftScreen.Build();
            _craftScreen.OnBack += () => ShowScreen(_pnlRest);

            // ── Stats ─────────────────────────────────────────────────────
            _statsScreen = new StatsScreen();
            _pnlStats = _statsScreen.Build();
            // Character and Inventory are two tabs of one sheet: closing either goes back
            // to wherever the sheet was opened from (the hub or camp).
            _statsScreen.OnBack += () =>
            {
                var target = _inventoryReturnScreen ?? _pnlMainMenu;
                if (target == _pnlMainMenu) _mainMenuScreen.Refresh(_run, _debugModeEnabled);
                ShowScreen(target);
            };
            _statsScreen.OnInventory += () =>
            {
                _inventoryScreen.Show(_run);
                ShowScreen(_pnlInventory);
            };

            // ── Boss Intro ────────────────────────────────────────────────
            _bossIntroScreen = new BossIntroScreen();
            _pnlBossIntro = _bossIntroScreen.Build();
            _bossIntroScreen.OnStartFight += StartBossFight;
            _bossIntroScreen.OnBack += () =>
            {
                if (_bossReturn == _pnlMap) ShowMap();
                else ShowScreen(_pnlMainMenu);
            };

            // ── Adventure Map ─────────────────────────────────────────────
            _mapScreen = new MapScreen();
            _pnlMap = _mapScreen.Build();
            _mapScreen.OnBack += () =>
            {
                _mainMenuScreen.Refresh(_run, _debugModeEnabled);
                ShowScreen(_pnlMainMenu);
            };
            _mapScreen.OnNode += PlayMapNode;
            _mapScreen.OnBoss += () =>
            {
                if (_run == null || !_run.EnsureMap().AtBossGate) return;
                _bossReturn = _pnlMap;
                ShowBossIntro();
            };
            _mapScreen.OnLoopBack += LoopBackToNewMap;

            // ── Run End ───────────────────────────────────────────────────
            _runEndScreen = new RunEndScreen();
            _pnlRunEnd = _runEndScreen.Build();
            _runEndScreen.OnStartNewRun += () =>
            {
                _run = null!;
                _lastUnlockedClass = null;
                _classSelectScreen.RollChoices();
                ShowScreen(_pnlClassSelect);
            };

            // ── Settings ─────────────────────────────────────────────────
            _settingsScreen = new SettingsScreen();
            _pnlSettings = _settingsScreen.Build(1920);
            _settingsScreen.OnBack += () => ShowScreen(_settingsReturnScreen ?? _pnlStartup);

            // ── Add all panels to form ────────────────────────────────────
            foreach (var p in new[] {
                _pnlClassSelect, _pnlStartup, _pnlSaveSlots, _pnlMainMenu, _pnlPostCombat,
                _pnlRest, _pnlInventory, _pnlSpellBook, _pnlTalents, _pnlCraft, _pnlStats, _pnlBossIntro,
                _pnlRunEnd, _pnlShop, _pnlSettings, _pnlMap })
            {
                p.Dock = DockStyle.Fill;
                p.Visible = false;
                UiFit.AllowScrollWhenSmall(p);
                Controls.Add(p);
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  GAME FLOW
        // ══════════════════════════════════════════════════════════════════
        private void OnClassSelected(string className)
        {
            DebugLogger.Log();
            _lastUnlockedClass = null;
            _run = _runFlowController.StartNewRun(className, _allSpells, _profile, _classSelectScreen.Seed);
            _run.Player.Name = _classSelectScreen.HeroName;
            _shopController.GenerateInventory(_run, _rng);
            if (_activeSaveSlot >= 1 && _activeSaveSlot <= 3)
            {
                try { SaveSystem.SaveToFile(GetSaveFilePath(_activeSaveSlot), _run, _allSpells, _profile); }
                catch { /* non-fatal on new game start */ }
            }
            _mainMenuScreen.Refresh(_run, _debugModeEnabled);
            _startupScreen.Refresh(true);
            if (AudioManager.IsInitialized) AudioManager.Instance.StopMusic();
            ShowScreen(_pnlMainMenu);
        }

        /// <summary>The hub's Adventure button: open the zone's map.</summary>
        private void DoAdventure()
        {
            DebugLogger.Log();
            if (_run == null) return;
            ShowMap();
        }

        private void ShowMap(string? message = null)
        {
            if (_run == null) return;
            _mapScreen.Show(_run, message);
            ShowScreen(_pnlMap);
        }

        /// <summary>
        /// Go to a stop on the map. Fights start straight away; the stop counts as done only if you win
        /// (run away and you can pick again). Loot, gold and strangers are shown on the map. A campfire
        /// opens camp, which heals you when you leave.
        /// </summary>
        private void PlayMapNode(MapNode node)
        {
            DebugLogger.Log();
            if (_run == null) return;
            var map = _run.EnsureMap();
            if (!map.CanReach(node)) return;

            if (node.Type == MapNodeType.Campfire)
            {
                map.MoveTo(node);
                OpenCamp(_pnlMap, heals: true);
                return;
            }

            var result = AdventureResolver.ResolveNode(node, _run.Player, _run.CurrentBiome);
            switch (result.OutcomeType)
            {
                case AdventureOutcomeType.StandardCombat:
                case AdventureOutcomeType.EliteCombat:
                case AdventureOutcomeType.LegendaryCombat:
                    if (AudioManager.IsInitialized && result.OutcomeType == AdventureOutcomeType.EliteCombat)
                        AudioManager.Instance.PlayMusic(SoundRole.EliteEnemyEnters);
                    _postCombatReturn = _pnlMap;
                    bool? won = StartCombat(result.Enemy, result.IsElite);
                    if (won == true) map.MoveTo(node);
                    else if (won == null) ShowMap("You got away. Pick a stop when you are ready.");
                    break;

                case AdventureOutcomeType.LootFind:
                    map.MoveTo(node);
                    foreach (var item in result.FoundItems)
                        InventoryHelper.TryAddItem(_run.Player, item);
                    _run.Player.GoldCoins += result.Gold;
                    ShowMap($"{result.Message}  " +
                        (result.FoundItems.Count > 0 ? "Found: " + string.Join(", ", result.FoundItems.Select(i => i.ItemName)) + ". " : "") +
                        $"+{result.Gold} gold");
                    break;

                case AdventureOutcomeType.GoldFind:
                    map.MoveTo(node);
                    _run.Player.GoldCoins += result.Gold;
                    ShowMap(result.Message);
                    break;

                default:
                    map.MoveTo(node);
                    ShowMap(result.Message);
                    break;
            }
        }

        /// <summary>
        /// At the end of a path, not ready for the boss: make camp (heal when you leave), then a fresh map
        /// of the same zone to farm.
        /// </summary>
        private void LoopBackToNewMap()
        {
            DebugLogger.Log();
            if (_run == null || !_run.EnsureMap().AtBossGate) return;
            _run.NewMap();
            OpenCamp(_pnlMap, heals: true);
        }

        private void AfterPostCombat()
        {
            var back = _postCombatReturn;
            _postCombatReturn = null;
            if (back == _pnlMap && _run != null) { ShowMap(); return; }
            _mainMenuScreen.Refresh(_run, _debugModeEnabled);
            ShowScreen(_pnlMainMenu);
        }

        /// <summary>
        /// Writes the fight window's size and settings to crash_log.txt when it opens, and again when it
        /// has been shown and painted once. If a fight window ever comes up blank, these lines say how far it got.
        /// </summary>
        private static void LogFightWindow(Form fight)
        {
            string Describe() =>
                $"client {fight.ClientSize.Width}x{fight.ClientSize.Height}, {fight.WindowState}, " +
                $"scroll bars {(fight.AutoScroll ? "on" : "off")}, layout scale {UiFit.Scale:0.00}, window DPI {fight.DeviceDpi}, " +
                $"screen {Screen.PrimaryScreen?.Bounds.Width}x{Screen.PrimaryScreen?.Bounds.Height}, " +
                $"usable {Screen.PrimaryScreen?.WorkingArea.Width}x{Screen.PrimaryScreen?.WorkingArea.Height}";
            CrashLogger.LogHandles("Fight window made: " + Describe());
            fight.Shown += (s, e) => CrashLogger.LogHandles("Fight window shown: " + Describe());
            PaintEventHandler? first = null;
            first = (s, e) => { fight.Paint -= first!; CrashLogger.LogHandles("Fight window painted for the first time"); };
            fight.Paint += first;
        }

        /// <summary>Plays a fight. True = won, false = died, null = ran away.</summary>
        private bool? StartCombat(Enemy enemy, bool isElite)
        {
            DebugLogger.Log();
            // 'using' frees the fight window when we are done with it. A window shown with
            // ShowDialog is only hidden when it closes, so without this every fight's whole
            // screen stayed in memory and the game ran out of Windows handles after a few fights.
            CrashLogger.LogHandles($"Starting fight vs {enemy.Name}");
            using var combatForm = new CombatForm();
            CrashLogger.TrackFightWindow(combatForm);
            combatForm.DevMode = _debugModeEnabled;
            combatForm.LoadSpellsForCombat(_allSpells);
            combatForm.BeginCombat(_run.Player, enemy);
            LogFightWindow(combatForm);
            combatForm.ShowDialog(this);

            var res = combatForm.LastCombatResult;
            if (res == null) return null;

            if (res.Victory)
            {
                var loot = LootTable.GenerateLoot(enemy, _run.Player.Level, isElite, _rng, _run.Player);
                var outcome = _combatOrchestrator.HandleCombatVictory(
                    _run, enemy, isElite, loot, _rng, _shopController.KillsAtLastRefresh);
                if (outcome.ShouldRefreshShop)
                    _shopController.GenerateInventory(_run, _rng);
                _postCombatScreen.Show(_run, _allSpells, enemy, outcome.Loot, outcome.LevelBefore, outcome.LevelAfter, res.CombatLogRtf);
                ShowScreen(_pnlPostCombat);
                return true;
            }
            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlayMusic(SoundRole.PlayerDeathSong);
            ShowRunEnd(false);
            return false;
        }

        /// <summary>The hub's camp button. Camp is always open; it heals only after 3 wins since your last rest.</summary>
        private void DoRest()
        {
            DebugLogger.Log();
            if (_run == null) return;
            OpenCamp(null, heals: _run.CampHealReady);
        }

        /// <summary>Opens camp. <paramref name="returnTo"/> = where Leave Camp goes (null = the hub).</summary>
        private void OpenCamp(Panel? returnTo, bool heals)
        {
            if (_run == null) return;
            _restReturn = returnTo;
            _restHeals = heals;
            _restScreen.Show(heals, Math.Max(0, GameRun.FightsPerCampHeal - _run.KillCounter));
            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlaySound(SoundRole.EnterRestMenu);
            ShowScreen(_pnlRest);
        }

        private void LeaveRest()
        {
            DebugLogger.Log();
            if (_run == null) return;
            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlaySound(SoundRole.LeaveRestMenu);
            bool healed = _restHeals;
            if (healed) _runFlowController.ExecuteRest(_run);
            _restHeals = false;
            var back = _restReturn;
            _restReturn = null;
            if (back == _pnlMap) { ShowMap(healed ? "You rest by the fire and feel better." : null); return; }
            _mainMenuScreen.Refresh(_run, _debugModeEnabled);
            _mainMenuScreen.ShowEventMessage(healed ? "You rest at camp and feel better." : "");
            ShowScreen(_pnlMainMenu);
        }

        private void ShowBossIntro()
        {
            DebugLogger.Log();
            if (_run == null) return;
            _bossIntroScreen.Show(_run);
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

            if (AudioManager.IsInitialized)
                AudioManager.Instance.PlayMusic(SoundRole.BossBattleTheme, loop: true);

            // 'using' frees the fight window when we are done with it. A window shown with
            // ShowDialog is only hidden when it closes, so without this every fight's whole
            // screen stayed in memory and the game ran out of Windows handles after a few fights.
            CrashLogger.LogHandles($"Starting boss fight vs {boss.Name}");
            using var combatForm = new CombatForm();
            CrashLogger.TrackFightWindow(combatForm);
            combatForm.DevMode = _debugModeEnabled;
            combatForm.LoadSpellsForCombat(_allSpells);
            combatForm.BeginCombat(_run.Player, boss);
            combatForm.ShowDialog(this);

            if (AudioManager.IsInitialized) AudioManager.Instance.StopMusic();

            var res = combatForm.LastCombatResult;
            if (res == null) return;

            if (res.Victory)
            {
                var loot = isFinal
                    ? LootTable.GenerateFinalBossLoot(_run.Player.Level, _rng, _run.Player, boss)
                    : LootTable.GenerateBossLoot(_run.Player.Level, _run.WorldBossesDefeated + 1, _rng, _run.Player, boss);
                var outcome = _combatOrchestrator.HandleBossVictory(_run, boss, loot, isFinal);
                _run.Map = null;   // boss down: the next zone (or the final boss) gets a fresh map
                _postCombatReturn = null;
                _lastUnlockedClass = outcome.NewlyUnlockedClass;
                if (outcome.FinalBossDefeated)
                    ShowRunEnd(true);
                else
                {
                    _postCombatScreen.Show(_run, _allSpells, boss, outcome.Loot, outcome.LevelBefore, outcome.LevelAfter);
                    ShowScreen(_pnlPostCombat);
                }
            }
            else
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlayMusic(SoundRole.PlayerDeathSong);
                ShowRunEnd(false);
            }
        }

        private void ShowRunEnd(bool victory)
        {
            DebugLogger.Log();
            if (_run == null) return;
            _runEndScreen.Show(_run, victory, _lastUnlockedClass);
            ShowScreen(_pnlRunEnd);
        }

        // ══════════════════════════════════════════════════════════════════
        //  SAVE / LOAD
        // ══════════════════════════════════════════════════════════════════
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
                SaveSystem.SaveToFile(GetSaveFilePath(_activeSaveSlot), _run, _allSpells, _profile);
                _mainMenuScreen.ShowEventMessage($"💾 Game saved to slot {_activeSaveSlot}.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save game.\n\n{ex.Message}", "Save Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void TryAutoLoadGame()
        {
            DebugLogger.Log();
            try
            {
                string legacyPath = LegacySaveFilePath;
                string slot1Path = GetSaveFilePath(1);
                if (File.Exists(legacyPath) && !File.Exists(slot1Path))
                {
                    string? dir = Path.GetDirectoryName(slot1Path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);
                    File.Copy(legacyPath, slot1Path);
                }
                if (File.Exists(slot1Path))
                {
                    var loaded = SaveSystem.LoadFromFile(slot1Path, _allSpells);
                    _profile = loaded.Profile;
                }
            }
            catch { /* non-fatal */ }
        }

        private void ShowSaveSlots(bool forNewGame)
        {
            _saveSlotScreen.Show(forNewGame, _activeSaveSlot);
            ShowScreen(_pnlSaveSlots);
        }

        // ══════════════════════════════════════════════════════════════════
        //  DEV / DEBUG
        // ══════════════════════════════════════════════════════════════════
        private void ToggleDevMode()
        {
            DebugLogger.Log();
            _debugModeEnabled = !_debugModeEnabled;
            _mainMenuScreen.Refresh(_run, _debugModeEnabled);
        }

        private void MainForm_KeyDown(object? sender, KeyEventArgs e)
        {
            DebugLogger.Log();

            if (e.KeyCode == Keys.Space && _run != null
                && _pnlPostCombat != null && _pnlPostCombat.Visible)
            {
                AfterPostCombat();
                e.Handled = true;
                return;
            }

            if (!_debugModeEnabled || _run == null) return;

            switch (e.KeyCode)
            {
                case Keys.F1:
                    _mainMenuScreen.Refresh(_run, _debugModeEnabled);
                    ShowScreen(_pnlMainMenu);
                    e.Handled = true;
                    break;
                case Keys.F2:
                    OpenCamp(null, heals: true);
                    e.Handled = true;
                    break;
                case Keys.F3:
                    _spellBookScreen.Show(_run, _allSpells, _profile);
                    ShowScreen(_pnlSpellBook);
                    e.Handled = true;
                    break;
                case Keys.F4:
                    _inventoryScreen.Show(_run);
                    ShowScreen(_pnlInventory);
                    e.Handled = true;
                    break;
                case Keys.F5:
                    _statsScreen.Show(_run);
                    ShowScreen(_pnlStats);
                    e.Handled = true;
                    break;
                case Keys.F8:
                    // Dev: walk the map to the boss.
                    var devMap = _run.EnsureMap();
                    while (!devMap.AtBossGate) devMap.MoveTo(devMap.Reachable().First());
                    ShowMap("Dev: walked to the boss.");
                    e.Handled = true;
                    break;
            }
        }
    }
}

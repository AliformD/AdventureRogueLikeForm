using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Listeners;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinTimer = System.Windows.Forms.Timer;


namespace AdventureRogueLikeForm
{
    public partial class CombatForm : Form
    {
        // ── Colours ────────────────────────────────────────────────
        static readonly Color COL_BG = UITheme.COL_BG;   // Classic MMO palette
        static readonly Color COL_PANEL = UITheme.COL_PANEL;   // Classic MMO palette
        static readonly Color COL_PANEL2 = UITheme.COL_PANEL2;   // Classic MMO palette
        static readonly Color COL_BORDER = UITheme.COL_BORDER;   // Classic MMO palette
        static readonly Color COL_GOLD = UITheme.COL_GOLD;   // Classic MMO palette
        static readonly Color COL_GOLD_LIGHT = UITheme.COL_GOLD_LIGHT;   // Classic MMO palette
        static readonly Color COL_TEXT = UITheme.COL_TEXT;   // Classic MMO palette
        static readonly Color COL_TEXT_DIM = UITheme.COL_TEXT_DIM;   // Classic MMO palette
        static readonly Color COL_RED = Color.FromArgb(180, 40, 40);
        static readonly Color COL_RED_LIGHT = Color.FromArgb(231, 76, 60);
        static readonly Color COL_HP_GREEN = Color.FromArgb(39, 174, 96);
        static readonly Color COL_HP_ORANGE = Color.FromArgb(230, 126, 34);
        static readonly Color COL_HP_RED_BAR = Color.FromArgb(192, 57, 43);
        static readonly Color COL_MANA_BLUE = Color.FromArgb(52, 152, 219);
        static readonly Color COL_ENERGY_YEL = Color.FromArgb(243, 156, 18);
        static readonly Color COL_RAGE_RED = Color.FromArgb(192, 57, 43);
        static readonly Color COL_FOCUS_GREEN = Color.FromArgb(46, 204, 113);
        // Conditional spell states
        static readonly Color COL_SPELL_DISABLED = Color.FromArgb(34, 27, 20);
        static readonly Color COL_SPELL_READY     = Color.FromArgb(0, 160, 130);

        // ── Engine & spell data ────────────────────────────────────
        private CombatEngine _engine = new CombatEngine();
        private List<Spell> _allSpells = new();

        /// <summary>When true, the combat engine will emit detailed damage-formula
        /// debug entries into the combat log each turn. Set by MainForm before
        /// calling BeginCombat.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(
            System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool DevMode { get; set; }

        // ── Effect badge tooltip ────────────────────────────────────
        private readonly GameTooltip _effectTooltip = new GameTooltip(9000);

        // ── Enemy card and spell button tooltips ────────────────────
        private readonly GameTooltip _infoTooltip = new GameTooltip();

        // ── UI state ───────────────────────────────────────────────
        /// <summary>True while it is the player's input phase (buttons active).</summary>
        private bool _playerInputEnabled = false;

        /// <summary>Tracks previous conditional-spell-ready state per slot to detect false→true transitions.</summary>
        private readonly bool[] _prevConditionalReady = new bool[6];

        // ── UI Controls ────────────────────────────────────────────
        // Unit frames (portrait, name, bars) and the battlefield with the enemy on it
        private UnitFrame pnlPlayer = null!;
        private UnitFrame pnlEnemy = null!;
        private EnemyStage _stage = null!;
        private FlowLayoutPanel flpPlayerEffects = null!;
        private FlowLayoutPanel flpEnemyEffects = null!;

        // Spell buttons (6 slots)
        private Button[] _spellButtons = new Button[6];
        private Label[] _spellCDLabels = new Label[6];

        // Action buttons
        private Button btnWait = null!, btnFlee = null!, btnNewBattle = null!, btnUseItem = null!;
        private Panel _pnlConsumableMenu = null!;

        // Turn indicator
        private Label lblTurnIndicator = null!;
        private NarrationBox _narration = null!;

        // Combat log
        private RichTextBox rtbLog = null!;

        // Floating combat event notification
        private Label _notifLabel = null!;
        private WinTimer _notifTimer = null!;

        // Screen Size
        private int screenWidth = 1920;
        private int screenHeight = 1080;

        // ──────────────────────────────────────────────────────────
        public CombatForm()
        {
            DebugLogger.Log();
            BuildUI();
            LoadGameData();
            UiFit.Apply(this);                  // full screen, text that ignores Windows display scaling
            UiFit.CenterPlacedControls(this);   // bigger screens: keep the 1920x1080 layout centred
            UiFit.AllowScrollWhenSmall(this);   // smaller screens: scroll instead of cutting off
        }

        /// <summary>
        /// Constructor overload used by AdventureForm. Stores the player character;
        /// call BeginCombat(player, enemy) afterward to start the fight.
        /// </summary>
        public CombatForm(Character player) : this()
        {
            DebugLogger.Log();
            // Player is passed into BeginCombat; store nothing here so the engine
            // initialises cleanly when BeginCombat is called.
            _ = player; // referenced by caller
        }

        // ── Public result (read by caller after ShowDialog) ───────────────
        public CombatResult LastCombatResult { get; private set; } = null!;

        /// <summary>Alias for LastCombatResult, used by AdventureForm.</summary>
        public CombatResult Outcome => LastCombatResult;

        /// <summary>
        /// Allows MainForm to inject its already-loaded spell list so the combat form
        /// doesn't need to read spells.json a second time.
        /// Must be called before BeginCombat().
        /// </summary>
        public void LoadSpellsForCombat(List<Spell> spells)
        {
            DebugLogger.Log();
            if (spells != null && spells.Count > 0)
                _allSpells = spells;
        }

        // ══════════════════════════════════════════════════════════
        //  UI CONSTRUCTION
        // ══════════════════════════════════════════════════════════
        private void BuildUI()
        {
            DebugLogger.Log();
            Text = "Adventure Rogue-Like — Combat";
            Size = new Size(screenWidth, screenHeight);
            BackColor = COL_BG;
            ForeColor = COL_TEXT;
            Font = new Font("Segoe UI", 18f);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            KeyPreview = true;
            KeyDown += CombatForm_KeyDown;

            // Layout: the fight on the left (frames, battlefield, message box, spells, actions),
            // the combat log down the right, like WoW's chat window.
            const int gap = 30, fightW = 1230, logX = gap + fightW + 30;

            // ── Unit frames, with buffs and debuffs underneath ───
            pnlPlayer = new UnitFrame(mirrored: false) { Location = new Point(gap, 20) };
            Controls.Add(pnlPlayer);
            pnlEnemy = new UnitFrame(mirrored: true) { Location = new Point(gap + fightW - UnitFrame.DesignW, 20) };
            Controls.Add(pnlEnemy);

            flpPlayerEffects = new FlowLayoutPanel
            {
                Location = new Point(gap, pnlPlayer.Bottom + 6),
                Size = new Size(UnitFrame.DesignW, 78),
                BackColor = Color.Transparent,
                WrapContents = true,
            };
            Controls.Add(flpPlayerEffects);
            flpEnemyEffects = new FlowLayoutPanel
            {
                Location = new Point(pnlEnemy.Left, pnlEnemy.Bottom + 6),
                Size = new Size(UnitFrame.DesignW, 78),
                BackColor = Color.Transparent,
                WrapContents = true,
                FlowDirection = FlowDirection.RightToLeft,   // the enemy's auras line up from the right, under its portrait
            };
            Controls.Add(flpEnemyEffects);

            // ── Battlefield ──────────────────────────────────────
            _stage = new EnemyStage { Location = new Point(gap, 290), Size = new Size(fightW, 310) };
            Controls.Add(_stage);

            // Whose move it is, and who will act first, across the top of the battlefield.
            lblTurnIndicator = MakeLabel("YOUR TURN", 24, 14, 560, 100,
                UiFonts.Ui(12f), COL_GOLD, ContentAlignment.TopLeft);
            _stage.Controls.Add(lblTurnIndicator);

            // ── Floating combat event notification (Crit, Parry, Dodge, Miss) ────
            _notifLabel = new Label
            {
                Size = new Size(420, 70),
                Location = new Point(40, 110),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = UiFonts.Title(24f),
                ForeColor = COL_GOLD,
                BackColor = Color.Transparent,
                Text = "",
                Visible = false,
            };
            _stage.Controls.Add(_notifLabel);

            _notifTimer = new WinTimer { Interval = 1500 };
            _notifTimer.Tick += (s, e) => { _notifTimer.Stop(); _notifLabel.Visible = false; };

            // Pokémon-style message box under the battlefield (Work Notes 4).
            _narration = new NarrationBox { Location = new Point(gap, _stage.Bottom + 10), Size = new Size(fightW, 130) };
            Controls.Add(_narration);

            // ── Spells: an action bar of 6 slots (keys 1 to 6) ────
            var pnlSpells = new MmoWindow { Location = new Point(gap, _narration.Bottom + 12), Size = new Size(fightW, 200) };
            Controls.Add(pnlSpells);

            int pad = 20, colGap = 12, rowGap = 10;
            int sbW = (fightW - 2 * pad - 2 * colGap) / 3;
            int sbH = (pnlSpells.Height - 2 * pad - rowGap) / 2;
            for (int i = 0; i < 6; i++)
            {
                var btn = MakeSpellButton(pad + (i % 3) * (sbW + colGap), pad + (i / 3) * (sbH + rowGap), sbW, sbH, i);
                pnlSpells.Controls.Add(btn);
                _spellButtons[i] = btn;

                // Cooldown badge sits on the right side of the button, so the spell name stays readable.
                var cdLbl = new Label
                {
                    Size = new Size(170, sbH - 8),
                    Location = new Point(sbW - 180, 4),
                    TextAlign = ContentAlignment.MiddleRight,
                    Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                    ForeColor = COL_RED_LIGHT,
                    BackColor = Color.Transparent,
                    Text = "",
                    Visible = false,
                };
                btn.Controls.Add(cdLbl);
                _spellCDLabels[i] = cdLbl;
            }

            // ── Action buttons: the quiet ones on the left, Flee in red on the right ──
            int actionY = pnlSpells.Bottom + 14, actionW = 230, actionH = 62, actionGap = 15;
            btnWait = MakeActionButton("Wait (Regen)", "wait", MmoButtonStyle.Slate, gap, actionY, actionW, actionH);
            btnWait.Click += (s, e) => DoWait();
            _infoTooltip.SetToolTip(btnWait,
                "Wait\nSkip your turn to catch your breath.\n+10% of max HP\n+35 Energy/Focus, +15% Mana, or +20 Anger\nThe enemy still gets its turn.");
            Controls.Add(btnWait);

            btnUseItem = MakeActionButton("Use Item", "potion", MmoButtonStyle.Slate, gap + actionW + actionGap, actionY, actionW, actionH);
            btnUseItem.Click += (s, e) => ShowConsumableMenu();
            Controls.Add(btnUseItem);

            btnNewBattle = MakeActionButton("New Battle", "swords", MmoButtonStyle.Slate, gap + 2 * (actionW + actionGap), actionY, actionW, actionH);
            btnNewBattle.Click += (s, e) => StartNewBattle();
            Controls.Add(btnNewBattle);

            btnFlee = MakeActionButton("Flee", "flee", MmoButtonStyle.Red, gap + fightW - actionW, actionY, actionW, actionH);
            btnFlee.Click += (s, e) => DoFlee();
            Controls.Add(btnFlee);

            // ── Combat log ────────────────────────────────────────
            var logWin = new MmoWindow("Combat Log") { Location = new Point(logX, 20), Size = new Size(screenWidth - logX - gap, screenHeight - 40) };
            Controls.Add(logWin);
            rtbLog = new RichTextBox
            {
                Location = new Point(24, logWin.ContentTop + 8),
                Size = new Size(logWin.Width - 48, logWin.Height - logWin.ContentTop - 8 - 24),
                BackColor = Color.FromArgb(12, 10, 8),
                ForeColor = COL_TEXT,
                Font = new Font("Segoe UI", 12f),
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical,
            };
            logWin.Controls.Add(rtbLog);
        }

        // ══════════════════════════════════════════════════════════
        //  GAME DATA LOADING
        // ══════════════════════════════════════════════════════════
        private void LoadGameData()
        {
            DebugLogger.Log();
            try
            {
                string spellsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "spells.json");
                _allSpells = SpellLoader.LoadSpellsFromJsonFile(spellsPath);
            }
            catch (Exception ex)
            {
                _allSpells = new List<Spell>();
                LogMessage($"⚠ Could not load spells.json: {ex.Message}", COL_RED_LIGHT);
                LogMessage("   Continuing with empty spell loadout.", COL_TEXT_DIM);
            }
        }

        // ══════════════════════════════════════════════════════════
        //  PUBLIC COMBAT ENTRY POINT
        // ══════════════════════════════════════════════════════════
        /// <summary>
        /// Starts a combat with an externally-supplied player and enemy.
        /// Call this after creating the form, then show it via ShowDialog().
        /// </summary>
        public void BeginCombat(Character player, Enemy enemy)
        {
            DebugLogger.Log();
            rtbLog.Clear();
            Array.Clear(_prevConditionalReady, 0, _prevConditionalReady.Length);

            // Build the spell loadout for this player
            var loadout = (player.EquippedSpells != null && player.EquippedSpells.Count > 0)
                ? player.EquippedSpells
                : _allSpells.Where(s => s.SpellClass == player.ClassType).Take(6).ToList();

            // Hand everything to the engine
            _engine.DevMode = DevMode;
            // Combat sounds are played by the screen, step by step with the animations (PlayBeatAnimations).
            _engine.StartCombat(player, enemy, loadout);

            if (btnNewBattle != null) btnNewBattle.Visible = false;

            UpdateAllUI();
            BuildSpellButtons();

            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);
            LogMessage($"⚔  BATTLE START", COL_GOLD);
            LogMessage($"   {player.Name} ({player.ClassType} Lv.{player.Level}) vs {enemy.Name} (Lv.{enemy.Level})", COL_TEXT);
            if (enemy.IsElite) LogMessage($"   ⚠ ELITE ENEMY!", COL_GOLD_LIGHT);
            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);

            // Pokémon-style rounds: the player always picks first, then speed decides who acts first.
            if (!_engine.PlayerIsFaster)
                LogMessage($"   {enemy.Name} is faster — it will act first unless you use a priority move.", COL_RED_LIGHT);
            else
                LogMessage("   You are faster — you act first each round.", COL_HP_GREEN);
            LogMessage("   Choose your move.", COL_TEXT_DIM);
            SetPlayerInputEnabled(true);
        }

        // ══════════════════════════════════════════════════════════
        //  STANDALONE / DEBUG BATTLE
        // ══════════════════════════════════════════════════════════
        private void StartNewBattle()
        {
            DebugLogger.Log();
            rtbLog.Clear();

            var player = new Character
            {
                Name = "Hero",
                ClassType = "Monk",
                Level = 5,
                Hp = 350,
                MaxHp = 350,
                Mana = 100,
                MaxMana = 100,
                Speed = 72,
                CritRating = 18,
                Armor = 25,
                IsAlive = true,
            };

            var enemy = EnemyGenerator.GenerateEnemy(worldLevel: player.Level, player);

            BeginCombat(player, enemy);
        }

        // ══════════════════════════════════════════════════════════
        //  SPELL BUTTONS
        // ══════════════════════════════════════════════════════════
        private void BuildSpellButtons()
        {
            DebugLogger.Log();
            for (int i = 0; i < 6; i++)
            {
                if (i < _engine.PlayerLoadout.Count)
                {
                    var spell = _engine.PlayerLoadout[i];
                    _spellButtons[i].Text = FormatSpellButtonText(spell);
                    _infoTooltip.SetToolTip(_spellButtons[i], CombatInfo.DescribeSpell(spell, _engine.Player.ResourceName));
                    _spellButtons[i].Tag = i;
                    _spellButtons[i].Visible = true;
                    _spellButtons[i].Enabled = true;
                    _spellCDLabels[i].Text = "";
                    _spellCDLabels[i].Visible = false;
                }
                else
                {
                    _spellButtons[i].Text = "— Empty —";
                    _spellButtons[i].Tag = -1;
                    _spellButtons[i].Enabled = false;
                }
            }
        }

        private string FormatSpellButtonText(Spell spell)
        {
            DebugLogger.Log();
            string dmg = spell.Damage.HasValue && spell.Damage > 0 ? $"  [{spell.Damage} dmg]" : "";
            string heal = spell.HealAmount.HasValue && spell.HealAmount > 0 ? $"  [+{spell.HealAmount} HP]" : "";
            string cc = !string.IsNullOrEmpty(spell.CrowdControlEffect) ? $"  [{spell.CrowdControlEffect}]" : "";
            string resAbbr = GetResourceAbbreviation();
            string cost = spell.ResourceCost > 0 ? $"  [{spell.ResourceCost}{resAbbr}]" : "";
            string cd = spell.Cooldown > 0 ? $"\nCD: {spell.Cooldown} rounds" : "";
            // Show condition hint when the spell has reactive requirements
            string condition = (spell.Conditions != null && spell.Conditions.Count > 0 && !string.IsNullOrEmpty(spell.SpellCondition))
                ? $"\n⚑ {spell.SpellCondition}"
                : "";
            return $"{spell.SpellName}{dmg}{heal}{cost}{cc}{cd}{condition}";
        }

        private void SpellButton_Click(object? sender, EventArgs e)
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;
            if (sender is not Button btn || btn.Tag is not int idx) return;
            if (idx < 0 || idx >= _engine.PlayerLoadout.Count) return;

            RunRound(PlayerAction.Cast(idx));
        }

        // ══════════════════════════════════════════════════════════
        //  WAIT / FLEE
        // ══════════════════════════════════════════════════════════
        private void DoWait()
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;

            RunRound(PlayerAction.Wait());
        }

        private void DoFlee()
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;

            RunRound(PlayerAction.Flee());
        }

        // ══════════════════════════════════════════════════════════
        //  USE CONSUMABLE ITEM
        // ══════════════════════════════════════════════════════════
        private void ShowConsumableMenu()
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;

            var consumables = _engine.Player.Bag.OfType<ConsumableItem>().ToList();

            // Build overlay panel over the combat log area
            if (_pnlConsumableMenu != null)
            {
                Controls.Remove(_pnlConsumableMenu);
                _pnlConsumableMenu.Dispose();
            }

            int menuW = 550;
            int menuX = _stage.Left + (_stage.Width - menuW) / 2;
            int menuY = _stage.Top + 20;
            int menuH = Math.Min(400, 60 + consumables.Count * 48 + 50);

            _pnlConsumableMenu = new Panel
            {
                Location = new Point(menuX, menuY),
                Size = new Size(menuW, menuH),
                BackColor = Color.FromArgb(32, 24, 16),
                BorderStyle = BorderStyle.FixedSingle,
                AutoScroll = true,
            };

            int y = 8;
            var title = new Label
            {
                Text = "🧪  CONSUMABLE ITEMS",
                Location = new Point(10, y), Size = new Size(menuW - 20, 30),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = COL_GOLD, BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
            };
            _pnlConsumableMenu.Controls.Add(title);
            y += 36;

            if (consumables.Count == 0)
            {
                var lblEmpty = new Label
                {
                    Text = "No consumable items in your bag.",
                    Location = new Point(10, y), Size = new Size(menuW - 20, 30),
                    Font = new Font("Segoe UI", 10f, FontStyle.Italic),
                    ForeColor = COL_TEXT_DIM, BackColor = Color.Transparent,
                    TextAlign = ContentAlignment.MiddleCenter,
                };
                _pnlConsumableMenu.Controls.Add(lblEmpty);
                y += 36;
            }
            else
            {
                foreach (var item in consumables)
                {
                    var row = new Panel
                    {
                        Location = new Point(5, y), Size = new Size(menuW - 12, 44),
                        BackColor = Color.Transparent,
                    };

                    var potionColor = item.ItemType == ConsumableType.HealthPotion
                        ? COL_HP_GREEN : GetResourceColor();

                    var lblName = new Label
                    {
                        Text = item.DisplayName,
                        Location = new Point(0, 4), Size = new Size(260, 36),
                        Font = new Font("Segoe UI", 11f), ForeColor = potionColor,
                        BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                    };
                    row.Controls.Add(lblName);

                    string resName = _engine.Player?.ResourceName ?? "Mana";
                    string effect = item.HealAmount > 0 ? $"+{item.HealAmount} HP" : $"+{item.ManaAmount} {resName}";
                    var lblEffect = new Label
                    {
                        Text = effect,
                        Location = new Point(265, 4), Size = new Size(100, 36),
                        Font = new Font("Segoe UI", 10f), ForeColor = COL_TEXT_DIM,
                        BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                    };
                    row.Controls.Add(lblEffect);

                    var capturedItem = item;
                    var btnUse = MakeActionButton("Use", "", MmoButtonStyle.Red, 375, 4, 90, 36);
                    btnUse.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
                    btnUse.Click += (s, e) => DoUseConsumable(capturedItem);
                    row.Controls.Add(btnUse);

                    _pnlConsumableMenu.Controls.Add(row);
                    y += 48;
                }
            }

            // Close button
            var btnClose = MakeActionButton("Close", "x", MmoButtonStyle.Slate, (menuW - 120) / 2, y + 4, 120, 36);
            btnClose.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btnClose.Click += (s, e) => HideConsumableMenu();
            _pnlConsumableMenu.Controls.Add(btnClose);

            Controls.Add(_pnlConsumableMenu);
            _pnlConsumableMenu.BringToFront();
        }

        private void HideConsumableMenu()
        {
            if (_pnlConsumableMenu != null)
            {
                Controls.Remove(_pnlConsumableMenu);
                _pnlConsumableMenu.Dispose();
                _pnlConsumableMenu = null!;
            }
        }

        private void DoUseConsumable(ConsumableItem item)
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;

            HideConsumableMenu();

            // The engine uses the item during your action, in round order.
            RunRound(PlayerAction.UseItem(item));
        }

        // ══════════════════════════════════════════════════════════
        //  ROUND PLAYBACK
        //  The engine resolves the whole round at once. The screen then
        //  plays it back one step ("beat") at a time, so it is easy to follow.
        // ══════════════════════════════════════════════════════════


        private bool _roundPlaying;

        private static SoundRole SoundFor(BeatFx fx) => fx.Kind switch
        {
            FxKind.Heal => SoundRole.PlayerHealed,
            FxKind.Miss => fx.Text == "Dodge" ? SoundRole.PlayerDodge : fx.Text == "Parry" ? SoundRole.PlayerParry : SoundRole.PlayerMiss,
            _ when fx.OnPlayer => fx.Crit ? SoundRole.PlayerHitByCrit : SoundRole.EnemyHitsPlayer,
            _ => fx.Crit ? SoundRole.PlayerCrit : SoundRole.PlayerHit,
        };

        /// <summary>
        /// Plays the sound for one step: the hit's own sound (fire, sword, claw...) for damage,
        /// with the crit sound on top for a crit. Falls back to the plain hit sound if a file is missing.
        /// </summary>
        private static void PlayStepSound(BeatFx fx, HitKind? hit)
        {
            var audio = AudioManager.Instance;
            if (fx.Kind == FxKind.Damage && hit.HasValue)
            {
                var role = HitSounds.SoundFor(hit.Value);
                audio.PlaySound(audio.HasSound(role) ? role : SoundFor(fx));
                if (fx.Crit) audio.PlaySound(fx.OnPlayer ? SoundRole.PlayerHitByCrit : SoundRole.PlayerCrit);
                return;
            }
            audio.PlaySound(SoundFor(fx));
        }

        /// <summary>Floating damage numbers take the colour of the school that hit (red for physical).</summary>
        private static Color DamageColor(HitKind? hit) => hit switch
        {
            HitKind.Fire                      => Color.FromArgb(255, 130, 40),
            HitKind.Frost or HitKind.Water    => Color.FromArgb(110, 190, 255),
            HitKind.Nature                    => Color.FromArgb(120, 220, 80),
            HitKind.Poison                    => Color.FromArgb(150, 230, 60),
            HitKind.Lightning                 => Color.FromArgb(140, 200, 255),
            HitKind.Shadow or HitKind.Curse   => Color.FromArgb(180, 110, 240),
            HitKind.Holy                      => Color.FromArgb(255, 240, 140),
            HitKind.Arcane                    => Color.FromArgb(240, 120, 240),
            _                                 => Color.FromArgb(255, 90, 80),
        };

        /// <summary>Border art for the current enemy (family pattern and elite/boss frame).</summary>
        private EnemyFrameStyle? _enemyFrame;

        /// <summary>The HP values currently on screen, so each step can show what changed.</summary>
        private CombatSnapshot? _shownSnapshot;

        /// <summary>Phase 7D-1: shake, flash and floating numbers for one step of a round.</summary>
        private void PlayBeatAnimations(CombatSnapshot before, CombatSnapshot after, List<LogEntry> entries)
        {
            int playerCount = 0, enemyCount = 0;
            var effects = BeatEffects.For(before, after, entries);
            // What hit (fire, frost, sword, dagger...), for its own sound and number colour (Work Notes 6).
            HitKind? hit = _engine.Player != null && _engine.Enemy != null
                ? HitSounds.FromLog(entries, _engine.Player, _engine.PlayerLoadout, _engine.Enemy)
                : null;
            // One sound per step, in time with what you see (Phase 7D-3).
            if (effects.Count > 0 && AudioManager.IsInitialized)
                PlayStepSound(effects[0], hit);
            foreach (var fx in effects)
            {
                Control card = fx.OnPlayer ? pnlPlayer : _stage;
                // Spread numbers out if one card gets more than one in the same step.
                int offset = (fx.OnPlayer ? playerCount++ : enemyCount++) * 70;
                switch (fx.Kind)
                {
                    case FxKind.Damage:
                        CombatFx.FloatText(card, fx.Text, fx.Crit ? Color.FromArgb(255, 210, 60) : DamageColor(hit), fx.Crit, offset);
                        CombatFx.Shake(card, fx.Crit ? 14 : 7);
                        CombatFx.Flash(card, Color.FromArgb(110, 25, 25));
                        break;
                    case FxKind.Heal:
                        CombatFx.FloatText(card, fx.Text, Color.FromArgb(90, 230, 120), false, offset);
                        CombatFx.Flash(card, Color.FromArgb(20, 80, 40));
                        break;
                    case FxKind.Miss:
                        CombatFx.FloatText(card, fx.Text, Color.FromArgb(190, 190, 200), false, offset);
                        break;
                }
            }
        }

        private void RunRound(PlayerAction action)
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;

            SetPlayerInputEnabled(false);
            _shownSnapshot = _engine.TakeSnapshot(); // what the screen shows before the round
            var result = _engine.ExecuteRound(action);

            if (result.NotEnoughResource)
            {
                // Invalid choice: nothing happened, the player picks again.
                FlushLog(result.Log);
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.SpellButtonUnavailable);
                SetPlayerInputEnabled(true);
                return;
            }

            PlayRound(result);
        }

        /// <summary>
        /// Plays a round one step at a time, like Pokémon (Work Notes 4): the box says what is
        /// happening, then the animation, sound and HP change play, then the result is read out,
        /// with a pause before the next step. Speed comes from Settings → Text speed.
        /// </summary>
        private async void PlayRound(CombatActionResult result)
        {
            _roundPlaying = true;
            lblTurnIndicator.Text = "▶  ROUND IN PROGRESS…";
            lblTurnIndicator.ForeColor = COL_TEXT_DIM;
            _narration.ShowNow("", waitingForPlayer: false);   // start the round with a clean box

            if (result.Beats.Count == 0)
            {
                FlushLog(result.Log);
                FinishRound(result);
                return;
            }

            foreach (var beat in result.Beats)
            {
                var speed = GameplaySettingsStore.Current.TextSpeed;
                var entries = result.Log.GetRange(beat.LogStart, beat.LogCount);
                var lines = Narration.LinesFor(entries);
                FlushLog(entries);

                // 1. Announce ("You cast Frostbolt!")
                if (lines.Count > 0)
                {
                    await _narration.SayAsync(lines[0], speed);
                    if (IsDisposed) return;
                    await Task.Delay(Narration.HoldMs(speed) / 2);
                    if (IsDisposed) return;
                }

                // 2. Animation, sound and the HP bars moving
                if (_shownSnapshot != null) PlayBeatAnimations(_shownSnapshot, beat.Snapshot, entries);
                _shownSnapshot = beat.Snapshot;
                UpdateBarsFromSnapshot(beat.Snapshot);

                // 3. The result ("41 damage dealt to Goblin.")
                foreach (var line in lines.Skip(1))
                {
                    await _narration.SayAsync(line, speed);
                    if (IsDisposed) return;
                    await _narration.HoldAsync(Narration.HoldMs(speed));
                    if (IsDisposed) return;
                }
                if (lines.Count <= 1)
                {
                    await _narration.HoldAsync(lines.Count == 0 ? Narration.HoldMs(speed) / 3 : Narration.HoldMs(speed));
                    if (IsDisposed) return;
                }
            }
            FinishRound(result);
        }

        private void FinishRound(CombatActionResult result)
        {
            _roundPlaying = false;
            UpdateAllUI();

            if (result.Fled)
            {
                if (this.Owner != null || this.Modal)
                {
                    var t = new WinTimer { Interval = 1200 };
                    t.Tick += (s, e2) => { t.Stop(); this.DialogResult = DialogResult.Abort; this.Close(); };
                    t.Start();
                }
                return;
            }

            if (result.CombatEnded)
            {
                HandleCombatEnd(result.Victory, result.Fled);
                return;
            }

            SetPlayerInputEnabled(true);
            UpdateAllUI();
        }

        /// <summary>Updates only the HP and resource bars from a mid-round snapshot.</summary>
        private void UpdateBarsFromSnapshot(CombatSnapshot snap)
        {
            var player = _engine.Player;
            pnlPlayer.SetBars(snap.PlayerHp, snap.PlayerMaxHp, snap.PlayerResource, snap.PlayerMaxResource,
                player?.ResourceName ?? "", GetResourceColor());
            pnlEnemy.SetBars(snap.EnemyHp, snap.EnemyMaxHp, snap.EnemyResource, 100, _engine.Enemy.ResourceName, ResourceColor(_engine.Enemy.ResourceType));
        }

        // ══════════════════════════════════════════════════════════
        //  COMBAT END
        // ══════════════════════════════════════════════════════════
        private void HandleCombatEnd(bool victory, bool fled = false)
        {
            DebugLogger.Log();
            SetPlayerInputEnabled(false);
            UpdateAllUI();

            if (fled) return; // flee already logged and form is closing via timer

            LogMessage($"\n━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);
            if (victory)
            {
                if (AudioManager.IsInitialized) AudioManager.Instance.PlaySound(SoundRole.EnemyDefeated);
                LogMessage($"  ⚔  VICTORY! {_engine.Enemy.Name} has been slain!", COL_GOLD, LogEmphasis.Big);
                _narration.ShowNow($"{_engine.Enemy.Name} was defeated! You win!", waitingForPlayer: false);
            }
            else
            {
                LogMessage($"  ☠  You have been defeated...", COL_RED_LIGHT, LogEmphasis.Big);
                _narration.ShowNow("You have been defeated...", waitingForPlayer: false);
            }
            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);

            if (this.Owner != null || this.Modal)
            {
                var t = new WinTimer { Interval = 1800 };
                t.Tick += (s, e2) => { t.Stop(); CloseCombatResult(victory); };
                t.Start();
            }
            else
            {
                ShowResultOverlay(victory);
            }
        }

        private void CloseCombatResult(bool victory)
        {
            DebugLogger.Log();
            LastCombatResult = new CombatResult
            {
                Victory        = victory,
                DefeatedEnemy  = _engine.Enemy,
                CombatLogRtf   = rtbLog.Rtf,
            };
            this.DialogResult = victory ? DialogResult.OK : DialogResult.Cancel;
            this.Close();
        }

        private void ShowResultOverlay(bool victory)
        {
            DebugLogger.Log();
            string msg = victory
                ? $"⚔ Victory!\n{_engine.Enemy.Name} defeated."
                : "☠ Defeated\nYou have fallen.";
            var res = MessageBox.Show(msg + "\n\nStart a new battle?",
                victory ? "Victory!" : "Defeated",
                MessageBoxButtons.YesNo,
                victory ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (res == DialogResult.Yes)
                StartNewBattle();
        }

        // ══════════════════════════════════════════════════════════
        //  UI UPDATES
        // ══════════════════════════════════════════════════════════

        /// <summary>
        /// Classic WoW level colours: grey (much lower), green (lower), yellow (same),
        /// orange (+1 or +2), red (+3 or more).
        /// </summary>
        private static Color LevelColor(int levelsAboveYou) => levelsAboveYou switch
        {
            <= -5 => Color.FromArgb(150, 150, 150),
            <= -1 => Color.FromArgb(64, 200, 64),
            0     => Color.FromArgb(240, 220, 60),
            <= 2  => Color.FromArgb(255, 140, 30),
            _     => Color.FromArgb(240, 50, 50),
        };
        private void UpdateAllUI()
        {
            DebugLogger.Log();
            if (_engine.Player == null || _engine.Enemy == null) return;

            var player = _engine.Player;
            var enemy = _engine.Enemy;

            // Player frame
            pnlPlayer.SetIdentity(player.Name, UiArt.ClassColor(player.ClassType), player.ClassType, player.Level,
                $"Lv {player.Level}", UiArt.WowYellow);
            pnlPlayer.SetBars(player.Hp, player.MaxHp, player.Mana, player.MaxMana, player.ResourceName, GetResourceColor());
            UpdateEffectBadges(flpPlayerEffects, _engine.PlayerEffects);

            // Enemy frame and the battlefield
            var frame = EnemyFrame.For(enemy);
            if (frame != _enemyFrame) _enemyFrame = frame;
            pnlEnemy.SetIdentity(enemy.Name, Color.FromArgb(255, 110, 90), enemy.Class, enemy.Level, $"Lv {enemy.Level}",
                LevelColor(enemy.Level - player.Level), EnemyStage.TypeIcon(enemy), frame.TierLabel, frame.TierColor);
            pnlEnemy.SetBars(_engine.EnemyCurrentHP, _engine.EnemyMaxHP, _engine.EnemyCurrentResource, 100, _engine.Enemy.ResourceName, ResourceColor(_engine.Enemy.ResourceType));
            pnlEnemy.SetFooter(CombatInfo.EnemyStatLine(enemy) + "  (hover for details)");
            _stage.SetEnemy(enemy, frame);
            string enemyInfo = string.Join("\n", CombatInfo.DescribeEnemy(enemy, _engine.EnemyCurrentHP, _engine.EnemyMaxHP, player.Level));
            foreach (Control c in new Control[] { pnlEnemy, _stage, flpEnemyEffects })
                _infoTooltip.SetToolTip(c, enemyInfo);
            UpdateEffectBadges(flpEnemyEffects, _engine.EnemyEffects);

            UpdateTurnIndicator();

            // Stats line on the player frame, and a gold edge while it's your move
            double hit = CombatStatScaler.Default.GetHitChance(player.Level, player.HitRating, enemy.Level);
            pnlPlayer.SetFooter($"SPD {player.EffectiveSpeed:F0}  ·  HIT {hit * 100:F0}%  ·  CRIT {(int)(player.CritChance * 100)}%  ·  ARMOR {player.Armor}  ·  Enemy SPD {enemy.Spd}");
            pnlPlayer.Active = _playerInputEnabled && _engine.CombatActive;

            // Sync spell cooldown visuals
            UpdateSpellCooldowns();
        }

        /// <summary>The label between the cards: whose move it is, and who will act first.</summary>
        private void UpdateTurnIndicator()
        {
            if (_engine.Player == null || _engine.Enemy == null) return;
            var enemy = _engine.Enemy;
            if (_engine.CombatActive)
            {
                lblTurnIndicator.Text = _playerInputEnabled ? $"CHOOSE YOUR MOVE\n{CombatInfo.DescribeTurnOrder(_engine)}"
                    : _roundPlaying ? "ROUND IN PROGRESS…" : $"{enemy.Name.ToUpper()}'S TURN";
                lblTurnIndicator.ForeColor = _playerInputEnabled ? COL_GOLD : COL_RED_LIGHT;
            }
            else
            {
                lblTurnIndicator.Text = "— COMBAT ENDED —";
                lblTurnIndicator.ForeColor = COL_TEXT_DIM;
            }
        }

        private void UpdateSpellCooldowns()
        {
            for (int i = 0; i < 6; i++)
            {
                if (i >= _engine.PlayerLoadout.Count) continue;

                var spell = _engine.PlayerLoadout[i];
                int cd = _engine.SpellCooldowns[i];
                if (cd > 0)
                {
                    _spellButtons[i].Enabled = false;
                    _spellButtons[i].BackColor = COL_PANEL2;
                    _spellButtons[i].ForeColor = COL_TEXT_DIM;
                    _spellCDLabels[i].Text = cd == 1 ? "⏳ Ready next round" : $"⏳ Ready in {cd} rounds";
                    _spellCDLabels[i].Visible = true;
                }
                else
                {
                    _spellCDLabels[i].Visible = false;
                    _spellCDLabels[i].Text = "";

                    bool canAfford = _engine.Player == null
                        || _engine.Player.Mana >= spell.ResourceCost;

                    bool hasConditions = spell.Conditions != null && spell.Conditions.Count > 0;
                    bool conditionsMet = !hasConditions || (_engine.Enemy != null && _engine.AreConditionsMet(spell, true));

                    if (hasConditions && !conditionsMet)
                    {
                        // Condition not met — grey out; cannot cast
                        _spellButtons[i].Enabled = false;
                        _spellButtons[i].BackColor = COL_SPELL_DISABLED;
                        _spellButtons[i].ForeColor = Color.FromArgb(90, 90, 90);
                    }
                    else if (hasConditions && conditionsMet)
                    {
                        // Condition just became available — highlight teal
                        _spellButtons[i].Enabled = _playerInputEnabled && canAfford;
                        _spellButtons[i].BackColor = COL_SPELL_READY;
                        _spellButtons[i].ForeColor = Color.White;

                        // Play sound on false→true transition — only if player can also afford it
                        if (!_prevConditionalReady[i] && canAfford && AudioManager.IsInitialized)
                            AudioManager.Instance.PlaySound(SoundRole.ConditionalSpellReady);
                    }
                    else
                    {
                        // Normal spell — standard colours
                        _spellButtons[i].Enabled = _playerInputEnabled && canAfford;
                        _spellButtons[i].BackColor = COL_PANEL2;
                        _spellButtons[i].ForeColor = COL_TEXT;
                    }

                    // Track state for next call's transition detection
                    _prevConditionalReady[i] = hasConditions && conditionsMet;
                }
            }
        }

        private void UpdateEffectBadges(FlowLayoutPanel container, List<ActiveEffect> effects)
        {
            DebugLogger.Log();
            AuraBar.Update(container, effects, _effectTooltip);
        }

        /// <summary>Enables or disables all player input controls.
        /// Does NOT affect engine state — the engine owns turn sequencing.</summary>
        private void SetPlayerInputEnabled(bool enabled)
        {
            DebugLogger.Log();
            _playerInputEnabled = enabled;
            if (enabled && _engine.CombatActive && _engine.Player != null && _narration != null)
                _narration.ShowNow($"What will {_engine.Player.Name} do?", waitingForPlayer: true);
            btnWait.Enabled = enabled;
            btnFlee.Enabled = enabled;
            btnUseItem.Enabled = enabled;
            // Spell buttons are re-enabled in UpdateSpellCooldowns if no CD
            foreach (var btn in _spellButtons)
                btn.Enabled = false; // reset; UpdateSpellCooldowns will enable ready ones
            if (enabled)
                UpdateSpellCooldowns();
            UpdateTurnIndicator();
        }

        /// <summary>How a combat log line looks: normal, bold, or big and bold (crits).</summary>
        private enum LogEmphasis { Normal, Bold, Big }

        // Made once from the log's own font and reused, so no new font is made per line.
        private Font? _logBoldFont, _logBigFont;

        private void LogMessage(string text, Color color, LogEmphasis emphasis = LogEmphasis.Normal)
        {
            DebugLogger.Log();
            var baseFont = rtbLog.Font;
            if (_logBoldFont == null)
            {
                _logBoldFont = new Font(baseFont, FontStyle.Bold);
                _logBigFont = new Font(baseFont.FontFamily, baseFont.Size * 1.2f, FontStyle.Bold, baseFont.Unit);
                rtbLog.Disposed += (s, e) => { _logBoldFont?.Dispose(); _logBigFont?.Dispose(); };
            }

            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.SelectionLength = 0;
            rtbLog.SelectionColor = color;
            rtbLog.SelectionFont = emphasis switch
            {
                LogEmphasis.Bold => _logBoldFont,
                LogEmphasis.Big  => _logBigFont,
                _                => baseFont,
            };
            rtbLog.AppendText(text + "\n");
            rtbLog.SelectionColor = rtbLog.ForeColor;
            rtbLog.SelectionFont = baseFont;
            rtbLog.ScrollToCaret();
        }

        /// <summary>
        /// Important lines stand out: crits and crit heals are big and bright,
        /// enemy crits are bold red, control effects and round headers are bold.
        /// </summary>
        private (Color color, LogEmphasis emphasis) LogStyle(LogEntry entry)
        {
            bool crit = entry.Text.Contains("CRITICAL");
            return entry.Level switch
            {
                LogLevel.DamageCrit                => (CritGold, LogEmphasis.Big),
                LogLevel.HealCrit                  => (CritHealGreen, LogEmphasis.Big),
                LogLevel.EnemyAttack when crit     => (EnemyCritRed, LogEmphasis.Bold),
                LogLevel.Parry when crit           => (EnemyCritRed, LogEmphasis.Bold),
                LogLevel.Header or LogLevel.CC     => (LogLevelToColor(entry.Level), LogEmphasis.Bold),
                _ when crit                        => (CritGold, LogEmphasis.Bold),
                _                                  => (LogLevelToColor(entry.Level), LogEmphasis.Normal),
            };
        }

        private static readonly Color CritGold      = Color.FromArgb(255, 215, 90);
        private static readonly Color CritHealGreen = Color.FromArgb(120, 255, 150);
        private static readonly Color EnemyCritRed  = Color.FromArgb(255, 80, 80);

        /// <summary>Write all log entries from an engine result to the combat log.</summary>
        private void FlushLog(List<LogEntry> entries)
        {
            foreach (var entry in entries)
            {
                if (entry.Level == LogLevel.Header && entry.Text.Contains("Round"))
                {
                    LogRoundHeader(entry.Text);
                    continue;
                }
                var (color, emphasis) = LogStyle(entry);
                LogMessage(entry.Text, color, emphasis);

                // Trigger floating notifications for key combat events
                switch (entry.Level)
                {
                    case LogLevel.DamageCrit:
                        ShowCombatNotification("CRITICAL HIT!", COL_GOLD_LIGHT);
                        break;
                    case LogLevel.HealCrit:
                        ShowCombatNotification("CRITICAL HEAL!", CritHealGreen);
                        break;
                    case LogLevel.Miss:
                        ShowCombatNotification("MISS!", COL_TEXT_DIM);
                        break;
                    case LogLevel.Parry:
                        ShowCombatNotification("PARRY!", Color.FromArgb(100, 200, 255));
                        break;
                    case LogLevel.Dodge:
                        ShowCombatNotification("DODGED!", COL_HP_GREEN);
                        break;
                }
            }
        }

        /// <summary>
        /// Each round starts with a gold band across the log ("◆ Round 3"), with a gap above it,
        /// so it's easy to see where one round ends and the next begins.
        /// </summary>
        private void LogRoundHeader(string text)
        {
            string title = text.Replace("═", "").Trim();
            LogMessage("", COL_TEXT);   // the gap above the band (this also makes the bold font)
            // Pad with spaces so the band reaches across the log.
            string band = "  ◆  " + title;
            int spaceW = Math.Max(1, TextRenderer.MeasureText("x x", _logBoldFont).Width - TextRenderer.MeasureText("xx", _logBoldFont).Width);
            int room = rtbLog.ClientSize.Width - TextRenderer.MeasureText(band, _logBoldFont).Width - UiFit.S(30);
            band += new string(' ', Math.Max(0, room / spaceW));

            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.SelectionLength = 0;
            rtbLog.SelectionBackColor = Color.FromArgb(78, 58, 24);
            rtbLog.SelectionColor = UiArt.WowYellow;
            rtbLog.SelectionFont = _logBoldFont;
            rtbLog.AppendText(band + "\n");
            rtbLog.SelectionBackColor = rtbLog.BackColor;
            rtbLog.SelectionColor = rtbLog.ForeColor;
            rtbLog.SelectionFont = rtbLog.Font;
            rtbLog.ScrollToCaret();
        }

        /// <summary>Shows a brief floating notification label over the battlefield for important combat events.</summary>
        private void ShowCombatNotification(string text, Color color)
        {
            _notifTimer.Stop();
            _notifLabel.Text = text;
            _notifLabel.ForeColor = color;
            _notifLabel.Visible = true;
            _notifLabel.BringToFront();
            _notifTimer.Start();
        }

        private Color LogLevelToColor(LogLevel level) => level switch
        {
            LogLevel.Dim => COL_TEXT_DIM,
            LogLevel.Header => COL_GOLD,   // round headers stand out
            LogLevel.Damage => COL_HP_ORANGE,
            LogLevel.DamageCrit => COL_GOLD,
            LogLevel.Heal => COL_HP_GREEN,
            LogLevel.HealCrit => CritHealGreen,
            LogLevel.DoT => Color.FromArgb(220, 100, 80),
            LogLevel.CC => Color.FromArgb(220, 120, 220),
            LogLevel.Miss => COL_TEXT_DIM,
            LogLevel.EnemyAttack => COL_RED_LIGHT,
            LogLevel.Gold => COL_GOLD,
            LogLevel.Mana => COL_MANA_BLUE,
            LogLevel.Resource => GetResourceColor(),
            LogLevel.System => Color.FromArgb(150, 160, 200),   // readable on the dark log
            LogLevel.Parry => Color.FromArgb(100, 200, 255),
            LogLevel.Dodge => COL_HP_GREEN,
            LogLevel.Debug => Color.FromArgb(110, 110, 150),
            _ => COL_TEXT,
        };

        private Color GetResourceColor() => ResourceColor(_engine.Player?.ResourceType);

        /// <summary>Bar colour for a resource: red anger, yellow energy, green focus, blue mana.</summary>
        private static Color ResourceColor(ResourceType? type) => type switch
        {
            ResourceType.Anger => COL_RAGE_RED,
            ResourceType.Energy => COL_ENERGY_YEL,
            ResourceType.Focus => COL_FOCUS_GREEN,
            _ => COL_MANA_BLUE,
        };

        private string GetResourceAbbreviation() => _engine.Player?.ResourceType switch
        {
            ResourceType.Anger => "rg",
            ResourceType.Energy => "en",
            ResourceType.Focus => "fp",
            _ => "mp",
        };

        // ══════════════════════════════════════════════════════════
        //  UI FACTORY HELPERS
        // ══════════════════════════════════════════════════════════
        private Label MakeLabel(string text, int x, int y, int w, int h,
            Font font, Color color, ContentAlignment align)
        {
            DebugLogger.Log();
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = font,
                ForeColor = color,
                BackColor = Color.Transparent,
                TextAlign = align,
            };
        }

        private Button MakeSpellButton(int x, int y, int w, int h, int index)
        {
            DebugLogger.Log();
            // Action-bar slot: wood and gold, key number in the corner, glows on hover.
            var btn = new MmoButton
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = COL_PANEL2,
                ForeColor = COL_TEXT,
                Font = new Font("Segoe UI", 12f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(30, 0, 0, 0),
                Tag = index,
                Text = $"— Slot {index + 1} —",
                KeyNumber = index + 1,
            };
            btn.Click += SpellButton_Click;
            return btn;
        }

        private void InitializeComponent()
        {

        }

        private Button MakeActionButton(string text, string icon, MmoButtonStyle style, int x, int y, int w, int h)
        {
            DebugLogger.Log();
            return new MmoButton
            {
                Text = text,
                IconName = icon,
                Style = style,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = UiFonts.Ui(16f),
            };
        }

        // ══════════════════════════════════════════════════════════
        //  KEYBOARD INPUT
        // ══════════════════════════════════════════════════════════
        private void CombatForm_KeyDown(object? sender, KeyEventArgs e)
        {
            if (!_playerInputEnabled || !_engine.CombatActive) return;

            int slot = e.KeyCode switch
            {
                Keys.D1 or Keys.NumPad1 => 0,
                Keys.D2 or Keys.NumPad2 => 1,
                Keys.D3 or Keys.NumPad3 => 2,
                Keys.D4 or Keys.NumPad4 => 3,
                Keys.D5 or Keys.NumPad5 => 4,
                Keys.D6 or Keys.NumPad6 => 5,
                _ => -1,
            };

            if (slot < 0 || slot >= _engine.PlayerLoadout.Count) return;
            if (!_spellButtons[slot].Enabled) return;

            e.Handled = true;
            _spellButtons[slot].PerformClick();
        }
    }

    // ── Combat result returned to MainForm after ShowDialog() ──────────────
    public class CombatResult
    {
        public bool  Victory       { get; set; }
        public Enemy DefeatedEnemy { get; set; } = null!;
        public string CombatLogRtf { get; set; } = string.Empty;
    }
}

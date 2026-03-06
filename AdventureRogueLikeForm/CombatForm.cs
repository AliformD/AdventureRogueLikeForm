using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLike;
using AdventureRogueLike.Spells;
using AdventureRogueLike.Items;
using WinTimer = System.Windows.Forms.Timer;

namespace AdventureRogueLikeForm
{
    public partial class CombatForm : Form
    {
        // ── Colours ────────────────────────────────────────────────
        static readonly Color COL_BG         = Color.FromArgb(10, 10, 18);
        static readonly Color COL_PANEL      = Color.FromArgb(18, 18, 30);
        static readonly Color COL_PANEL2     = Color.FromArgb(25, 25, 42);
        static readonly Color COL_BORDER     = Color.FromArgb(45, 45, 65);
        static readonly Color COL_GOLD       = Color.FromArgb(200, 169, 81);
        static readonly Color COL_GOLD_LIGHT = Color.FromArgb(240, 208, 120);
        static readonly Color COL_TEXT       = Color.FromArgb(212, 201, 168);
        static readonly Color COL_TEXT_DIM   = Color.FromArgb(110, 100, 85);
        static readonly Color COL_RED        = Color.FromArgb(180, 40, 40);
        static readonly Color COL_RED_LIGHT  = Color.FromArgb(231, 76, 60);
        static readonly Color COL_RED_PANEL  = Color.FromArgb(30, 12, 12);
        static readonly Color COL_BLUE_PANEL = Color.FromArgb(12, 18, 30);
        static readonly Color COL_HP_GREEN   = Color.FromArgb(39, 174, 96);
        static readonly Color COL_HP_ORANGE  = Color.FromArgb(230, 126, 34);
        static readonly Color COL_HP_RED_BAR = Color.FromArgb(192, 57, 43);
        static readonly Color COL_MANA_BLUE  = Color.FromArgb(52, 152, 219);
        static readonly Color COL_ENERGY_YEL = Color.FromArgb(243, 156, 18);
        static readonly Color COL_RAGE_RED   = Color.FromArgb(192, 57, 43);

        // ── Combat constants ───────────────────────────────────────
        private const int    SpellMissThreshold        = 90;    // miss if rng(100) > 90 → 10% miss chance
        private const float  CritEffectCap             = 2.5f;  // max crit multiplier
        private const float  EnemyCritMultiplier       = 1.5f;
        private const int    EnemyCritChance           = 12;    // 12% enemy crit chance
        private const int    EnemyAtkVarianceMin       = -5;
        private const int    EnemyAtkVarianceMax       = 10;
        private const int    EnemyArmorDivisor         = 4;     // player armor reduction vs enemy attacks
        private const int    EnemyResourceRegenPerTurn = 20;
        private const int    PlayerManaRegenOnWait     = 30;
        private const float  PhysicalMitigationCap    = 0.5f;
        private const float  SpellMitigationCap       = 0.35f;
        private const float  ArmorMitigationDivisor   = 300f;

        // ── Game state ─────────────────────────────────────────────
        private Character _player;
        private Enemy _enemy;
        private List<Spell> _allSpells = new();
        private List<Spell> _playerLoadout = new();
        private List<ActiveEffect> _playerEffects = new();
        private List<ActiveEffect> _enemyEffects  = new();
        private int _enemyCurrentHP;
        private int _enemyMaxHP;
        private int _enemyCurrentResource;
        private bool _isPlayerTurn = true;
        private bool _combatActive = false;
        private int _turnCount = 0;
        private Random _rng = new Random();

        // ── UI Controls ────────────────────────────────────────────
        // Player panel
        private Panel    pnlPlayer;
        private Label    lblPlayerName, lblPlayerClass, lblPlayerHP, lblPlayerResource;
        private Panel    pnlPlayerHPBar, pnlPlayerHPFill;
        private Panel    pnlPlayerResBar, pnlPlayerResFill;
        private FlowLayoutPanel flpPlayerEffects;

        // Enemy panel
        private Panel    pnlEnemy;
        private Label    lblEnemyName, lblEnemyClass, lblEnemyHP, lblEnemyResource;
        private Panel    pnlEnemyHPBar, pnlEnemyHPFill;
        private Panel    pnlEnemyResBar, pnlEnemyResFill;
        private FlowLayoutPanel flpEnemyEffects;

        // Spell buttons (6 slots)
        private Button[] _spellButtons = new Button[6];
        private Label[]  _spellCDLabels = new Label[6];

        // Action buttons
        private Button btnWait, btnFlee, btnNewBattle;

        // Turn indicator
        private Label lblTurnIndicator;

        // Combat log
        private RichTextBox rtbLog;

        // Stats strip
        private Label lblStats;

        // ── Simple active effect tracker ───────────────────────────
        private class ActiveEffect
        {
            public string Name;
            public string Type;   // "dot","hot","buff","debuff","cc"
            public int Magnitude;
            public int TurnsLeft;
            public bool IsBuff;
            public ActiveEffect(string name, string type, int mag, int turns, bool isBuff)
            { Name = name; Type = type; Magnitude = mag; TurnsLeft = turns; IsBuff = isBuff; }
        }

        // ──────────────────────────────────────────────────────────
        public CombatForm()
        {
            DebugLogger.Log();
            BuildUI();
            LoadGameData();
            // When run from MainForm, call BeginCombat(player, enemy) after construction.
        }

        /// <summary>
        /// Constructor overload used by AdventureForm. Stores the player character;
        /// call BeginCombat(player, enemy) afterward to start the fight.
        /// </summary>
        public CombatForm(Character player) : this()
        {
            DebugLogger.Log();
            _player = player;
        }

        // ── Public result (read by caller after ShowDialog) ───────────────
        public CombatResult LastCombatResult { get; private set; }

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
            // Form setup
            Text            = "Adventure Rogue-Like — Combat";
            Size            = new Size(1100, 780);
            MinimumSize     = new Size(900, 680);
            BackColor       = COL_BG;
            ForeColor       = COL_TEXT;
            Font            = new Font("Segoe UI", 9f);
            StartPosition   = FormStartPosition.CenterScreen;
            DoubleBuffered  = true;

            // ── Header ───────────────────────────────────────────
            var lblTitle = MakeLabel("⚔  ADVENTURE ROGUE-LIKE", 0, 10, 1100, 28,
                new Font("Segoe UI", 15f, FontStyle.Bold), COL_GOLD, ContentAlignment.MiddleCenter);
            Controls.Add(lblTitle);

            var sep = new Panel { BackColor = COL_BORDER, Location = new Point(0, 44), Size = new Size(1100, 1) };
            Controls.Add(sep);

            // ── Turn indicator ────────────────────────────────────
            lblTurnIndicator = MakeLabel("YOUR TURN", 0, 50, 1100, 22,
                new Font("Segoe UI", 10f, FontStyle.Bold), COL_GOLD, ContentAlignment.MiddleCenter);
            Controls.Add(lblTurnIndicator);

            // ── Battlefield row ───────────────────────────────────
            int battleTop = 78;
            int cardW = 330, cardH = 200;
            int gap = 20;
            int leftX  = gap;
            int rightX = 1100 - gap - cardW;

            pnlPlayer = MakeCombatantPanel(leftX, battleTop, cardW, cardH, false);
            Controls.Add(pnlPlayer);
            BuildPlayerCard(pnlPlayer);

            // VS label
            var lblVS = MakeLabel("VS", leftX + cardW + gap, battleTop + 75, 1100 - 2*(cardW+gap) - 40, 50,
                new Font("Segoe UI", 20f, FontStyle.Bold), COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            Controls.Add(lblVS);

            pnlEnemy = MakeCombatantPanel(rightX, battleTop, cardW, cardH, true);
            Controls.Add(pnlEnemy);
            BuildEnemyCard(pnlEnemy);

            // ── Stats strip ───────────────────────────────────────
            lblStats = MakeLabel("SPD: --  |  CRIT: --%  |  ARMOR: --  |  HIT: --%",
                leftX, battleTop + cardH + 8, cardW, 18,
                new Font("Segoe UI", 8f), COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            Controls.Add(lblStats);

            // ── Spell grid ────────────────────────────────────────
            int spellTop = battleTop + cardH + 35;
            var pnlSpells = new Panel
            {
                Location  = new Point(gap, spellTop),
                Size      = new Size(1100 - gap*2, 170),
                BackColor = COL_PANEL,
                Padding   = new Padding(10),
            };
            DrawBorder(pnlSpells);
            Controls.Add(pnlSpells);

            var spellHeader = MakeLabel("✨  SPELL LOADOUT", 10, 8, 300, 18,
                new Font("Segoe UI", 8f, FontStyle.Bold), COL_GOLD, ContentAlignment.MiddleLeft);
            pnlSpells.Controls.Add(spellHeader);

            int sbW = (pnlSpells.Width - 60) / 3;
            int sbH = 60;
            int[] cols = { 10, 10 + sbW + 10, 10 + (sbW + 10) * 2 };
            int[] rows = { 30, 30 + sbH + 8 };

            for (int i = 0; i < 6; i++)
            {
                int col = i % 3;
                int row = i / 3;
                var btn = MakeSpellButton(cols[col], rows[row], sbW, sbH, i);
                pnlSpells.Controls.Add(btn);
                _spellButtons[i] = btn;

                // Cooldown overlay label
                var cdLbl = new Label
                {
                    Size      = new Size(sbW, sbH),
                    Location  = new Point(cols[col], rows[row]),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                    ForeColor = COL_RED_LIGHT,
                    BackColor = Color.Transparent,
                    Text      = "",
                    Visible   = false,
                };
                pnlSpells.Controls.Add(cdLbl);
                cdLbl.BringToFront();
                _spellCDLabels[i] = cdLbl;
            }

            // ── Action buttons ────────────────────────────────────
            int actionY = spellTop + 178;
            btnWait = MakeActionButton("⏸  Wait (Regen)", gap, actionY, 180, 36, COL_GOLD, COL_PANEL2);
            btnWait.Click += (s, e) => DoWait();
            Controls.Add(btnWait);

            btnFlee = MakeActionButton("↩  Flee", gap + 190, actionY, 130, 36, COL_RED_LIGHT, COL_PANEL2);
            btnFlee.Click += (s, e) => DoFlee();
            Controls.Add(btnFlee);

            btnNewBattle = MakeActionButton("⚔  New Battle", 1100 - gap - 160, actionY, 160, 36, COL_GOLD, COL_PANEL2);
            btnNewBattle.Click += (s, e) => StartNewBattle();
            Controls.Add(btnNewBattle);

            // ── Combat log ────────────────────────────────────────
            int logTop = actionY + 46;
            var logHeader = MakeLabel("📜  COMBAT LOG", gap, logTop, 200, 18,
                new Font("Segoe UI", 8f, FontStyle.Bold), COL_GOLD, ContentAlignment.MiddleLeft);
            Controls.Add(logHeader);

            rtbLog = new RichTextBox
            {
                Location      = new Point(gap, logTop + 20),
                Size          = new Size(1100 - gap*2, 780 - logTop - 46),
                BackColor     = Color.FromArgb(8, 8, 14),
                ForeColor     = COL_TEXT,
                Font          = new Font("Consolas", 9f),
                ReadOnly      = true,
                BorderStyle   = BorderStyle.None,
                ScrollBars    = RichTextBoxScrollBars.Vertical,
                Anchor        = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            };
            Controls.Add(rtbLog);

            // Resize handler to keep spell panel full width
            Resize += (s, e) => {
                pnlSpells.Width   = Width - gap*2 - 16;
                btnNewBattle.Left = Width - gap - 160 - 16;
                rtbLog.Width      = Width - gap*2 - 16;
                lblTitle.Width    = Width - 16;
                lblVS.Width       = Width - 2*(cardW+gap) - 56;
                pnlEnemy.Left     = Width - gap - cardW - 16;
                sep.Width         = Width - 16;
                lblTurnIndicator.Width = Width - 16;
            };
        }

        private void BuildPlayerCard(Panel parent)
        {
            DebugLogger.Log();
            lblPlayerName = MakeLabel("Player", 10, 10, 200, 20,
                new Font("Segoe UI", 11f, FontStyle.Bold), COL_GOLD_LIGHT, ContentAlignment.MiddleLeft);
            parent.Controls.Add(lblPlayerName);

            lblPlayerClass = MakeLabel("Class · Lv.1", 10, 30, 200, 16,
                new Font("Segoe UI", 8f, FontStyle.Italic), COL_TEXT_DIM, ContentAlignment.MiddleLeft);
            parent.Controls.Add(lblPlayerClass);

            // HP bar
            MakeBarRow(parent, "HP", 10, 55, parent.Width - 20, out pnlPlayerHPBar, out pnlPlayerHPFill, out lblPlayerHP, COL_HP_GREEN);

            // Resource bar
            MakeBarRow(parent, "MANA", 10, 85, parent.Width - 20, out pnlPlayerResBar, out pnlPlayerResFill, out lblPlayerResource, COL_MANA_BLUE);

            // Effects
            flpPlayerEffects = new FlowLayoutPanel
            {
                Location    = new Point(10, 115),
                Size        = new Size(parent.Width - 20, 70),
                BackColor   = Color.Transparent,
                AutoSize    = false,
                WrapContents = true,
            };
            parent.Controls.Add(flpPlayerEffects);
        }

        private void BuildEnemyCard(Panel parent)
        {
            DebugLogger.Log();
            lblEnemyName = MakeLabel("Enemy", 10, 10, 200, 20,
                new Font("Segoe UI", 11f, FontStyle.Bold), Color.FromArgb(240, 140, 130), ContentAlignment.MiddleLeft);
            parent.Controls.Add(lblEnemyName);

            lblEnemyClass = MakeLabel("Type · Lv.1", 10, 30, 280, 16,
                new Font("Segoe UI", 8f, FontStyle.Italic), Color.FromArgb(180, 100, 90), ContentAlignment.MiddleLeft);
            parent.Controls.Add(lblEnemyClass);

            MakeBarRow(parent, "HP", 10, 55, parent.Width - 20, out pnlEnemyHPBar, out pnlEnemyHPFill, out lblEnemyHP, COL_HP_RED_BAR);
            MakeBarRow(parent, "ENERGY", 10, 85, parent.Width - 20, out pnlEnemyResBar, out pnlEnemyResFill, out lblEnemyResource, COL_ENERGY_YEL);

            flpEnemyEffects = new FlowLayoutPanel
            {
                Location     = new Point(10, 115),
                Size         = new Size(parent.Width - 20, 70),
                BackColor    = Color.Transparent,
                AutoSize     = false,
                WrapContents = true,
            };
            parent.Controls.Add(flpEnemyEffects);
        }

        // ══════════════════════════════════════════════════════════
        //  GAME DATA LOADING
        // ══════════════════════════════════════════════════════════
        private void LoadGameData()
        {
            DebugLogger.Log();
            try
            {
                string spellsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "spells.json");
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
        //  PUBLIC COMBAT ENTRY POINT (used by MainForm)
        // ══════════════════════════════════════════════════════════
        /// <summary>
        /// Starts a combat with an externally-supplied player and enemy.
        /// Call this after creating Form1, then show it via ShowDialog().
        /// </summary>
        public void BeginCombat(Character player, Enemy enemy)
        {
            DebugLogger.Log();
            rtbLog.Clear();
            _playerEffects.Clear();
            _enemyEffects.Clear();
            _turnCount = 0;

            _player = player;
            _enemy  = enemy;

            // Use player's equipped spells if set; otherwise fall back to class filter
            _playerLoadout = (player.EquippedSpells != null && player.EquippedSpells.Count > 0)
                ? player.EquippedSpells
                : _allSpells.Where(s => s.SpellClass == player.ClassType).Take(6).ToList();

            _enemyMaxHP           = enemy.HP;
            _enemyCurrentHP       = enemy.HP;
            _enemyCurrentResource = 100;
            _isPlayerTurn         = player.Speed >= enemy.Spd;
            _combatActive         = true;

            if (btnNewBattle != null) btnNewBattle.Visible = false;

            UpdateAllUI();
            BuildSpellButtons();

            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);
            LogMessage($"⚔  BATTLE START", COL_GOLD);
            LogMessage($"   {player.Name} ({player.ClassType} Lv.{player.Level}) vs {enemy.Name}", COL_TEXT);
            if (enemy.IsElite) LogMessage($"   ⚠ ELITE ENEMY!", COL_GOLD_LIGHT);
            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);

            if (!_isPlayerTurn)
            {
                LogMessage($"   {enemy.Name} is faster — enemy goes first!", COL_RED_LIGHT);
                SetPlayerInputEnabled(false);
                var t = new WinTimer { Interval = 1200 };
                t.Tick += (s, e2) => { t.Stop(); EnemyTakeTurn(); };
                t.Start();
            }
            else
            {
                LogMessage("   Your speed grants the first move!", COL_HP_GREEN);
                SetPlayerInputEnabled(true);
            }
        }

        // ══════════════════════════════════════════════════════════
        //  BATTLE SETUP  (standalone / debug use)
        // ══════════════════════════════════════════════════════════
        private void StartNewBattle()
        {
            DebugLogger.Log();
            rtbLog.Clear();
            _playerEffects.Clear();
            _enemyEffects.Clear();
            _turnCount = 0;

            // Build player (Monk for now — class selection screen comes later)
            _player = new Character
            {
                Name      = "Hero",
                ClassType = "Monk",
                Level     = 5,
                Hp        = 350, MaxHp   = 350,
                Mana      = 100, MaxMana = 100,
                Speed     = 72,
                Crit      = 0.18f,
                Armor     = 25,
                IsAlive   = true,
            };

            // Load monk spells into loadout (first 6)
            _playerLoadout = _allSpells
                .Where(s => s.SpellClass == "Monk" || s.SpellClass == _player.ClassType)
                .Take(6)
                .ToList();

            // Reset spell cooldowns
            foreach (var s in _playerLoadout)
                s.SpellConnected = false; // repurpose as "on cooldown" flag — we track separately

            // Spawn enemy
            _enemy = EnemyGenerator.GenerateEnemy(worldLevel: _player.Level, _player);
            _enemyMaxHP        = _enemy.HP;
            _enemyCurrentHP    = _enemy.HP;
            _enemyCurrentResource = 100;

            // Determine first turn
            _isPlayerTurn = _player.EffectiveSpeed >= _enemy.Spd;
            _combatActive = true;

            UpdateAllUI();
            BuildSpellButtons();

            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);
            LogMessage($"⚔  BATTLE START", COL_GOLD);
            LogMessage($"   {_player.Name} ({_player.ClassType} Lv.{_player.Level}) vs {_enemy.Name}", COL_TEXT);
            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);

            if (!_isPlayerTurn)
            {
                LogMessage($"   {_enemy.Name} is faster — enemy goes first!", COL_RED_LIGHT);
                SetPlayerInputEnabled(false);
                var t = new WinTimer { Interval = 1200 };
                t.Tick += (s, e) => { t.Stop(); EnemyTakeTurn(); };
                t.Start();
            }
            else
            {
                LogMessage("   Your speed grants the first move!", COL_HP_GREEN);
                SetPlayerInputEnabled(true);
            }
        }

        // ══════════════════════════════════════════════════════════
        //  SPELL BUTTONS
        // ══════════════════════════════════════════════════════════
        private void BuildSpellButtons()
        {
            DebugLogger.Log();
            for (int i = 0; i < 6; i++)
            {
                if (i < _playerLoadout.Count)
                {
                    var spell = _playerLoadout[i];
                    _spellButtons[i].Text    = FormatSpellButtonText(spell);
                    _spellButtons[i].Tag     = i;
                    _spellButtons[i].Visible = true;
                    _spellCDLabels[i].Text   = "";
                    _spellCDLabels[i].Visible = false;
                }
                else
                {
                    _spellButtons[i].Text    = "— Empty —";
                    _spellButtons[i].Tag     = -1;
                    _spellButtons[i].Enabled = false;
                }
            }
        }

        private string FormatSpellButtonText(Spell spell)
        {
            DebugLogger.Log();
            string dmg = spell.Damage.HasValue && spell.Damage > 0
                ? $"  [{spell.Damage} dmg]" : "";
            string heal = spell.HealAmount.HasValue && spell.HealAmount > 0
                ? $"  [+{spell.HealAmount} HP]" : "";
            string cc = !string.IsNullOrEmpty(spell.CrowdControlEffect)
                ? $"  [{spell.CrowdControlEffect}]" : "";
            string cd = spell.Cooldown > 0 ? $"\nCD: {spell.Cooldown}t" : "";
            return $"{spell.SpellName}{dmg}{heal}{cc}{cd}";
        }

        private void SpellButton_Click(object sender, EventArgs e)
        {
            DebugLogger.Log();
            if (!_combatActive || !_isPlayerTurn) return;
            var btn = (Button)sender;
            int idx = (int)btn.Tag;
            if (idx < 0 || idx >= _playerLoadout.Count) return;
            PlayerCastSpell(_playerLoadout[idx], idx);
        }

        // ══════════════════════════════════════════════════════════
        //  COMBAT — PLAYER TURN
        // ══════════════════════════════════════════════════════════
        private void PlayerCastSpell(Spell spell, int slotIndex)
        {
            DebugLogger.Log();
            SetPlayerInputEnabled(false);

            LogMessage($"\n  T{_turnCount + 1} ─── Your turn ───", COL_TEXT_DIM);
            LogMessage($"  ⚡ You cast {spell.SpellName}!", Color.FromArgb(150, 200, 255));

            // Hit check (base 90% — misses if rng > SpellMissThreshold)
            if (_rng.Next(100) > SpellMissThreshold)
            {
                LogMessage("     → Missed!", COL_TEXT_DIM);
            }
            else
            {
                // Damage — Universal formula: BaseDamage + (ScalingModifier × SP or AP)
                if (spell.Damage.HasValue && spell.Damage > 0)
                {
                    bool isPhysical = spell.SpellRange == "Melee";
                    int scalingStat = isPhysical ? _player.AttackPower : _player.SpellPower;
                    int baseDamage = spell.Damage.Value + (int)(spell.ScalingModifier * scalingStat);
                    int dmg = CalculateDamage(baseDamage, _enemy.Def, isPhysical, _player.Block);
                    bool isCrit = _rng.NextDouble() < _player.Crit;
                    if (isCrit)
                    {
                        float critMult = Math.Min(CritEffectCap, _player.CritEffect);
                        dmg = (int)(dmg * critMult);
                    }

                    int hpBefore = _enemyCurrentHP;
                    _enemyCurrentHP = Math.Max(0, _enemyCurrentHP - dmg);
                    string critStr = isCrit ? " ★ CRITICAL!" : "";
                    LogMessage($"     → {dmg} damage dealt to {_enemy.Name}.{critStr}",
                        isCrit ? COL_GOLD : COL_HP_ORANGE);

                    // Leech — overkill healing
                    if (_enemyCurrentHP <= 0 && _player.Leech > 0)
                    {
                        int overkill = dmg - hpBefore; // damage beyond what killed them
                        if (overkill > 0)
                        {
                            int primaryStat = Math.Max(1, Math.Max(_player.Intellect, _player.Strength));
                            float leechRatio = Math.Min(2.0f, _player.Leech / (float)primaryStat);
                            int healing = (int)(overkill * leechRatio);
                            if (healing > 0)
                            {
                                _player.Hp = Math.Min(_player.MaxHp, _player.Hp + healing);
                                LogMessage($"     → Leech: +{healing} HP from overkill damage!", COL_HP_GREEN);
                            }
                        }
                    }
                }

                // Heal
                if (spell.HealAmount.HasValue && spell.HealAmount > 0)
                {
                    int heal = spell.HealAmount.Value;
                    _player.Hp = Math.Min(_player.MaxHp, _player.Hp + heal);
                    LogMessage($"     → You restore {heal} HP.", COL_HP_GREEN);
                }

                // DoT application
                if (spell.IsDamageOverTime && spell.DotDamageDuration.HasValue)
                {
                    int dotDmg = (spell.Damage ?? 10) / (spell.DotDamageDuration.Value);
                    _enemyEffects.Add(new ActiveEffect(
                        $"{spell.SpellName} DoT", "dot", dotDmg,
                        spell.DotDamageDuration.Value, false));
                    LogMessage($"     → {_enemy.Name} is afflicted with {spell.SpellName}! ({dotDmg}/turn × {spell.DotDamageDuration}t)", Color.FromArgb(220, 120, 220));
                }

                // HoT application
                if (spell.IsHealOverTime && spell.HotHealDuration.HasValue && spell.HealAmount.HasValue)
                {
                    int hotHeal = spell.HealAmount.Value / spell.HotHealDuration.Value;
                    _playerEffects.Add(new ActiveEffect(
                        $"{spell.SpellName} HoT", "hot", hotHeal,
                        spell.HotHealDuration.Value, true));
                    LogMessage($"     → Healing over time: +{hotHeal}/turn × {spell.HotHealDuration}t", COL_HP_GREEN);
                }

                // CC
                if (!string.IsNullOrEmpty(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue)
                {
                    _enemyEffects.Add(new ActiveEffect(
                        spell.CrowdControlEffect, "cc", 0,
                        spell.CrowdControlDuration.Value, false));
                    LogMessage($"     → {_enemy.Name} is {spell.CrowdControlEffect} for {spell.CrowdControlDuration}t!", Color.FromArgb(220, 120, 220));
                }
            }

            // Trigger spell cooldown
            if (spell.Cooldown > 0)
                StartSpellCooldown(slotIndex, spell.Cooldown);

            UpdateAllUI();
            CheckCombatEnd();
            if (!_combatActive) return;

            // Tick player effects at the end of the player's phase.
            TickEffects(_playerEffects, true);
            if (!_combatActive) return;

            // Player is Phase 2 when the enemy went first → complete the round.
            if (!_isPlayerTurn) EndOfRound();
            if (!_combatActive) return;

            // Enemy turn after delay
            var t = new WinTimer { Interval = 900 };
            t.Tick += (s, e) => { t.Stop(); EnemyTakeTurn(); };
            t.Start();
        }

        private void StartSpellCooldown(int slotIndex, int turns)
        {
            DebugLogger.Log();
            // Store remaining turns on the button tag as a tuple
            // We'll track with a simple counter in the label
            _spellCDLabels[slotIndex].Text    = $"CD: {turns}t";
            _spellCDLabels[slotIndex].Visible = true;
            _spellButtons[slotIndex].Enabled  = false;
            _spellButtons[slotIndex].Tag      = -turns; // negative = on CD, value = turns left

            // Count down each time player takes a turn
            // Stored in button Tag as negative int
        }

        // ══════════════════════════════════════════════════════════
        //  END OF ROUND  (fires once per full round, at end of Phase 2)
        //  Each entity's effects are already ticked at the end of their
        //  own phase.  This method only advances per-round bookkeeping.
        // ══════════════════════════════════════════════════════════
        private void EndOfRound()
        {
            DebugLogger.Log();
            TickSpellCooldowns();
            _turnCount++;
            UpdateAllUI();
        }

        private void TickSpellCooldowns()
        {
            DebugLogger.Log();
            for (int i = 0; i < _spellButtons.Length; i++)
            {
                if (_spellButtons[i].Tag is int val && val < 0)
                {
                    int remaining = -val - 1;
                    if (remaining <= 0)
                    {
                        // Ready
                        _spellButtons[i].Tag     = i;
                        _spellButtons[i].Enabled = true;
                        _spellCDLabels[i].Visible = false;
                        _spellCDLabels[i].Text    = "";
                    }
                    else
                    {
                        _spellButtons[i].Tag      = -remaining;
                        _spellCDLabels[i].Text    = $"CD: {remaining}t";
                    }
                }
            }
        }

        // ══════════════════════════════════════════════════════════
        //  COMBAT — ENEMY TURN
        // ══════════════════════════════════════════════════════════
        private void EnemyTakeTurn()
        {
            DebugLogger.Log();
            if (!_combatActive) return;

            LogMessage($"\n  T{_turnCount + 1} ─── {_enemy.Name}'s turn ───", Color.FromArgb(180, 80, 80));

            // Check if enemy is stunned
            bool stunned = _enemyEffects.Any(e => e.Type == "cc" &&
                (e.Name == "Stun" || e.Name == "Incapacitate" || e.Name == "Knockdown"));

            if (stunned)
            {
                LogMessage($"  {_enemy.Name} is stunned and cannot act!", Color.FromArgb(220, 120, 220));
            }
            else
            {
                // Dodge check — chance to fully avoid the attack
                if (_rng.NextDouble() < _player.Dodge)
                {
                    LogMessage($"  You dodge {_enemy.Name}'s attack!", COL_HP_GREEN);
                }
                // Parry check — physical attacks only, reduces damage by 50%
                else if (_rng.NextDouble() < _player.Parry)
                {
                    int baseDmg = _enemy.Atk + _rng.Next(EnemyAtkVarianceMin, EnemyAtkVarianceMax);
                    int dmg = Math.Max(1, baseDmg - (_player.Armor / EnemyArmorDivisor));
                    bool isCrit = _rng.Next(100) < EnemyCritChance;
                    if (isCrit) dmg = (int)(dmg * EnemyCritMultiplier);
                    dmg = Math.Max(1, dmg / 2); // parry halves damage

                    _player.Hp = Math.Max(0, _player.Hp - dmg);
                    string critStr = isCrit ? " ★ CRITICAL!" : "";
                    LogMessage($"  You parry {_enemy.Name}'s attack! ({dmg} damage){critStr}", COL_GOLD);
                }
                else
                {
                    // Normal enemy attack
                    int baseDmg = _enemy.Atk + _rng.Next(EnemyAtkVarianceMin, EnemyAtkVarianceMax);
                    int dmg = Math.Max(1, baseDmg - (_player.Armor / EnemyArmorDivisor));
                    bool isCrit = _rng.Next(100) < EnemyCritChance;
                    if (isCrit) dmg = (int)(dmg * EnemyCritMultiplier);

                    _player.Hp = Math.Max(0, _player.Hp - dmg);
                    string critStr = isCrit ? " ★ CRITICAL!" : "";
                    LogMessage($"  ⚡ {_enemy.Name} attacks for {dmg} damage!{critStr}", COL_RED_LIGHT);
                }

                // Regen enemy resource
                _enemyCurrentResource = Math.Min(100, _enemyCurrentResource + EnemyResourceRegenPerTurn);
            }

            UpdateAllUI();
            CheckCombatEnd();
            if (!_combatActive) return;

            // Tick enemy effects at the end of the enemy's phase.
            TickEffects(_enemyEffects, false);
            if (!_combatActive) return;

            // Enemy is Phase 2 when the player went first → complete the round.
            if (_isPlayerTurn) EndOfRound();
            if (!_combatActive) return;

            SetPlayerInputEnabled(true);
        }

        // ══════════════════════════════════════════════════════════
        //  WAIT / FLEE
        // ══════════════════════════════════════════════════════════
        private void DoWait()
        {
            DebugLogger.Log();
            if (!_combatActive || !_isPlayerTurn) return;
            SetPlayerInputEnabled(false);

            _player.Mana = Math.Min(_player.MaxMana, _player.Mana + PlayerManaRegenOnWait);
            LogMessage($"\n  T{_turnCount + 1} ─── Your turn ───", COL_TEXT_DIM);
            LogMessage($"  ⏸  You wait and regenerate {PlayerManaRegenOnWait} mana.", COL_MANA_BLUE);
            UpdateAllUI();

            // Tick player effects at the end of the player's phase.
            TickEffects(_playerEffects, true);
            if (!_combatActive) return;

            // Player is Phase 2 when the enemy went first → complete the round.
            if (!_isPlayerTurn) EndOfRound();
            if (!_combatActive) return;

            var t = new WinTimer { Interval = 700 };
            t.Tick += (s, e) => { t.Stop(); EnemyTakeTurn(); };
            t.Start();
        }

        private void DoFlee()
        {
            DebugLogger.Log();
            if (!_combatActive) return;
            float fleeChance = Math.Clamp(0.4f + (_player.EffectiveSpeed - _enemy.Spd) * 0.01f, 0.15f, 0.75f);
            if (_rng.NextDouble() < fleeChance)
            {
                _combatActive = false;
                LogMessage("\n  ↩  You successfully fled from battle!", COL_HP_GREEN);
                SetPlayerInputEnabled(false);
                UpdateAllUI();
                // Close the dialog after a short pause; LastCombatResult stays null so
                // MainForm treats this as "no result" and returns to the main menu.
                if (this.Owner != null || this.Modal)
                {
                    var t = new WinTimer { Interval = 1200 };
                    t.Tick += (s, e2) => { t.Stop(); this.DialogResult = DialogResult.Abort; this.Close(); };
                    t.Start();
                }
            }
            else
            {
                LogMessage("\n  ↩  You failed to flee!", COL_RED_LIGHT);
                var t = new WinTimer { Interval = 700 };
                t.Tick += (s, e) => { t.Stop(); EnemyTakeTurn(); };
                t.Start();
            }
        }

        // ══════════════════════════════════════════════════════════
        //  EFFECTS TICKING
        // ══════════════════════════════════════════════════════════
        private void TickEffects(List<ActiveEffect> effects, bool affectsPlayer)
        {
            DebugLogger.Log();
            var toRemove = new List<ActiveEffect>();
            foreach (var fx in effects)
            {
                if (fx.Type == "dot")
                {
                    int dot = fx.Magnitude + _rng.Next(-2, 4);
                    dot = Math.Max(1, dot);
                    if (affectsPlayer)
                    {
                        _player.Hp = Math.Max(0, _player.Hp - dot);
                        LogMessage($"  🔥 {fx.Name}: you take {dot} damage. ({_player.Hp}/{_player.MaxHp} HP)", Color.FromArgb(220, 100, 80));
                    }
                    else
                    {
                        _enemyCurrentHP = Math.Max(0, _enemyCurrentHP - dot);
                        LogMessage($"  🔥 {fx.Name}: {_enemy.Name} takes {dot} damage. ({_enemyCurrentHP}/{_enemyMaxHP} HP)", Color.FromArgb(220, 100, 80));
                    }
                }
                else if (fx.Type == "hot")
                {
                    _player.Hp = Math.Min(_player.MaxHp, _player.Hp + fx.Magnitude);
                    LogMessage($"  💚 {fx.Name}: +{fx.Magnitude} HP healed. ({_player.Hp}/{_player.MaxHp} HP)", COL_HP_GREEN);
                }

                fx.TurnsLeft--;
                if (fx.TurnsLeft <= 0)
                    toRemove.Add(fx);
            }
            foreach (var fx in toRemove)
            {
                effects.Remove(fx);
                LogMessage($"  {fx.Name} fades.", COL_TEXT_DIM);
            }

            UpdateAllUI();
            CheckCombatEnd();
        }

        // ══════════════════════════════════════════════════════════
        //  DAMAGE CALCULATION
        // ══════════════════════════════════════════════════════════
        private int CalculateDamage(int baseMin, int armor, bool isPhysical, int block = 0)
        {
            DebugLogger.Log();
            int variance = (int)(baseMin * 0.25f);
            int raw = baseMin + _rng.Next(-variance, variance + 1);
            float reduction;
            if (isPhysical)
            {
                reduction = Math.Min(PhysicalMitigationCap, armor / ArmorMitigationDivisor);
            }
            else
            {
                // Block reduces spell damage
                float blockReduction = block / ArmorMitigationDivisor;
                reduction = Math.Min(SpellMitigationCap, (armor / ArmorMitigationDivisor) + blockReduction);
            }
            return Math.Max(1, (int)(raw * (1f - reduction)));
        }

        // ══════════════════════════════════════════════════════════
        //  COMBAT END CHECK
        // ══════════════════════════════════════════════════════════
        private void CheckCombatEnd()
        {
            DebugLogger.Log();
            if (_enemyCurrentHP <= 0)
            {
                _combatActive = false;
                SetPlayerInputEnabled(false);
                UpdateAllUI();
                LogMessage($"\n━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);
                LogMessage($"  ⚔  VICTORY! {_enemy.Name} has been slain!", COL_GOLD);
                LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);

                // If opened by MainForm as a dialog, close after a short pause
                if (this.Owner != null || this.Modal)
                {
                    var t = new WinTimer { Interval = 1800 };
                    t.Tick += (s, e2) => { t.Stop(); CloseCombatResult(true); };
                    t.Start();
                }
                else
                {
                    ShowResultOverlay(true); // standalone fallback
                }
            }
            else if (_player.Hp <= 0)
            {
                _combatActive = false;
                SetPlayerInputEnabled(false);
                UpdateAllUI();
                LogMessage($"\n━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);
                LogMessage($"  ☠  You have been defeated...", COL_RED_LIGHT);
                LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);

                if (this.Owner != null || this.Modal)
                {
                    var t = new WinTimer { Interval = 1800 };
                    t.Tick += (s, e2) => { t.Stop(); CloseCombatResult(false); };
                    t.Start();
                }
                else
                {
                    ShowResultOverlay(false); // standalone fallback
                }
            }
        }

        private void CloseCombatResult(bool victory)
        {
            DebugLogger.Log();
            LastCombatResult   = new CombatResult { Victory = victory, DefeatedEnemy = _enemy };
            this.DialogResult  = victory ? DialogResult.OK : DialogResult.Cancel;
            this.Close();
        }

        private void ShowResultOverlay(bool victory)
        {
            DebugLogger.Log();
            string msg = victory ? $"⚔ Victory!\n{_enemy.Name} defeated." : "☠ Defeated\nYou have fallen.";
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
        private void UpdateAllUI()
        {
            DebugLogger.Log();
            if (_player == null || _enemy == null) return;

            // Player card
            lblPlayerName.Text  = _player.Name;
            lblPlayerClass.Text = $"{_player.ClassType} · Lv.{_player.Level}";
            UpdateBar(pnlPlayerHPFill, pnlPlayerHPBar, _player.Hp, _player.MaxHp);
            lblPlayerHP.Text    = $"{_player.Hp} / {_player.MaxHp}";
            UpdateBar(pnlPlayerResFill, pnlPlayerResBar, _player.Mana, _player.MaxMana);
            lblPlayerResource.Text = $"{_player.Mana} / {_player.MaxMana}";
            SetBarColor(pnlPlayerHPFill, _player.Hp, _player.MaxHp, false);
            UpdateEffectBadges(flpPlayerEffects, _playerEffects);

            // Enemy card
            lblEnemyName.Text   = _enemy.Name;
            lblEnemyClass.Text  = $"{_enemy.Class} · Lv.{_enemy.Spd} SPD";
            UpdateBar(pnlEnemyHPFill, pnlEnemyHPBar, _enemyCurrentHP, _enemyMaxHP);
            lblEnemyHP.Text     = $"{_enemyCurrentHP} / {_enemyMaxHP}";
            UpdateBar(pnlEnemyResFill, pnlEnemyResBar, _enemyCurrentResource, 100);
            lblEnemyResource.Text = $"{_enemyCurrentResource} / 100";
            UpdateEffectBadges(flpEnemyEffects, _enemyEffects);

            // Turn indicator
            if (_combatActive)
            {
                lblTurnIndicator.Text      = _isPlayerTurn ? "▶  YOUR TURN" : $"▶  {_enemy.Name.ToUpper()}'S TURN";
                lblTurnIndicator.ForeColor = _isPlayerTurn ? COL_GOLD : COL_RED_LIGHT;
            }
            else
            {
                lblTurnIndicator.Text      = "— COMBAT ENDED —";
                lblTurnIndicator.ForeColor = COL_TEXT_DIM;
            }

            // Stats strip
            lblStats.Text = $"SPD: {_player.EffectiveSpeed:F0}  |  CRIT: {(int)(_player.Crit*100)}%  |  ARMOR: {_player.Armor}  |  Enemy SPD: {_enemy.Spd}";

            // Player card border glow
            pnlPlayer.BackColor = _isPlayerTurn && _combatActive ? Color.FromArgb(15, 22, 38) : COL_BLUE_PANEL;
        }

        private void UpdateBar(Panel fill, Panel track, int current, int max)
        {
            DebugLogger.Log();
            if (max <= 0) return;
            float pct = Math.Clamp((float)current / max, 0f, 1f);
            fill.Width = (int)(track.Width * pct);
        }

        private void SetBarColor(Panel fill, int current, int max, bool isEnemy)
        {
            DebugLogger.Log();
            float pct = max > 0 ? (float)current / max : 0;
            fill.BackColor = pct > 0.5f ? COL_HP_GREEN : pct > 0.25f ? COL_HP_ORANGE : COL_HP_RED_BAR;
        }

        private void UpdateEffectBadges(FlowLayoutPanel container, List<ActiveEffect> effects)
        {
            DebugLogger.Log();
            container.Controls.Clear();
            foreach (var fx in effects)
            {
                var badge = new Label
                {
                    Text      = $"{fx.Name} ({fx.TurnsLeft}t)",
                    AutoSize  = true,
                    Padding   = new Padding(4, 2, 4, 2),
                    Font      = new Font("Segoe UI", 7.5f),
                    ForeColor = fx.IsBuff ? COL_HP_GREEN : Color.FromArgb(240, 140, 130),
                    BackColor = fx.IsBuff
                        ? Color.FromArgb(20, 60, 30)
                        : Color.FromArgb(60, 20, 20),
                };
                container.Controls.Add(badge);
            }
        }

        private void SetPlayerInputEnabled(bool enabled)
        {
            DebugLogger.Log();
            _isPlayerTurn = enabled;
            btnWait.Enabled = enabled;
            btnFlee.Enabled = enabled;
            foreach (var btn in _spellButtons)
            {
                // Only enable if not on cooldown
                if (btn.Tag is int v && v >= 0)
                    btn.Enabled = enabled;
            }
        }

        private void LogMessage(string text, Color color)
        {
            DebugLogger.Log();
            rtbLog.SelectionStart  = rtbLog.TextLength;
            rtbLog.SelectionLength = 0;
            rtbLog.SelectionColor  = color;
            rtbLog.AppendText(text + "\n");
            rtbLog.SelectionColor  = rtbLog.ForeColor;
            rtbLog.ScrollToCaret();
        }

        // ══════════════════════════════════════════════════════════
        //  UI FACTORY HELPERS
        // ══════════════════════════════════════════════════════════
        private Panel MakeCombatantPanel(int x, int y, int w, int h, bool isEnemy)
        {
            DebugLogger.Log();
            var p = new Panel
            {
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                BackColor = isEnemy ? COL_RED_PANEL : COL_BLUE_PANEL,
                Padding   = new Padding(8),
            };
            p.Paint += (s, e) => {
                var pen = new Pen(isEnemy ? COL_RED : COL_BORDER, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                pen.Dispose();
            };
            return p;
        }

        private void DrawBorder(Panel p)
        {
            DebugLogger.Log();
            p.Paint += (s, e) => {
                using var pen = new Pen(COL_BORDER, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
        }

        private void MakeBarRow(Panel parent, string labelText, int x, int y, int w,
            out Panel track, out Panel fill, out Label valueLabel, Color fillColor)
        {
            DebugLogger.Log();
            var lbl = new Label
            {
                Text      = labelText,
                Location  = new Point(x, y),
                Size      = new Size(55, 14),
                Font      = new Font("Segoe UI", 7f, FontStyle.Bold),
                ForeColor = COL_TEXT_DIM,
                BackColor = Color.Transparent,
            };
            parent.Controls.Add(lbl);

            int barX = x + 58;
            int barW = w - 58 - 70;

            track = new Panel
            {
                Location  = new Point(barX, y + 1),
                Size      = new Size(barW, 12),
                BackColor = Color.FromArgb(20, 20, 30),
            };
            parent.Controls.Add(track);

            fill = new Panel
            {
                Location  = new Point(0, 0),
                Size      = new Size(barW, 12),
                BackColor = fillColor,
            };
            track.Controls.Add(fill);

            valueLabel = new Label
            {
                Location  = new Point(barX + barW + 6, y),
                Size      = new Size(62, 14),
                Font      = new Font("Segoe UI", 7f),
                ForeColor = COL_TEXT,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
            };
            parent.Controls.Add(valueLabel);
        }

        private Label MakeLabel(string text, int x, int y, int w, int h,
            Font font, Color color, ContentAlignment align)
        {
            DebugLogger.Log();
            return new Label
            {
                Text      = text,
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                Font      = font,
                ForeColor = color,
                BackColor = Color.Transparent,
                TextAlign = align,
            };
        }

        private Button MakeSpellButton(int x, int y, int w, int h, int index)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = COL_PANEL2,
                ForeColor = COL_TEXT,
                Font      = new Font("Segoe UI", 8f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding   = new Padding(6, 0, 0, 0),
                Tag       = index,
                Text      = $"— Slot {index + 1} —",
                Cursor    = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor    = COL_BORDER;
            btn.FlatAppearance.BorderSize     = 1;
            btn.FlatAppearance.MouseOverBackColor  = Color.FromArgb(35, 35, 55);
            btn.FlatAppearance.MouseDownBackColor  = Color.FromArgb(45, 40, 20);
            btn.Click += SpellButton_Click;

            // Gold left border accent via paint
            btn.Paint += (s, e) => {
                using var brush = new SolidBrush(COL_GOLD);
                e.Graphics.FillRectangle(brush, 0, 0, 3, btn.Height);
            };
            return btn;
        }

        private Button MakeActionButton(string text, int x, int y, int w, int h,
            Color borderColor, Color backColor)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Text      = text,
                Location  = new Point(x, y),
                Size      = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = borderColor,
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor    = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor = borderColor;
            btn.FlatAppearance.BorderSize  = 1;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(35, 35, 50);
            return btn;
        }
    }

    // ── Combat result returned to MainForm after ShowDialog() ──────────────
    public class CombatResult
    {
        public bool   Victory       { get; set; }
        public Enemy  DefeatedEnemy { get; set; }
    }
}

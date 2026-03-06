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

        // ── Engine & spell data ────────────────────────────────────
        private CombatEngine _engine = new CombatEngine();
        private List<Spell>  _allSpells = new();

        // ── UI state ───────────────────────────────────────────────
        /// <summary>True while it is the player's input phase (buttons active).</summary>
        private bool _playerInputEnabled = false;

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
        private Button[] _spellButtons   = new Button[6];
        private Label[]  _spellCDLabels  = new Label[6];

        // Action buttons
        private Button btnWait, btnFlee, btnNewBattle;

        // Turn indicator
        private Label lblTurnIndicator;

        // Combat log
        private RichTextBox rtbLog;

        // Stats strip
        private Label lblStats;

        // ──────────────────────────────────────────────────────────
        public CombatForm()
        {
            DebugLogger.Log();
            BuildUI();
            LoadGameData();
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
                Location    = new Point(gap, logTop + 20),
                Size        = new Size(1100 - gap*2, 780 - logTop - 46),
                BackColor   = Color.FromArgb(8, 8, 14),
                ForeColor   = COL_TEXT,
                Font        = new Font("Consolas", 9f),
                ReadOnly    = true,
                BorderStyle = BorderStyle.None,
                ScrollBars  = RichTextBoxScrollBars.Vertical,
                Anchor      = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            };
            Controls.Add(rtbLog);

            Resize += (s, e) => {
                pnlSpells.Width        = Width - gap*2 - 16;
                btnNewBattle.Left      = Width - gap - 160 - 16;
                rtbLog.Width           = Width - gap*2 - 16;
                lblTitle.Width         = Width - 16;
                lblVS.Width            = Width - 2*(cardW+gap) - 56;
                pnlEnemy.Left          = Width - gap - cardW - 16;
                sep.Width              = Width - 16;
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

            MakeBarRow(parent, "HP",   10, 55, parent.Width - 20,
                out pnlPlayerHPBar, out pnlPlayerHPFill, out lblPlayerHP, COL_HP_GREEN);
            MakeBarRow(parent, "MANA", 10, 85, parent.Width - 20,
                out pnlPlayerResBar, out pnlPlayerResFill, out lblPlayerResource, COL_MANA_BLUE);

            flpPlayerEffects = new FlowLayoutPanel
            {
                Location     = new Point(10, 115),
                Size         = new Size(parent.Width - 20, 70),
                BackColor    = Color.Transparent,
                AutoSize     = false,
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

            MakeBarRow(parent, "HP",     10, 55, parent.Width - 20,
                out pnlEnemyHPBar, out pnlEnemyHPFill, out lblEnemyHP, COL_HP_RED_BAR);
            MakeBarRow(parent, "ENERGY", 10, 85, parent.Width - 20,
                out pnlEnemyResBar, out pnlEnemyResFill, out lblEnemyResource, COL_ENERGY_YEL);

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

            // Build the spell loadout for this player
            var loadout = (player.EquippedSpells != null && player.EquippedSpells.Count > 0)
                ? player.EquippedSpells
                : _allSpells.Where(s => s.SpellClass == player.ClassType).Take(6).ToList();

            // Hand everything to the engine
            _engine.StartCombat(player, enemy, loadout);

            if (btnNewBattle != null) btnNewBattle.Visible = false;

            UpdateAllUI();
            BuildSpellButtons();

            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);
            LogMessage($"⚔  BATTLE START", COL_GOLD);
            LogMessage($"   {player.Name} ({player.ClassType} Lv.{player.Level}) vs {enemy.Name}", COL_TEXT);
            if (enemy.IsElite) LogMessage($"   ⚠ ELITE ENEMY!", COL_GOLD_LIGHT);
            LogMessage($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━", COL_BORDER);

            if (!_engine.PlayerGoesFirst)
            {
                LogMessage($"   {enemy.Name} is faster — enemy goes first!", COL_RED_LIGHT);
                SetPlayerInputEnabled(false);
                DelayThenRunEnemy(1200);
            }
            else
            {
                LogMessage("   Your speed grants the first move!", COL_HP_GREEN);
                SetPlayerInputEnabled(true);
            }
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
                    _spellButtons[i].Text    = FormatSpellButtonText(spell);
                    _spellButtons[i].Tag     = i;
                    _spellButtons[i].Visible = true;
                    _spellButtons[i].Enabled = true;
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
            string dmg  = spell.Damage.HasValue    && spell.Damage > 0    ? $"  [{spell.Damage} dmg]"    : "";
            string heal = spell.HealAmount.HasValue && spell.HealAmount > 0 ? $"  [+{spell.HealAmount} HP]" : "";
            string cc   = !string.IsNullOrEmpty(spell.CrowdControlEffect) ? $"  [{spell.CrowdControlEffect}]" : "";
            string mana = spell.ManaCost > 0 ? $"  [{spell.ManaCost}mp]" : "";
            string cd   = spell.Cooldown > 0 ? $"\nCD: {spell.Cooldown}t" : "";
            return $"{spell.SpellName}{dmg}{heal}{mana}{cc}{cd}";
        }

        private void SpellButton_Click(object sender, EventArgs e)
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;
            var btn = (Button)sender;
            int idx = (int)btn.Tag;
            if (idx < 0 || idx >= _engine.PlayerLoadout.Count) return;

            SetPlayerInputEnabled(false);
            var result = _engine.ExecutePlayerSpell(idx);
            FlushLog(result.Log);
            UpdateAllUI();

            if (result.NotEnoughMana)
            {
                SetPlayerInputEnabled(true);  // return the turn; no enemy action
                return;
            }
            if (result.CombatEnded)
            {
                HandleCombatEnd(result.Victory, result.Fled);
                return;
            }
            DelayThenRunEnemy(900);
        }

        // ══════════════════════════════════════════════════════════
        //  WAIT / FLEE
        // ══════════════════════════════════════════════════════════
        private void DoWait()
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;

            SetPlayerInputEnabled(false);
            var result = _engine.ExecutePlayerWait();
            FlushLog(result.Log);
            UpdateAllUI();

            if (result.CombatEnded)
            {
                HandleCombatEnd(result.Victory, result.Fled);
                return;
            }
            DelayThenRunEnemy(700);
        }

        private void DoFlee()
        {
            DebugLogger.Log();
            if (!_playerInputEnabled || !_engine.CombatActive) return;

            var result = _engine.ExecutePlayerFlee();
            FlushLog(result.Log);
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

            // Failed to flee — enemy retaliates
            SetPlayerInputEnabled(false);
            DelayThenRunEnemy(700);
        }

        // ══════════════════════════════════════════════════════════
        //  ENEMY TURN (timer-driven)
        // ══════════════════════════════════════════════════════════
        private void DelayThenRunEnemy(int milliseconds)
        {
            var t = new WinTimer { Interval = milliseconds };
            t.Tick += (s, e) => { t.Stop(); RunEnemyTurn(); };
            t.Start();
        }

        private void RunEnemyTurn()
        {
            DebugLogger.Log();
            if (!_engine.CombatActive) return;

            var result = _engine.ExecuteEnemyTurn();
            FlushLog(result.Log);
            UpdateAllUI();

            if (result.CombatEnded)
            {
                HandleCombatEnd(result.Victory, result.Fled);
                return;
            }

            SetPlayerInputEnabled(true);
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
                LogMessage($"  ⚔  VICTORY! {_engine.Enemy.Name} has been slain!", COL_GOLD);
            }
            else
            {
                LogMessage($"  ☠  You have been defeated...", COL_RED_LIGHT);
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
            LastCombatResult  = new CombatResult { Victory = victory, DefeatedEnemy = _engine.Enemy };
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
        private void UpdateAllUI()
        {
            DebugLogger.Log();
            if (_engine.Player == null || _engine.Enemy == null) return;

            var player = _engine.Player;
            var enemy  = _engine.Enemy;

            // Player card
            lblPlayerName.Text     = player.Name;
            lblPlayerClass.Text    = $"{player.ClassType} · Lv.{player.Level}";
            UpdateBar(pnlPlayerHPFill,  pnlPlayerHPBar,  player.Hp,   player.MaxHp);
            lblPlayerHP.Text       = $"{player.Hp} / {player.MaxHp}";
            UpdateBar(pnlPlayerResFill, pnlPlayerResBar, player.Mana, player.MaxMana);
            lblPlayerResource.Text = $"{player.Mana} / {player.MaxMana}";
            SetBarColor(pnlPlayerHPFill, player.Hp, player.MaxHp);
            UpdateEffectBadges(flpPlayerEffects, _engine.PlayerEffects);

            // Enemy card
            lblEnemyName.Text      = enemy.Name;
            lblEnemyClass.Text     = $"{enemy.Class} · Lv.{enemy.Spd} SPD";
            UpdateBar(pnlEnemyHPFill,  pnlEnemyHPBar,  _engine.EnemyCurrentHP,       _engine.EnemyMaxHP);
            lblEnemyHP.Text        = $"{_engine.EnemyCurrentHP} / {_engine.EnemyMaxHP}";
            UpdateBar(pnlEnemyResFill, pnlEnemyResBar, _engine.EnemyCurrentResource, 100);
            lblEnemyResource.Text  = $"{_engine.EnemyCurrentResource} / 100";
            UpdateEffectBadges(flpEnemyEffects, _engine.EnemyEffects);

            // Turn indicator
            if (_engine.CombatActive)
            {
                lblTurnIndicator.Text      = _playerInputEnabled ? "▶  YOUR TURN" : $"▶  {enemy.Name.ToUpper()}'S TURN";
                lblTurnIndicator.ForeColor = _playerInputEnabled ? COL_GOLD : COL_RED_LIGHT;
            }
            else
            {
                lblTurnIndicator.Text      = "— COMBAT ENDED —";
                lblTurnIndicator.ForeColor = COL_TEXT_DIM;
            }

            // Stats strip
            lblStats.Text = $"SPD: {player.EffectiveSpeed:F0}  |  CRIT: {(int)(player.Crit*100)}%  |  ARMOR: {player.Armor}  |  Enemy SPD: {enemy.Spd}";

            // Player panel border glow
            pnlPlayer.BackColor = _playerInputEnabled && _engine.CombatActive
                ? Color.FromArgb(15, 22, 38)
                : COL_BLUE_PANEL;

            // Sync spell cooldown visuals
            UpdateSpellCooldowns();
        }

        private void UpdateSpellCooldowns()
        {
            for (int i = 0; i < 6; i++)
            {
                if (i >= _engine.PlayerLoadout.Count) continue;

                int cd = _engine.SpellCooldowns[i];
                if (cd > 0)
                {
                    _spellButtons[i].Enabled  = false;
                    _spellCDLabels[i].Text    = $"CD: {cd}t";
                    _spellCDLabels[i].Visible = true;
                }
                else
                {
                    // Enable only if it's the player's input phase AND they can afford it
                    bool canAfford = _engine.Player == null
                        || _engine.Player.Mana >= _engine.PlayerLoadout[i].ManaCost;
                    _spellButtons[i].Enabled  = _playerInputEnabled && canAfford;
                    _spellCDLabels[i].Visible = false;
                    _spellCDLabels[i].Text    = "";
                }
            }
        }

        private void UpdateBar(Panel fill, Panel track, int current, int max)
        {
            DebugLogger.Log();
            if (max <= 0) return;
            float pct  = Math.Clamp((float)current / max, 0f, 1f);
            fill.Width = (int)(track.Width * pct);
        }

        private void SetBarColor(Panel fill, int current, int max)
        {
            DebugLogger.Log();
            float pct      = max > 0 ? (float)current / max : 0;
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
                    BackColor = fx.IsBuff ? Color.FromArgb(20, 60, 30) : Color.FromArgb(60, 20, 20),
                };
                container.Controls.Add(badge);
            }
        }

        /// <summary>Enables or disables all player input controls.
        /// Does NOT affect engine state — the engine owns turn sequencing.</summary>
        private void SetPlayerInputEnabled(bool enabled)
        {
            DebugLogger.Log();
            _playerInputEnabled = enabled;
            btnWait.Enabled     = enabled;
            btnFlee.Enabled     = enabled;
            // Spell buttons are re-enabled in UpdateSpellCooldowns if no CD
            foreach (var btn in _spellButtons)
                btn.Enabled = false; // reset; UpdateSpellCooldowns will enable ready ones
            if (enabled)
                UpdateSpellCooldowns();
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

        /// <summary>Write all log entries from an engine result to the combat log.</summary>
        private void FlushLog(List<LogEntry> entries)
        {
            foreach (var entry in entries)
                LogMessage(entry.Text, LogLevelToColor(entry.Level));
        }

        private Color LogLevelToColor(LogLevel level) => level switch
        {
            LogLevel.Dim         => COL_TEXT_DIM,
            LogLevel.Header      => COL_BORDER,
            LogLevel.Damage      => COL_HP_ORANGE,
            LogLevel.DamageCrit  => COL_GOLD,
            LogLevel.Heal        => COL_HP_GREEN,
            LogLevel.DoT         => Color.FromArgb(220, 100, 80),
            LogLevel.CC          => Color.FromArgb(220, 120, 220),
            LogLevel.Miss        => COL_TEXT_DIM,
            LogLevel.EnemyAttack => COL_RED_LIGHT,
            LogLevel.Gold        => COL_GOLD,
            LogLevel.Mana        => COL_MANA_BLUE,
            LogLevel.System      => COL_BORDER,
            _                    => COL_TEXT,
        };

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
            btn.FlatAppearance.BorderColor          = COL_BORDER;
            btn.FlatAppearance.BorderSize           = 1;
            btn.FlatAppearance.MouseOverBackColor   = Color.FromArgb(35, 35, 55);
            btn.FlatAppearance.MouseDownBackColor   = Color.FromArgb(45, 40, 20);
            btn.Click += SpellButton_Click;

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
            btn.FlatAppearance.BorderColor        = borderColor;
            btn.FlatAppearance.BorderSize         = 1;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(35, 35, 50);
            return btn;
        }
    }

    // ── Combat result returned to MainForm after ShowDialog() ──────────────
    public class CombatResult
    {
        public bool  Victory       { get; set; }
        public Enemy DefeatedEnemy { get; set; }
    }
}

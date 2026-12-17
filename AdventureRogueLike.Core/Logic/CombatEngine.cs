using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLikeForm.Logic.Listeners;

namespace AdventureRogueLikeForm.Logic
{
    // ── Log entry returned to the form for display ─────────────────────────
    public enum LogLevel
    {
        Dim, Header, Damage, DamageCrit, Heal, DoT, CC, Miss,
        EnemyAttack, Gold, Mana, Resource, System, Parry, Dodge,
        Debug,
        /// <summary>A healing spell that crit (heals 50% more).</summary>
        HealCrit,
    }

    public enum CombatEventType
    {
        SpellCastStarted,
        SpellHit,
        CriticalHit,
        TurnStart,
        TurnEnd,
        StatusApplied,
        StatusConsumed,
        Dodge,
        Parry,
        SpellMiss,
        DamageTaken,
        HealApplied,
        BeforeHitRoll,
        AfterHitResolved,
        BeforeCritRoll,
        AfterCritResolved,
        BeforeDamageCalculated,
        AfterDamageCalculated,
        DamageApplied,
        SpellCastCompleted,
        BeforeEffectTick
    }

    public class CombatEvent
    {
        public CombatEventType Type { get; set; }
        public bool ActorIsPlayer { get; set; }
        public bool? TargetIsPlayer { get; set; }
        public Spell? Spell { get; set; }
        public ActiveEffect? Status { get; set; }
        public int Amount { get; set; }
        public bool IsCritical { get; set; }
        public bool IsSuccessful { get; set; } = true;
        public ActionContext? Context { get; set; }
        public double DamageMultiplier { get; set; } = 1.0;
        public int? DamageOverride { get; set; }
        public CombatEngine? SourceEngine { get; set; }
    }

    public class CombatMemory
    {
        public string LastSpellCastId { get; set; } = string.Empty;
        public int ConsecutiveCastsOfLastSpell { get; set; }
        public bool DodgedThisTurn { get; set; }
        public bool ParriedThisTurn { get; set; }
        /// <summary>Preserved from the previous enemy turn — allows OverPower to fire on the NEXT player turn after a dodge.</summary>
        public bool WasDodgedLastTurn { get; set; }
        /// <summary>Preserved from the previous enemy turn — allows OverPower to fire on the NEXT player turn after a parry.</summary>
        public bool WasParriedLastTurn { get; set; }
        public bool CritThisTurn { get; set; }
        /// <summary>Preserved from the previous turn — allows Thrill of the Hunt to be used after a crit.</summary>
        public bool CritLastTurn { get; set; }
        public Dictionary<string, int> PerSpellCastStreaks { get; } = new();

        public void StartTurn()
        {
            // Carry last-turn state forward BEFORE clearing current turn
            WasDodgedLastTurn = DodgedThisTurn;
            WasParriedLastTurn = ParriedThisTurn;
            CritLastTurn = CritThisTurn;
            CritThisTurn = false;
            DodgedThisTurn = false;
            ParriedThisTurn = false;
        }

        public void RecordSpellCast(string spellId)
        {
            if (string.Equals(LastSpellCastId, spellId, StringComparison.Ordinal))
                ConsecutiveCastsOfLastSpell++;
            else
                ConsecutiveCastsOfLastSpell = 1;

            LastSpellCastId = spellId;
            if (!PerSpellCastStreaks.ContainsKey(spellId))
                PerSpellCastStreaks[spellId] = 0;
            PerSpellCastStreaks[spellId]++;

            foreach (var key in PerSpellCastStreaks.Keys.ToList())
            {
                if (!string.Equals(key, spellId, StringComparison.Ordinal))
                    PerSpellCastStreaks[key] = 0;
            }
        }

        public int GetSpellStreak(string spellId)
            => PerSpellCastStreaks.TryGetValue(spellId, out var streak) ? streak : 0;
    }

    public class LogEntry
    {
        public string Text { get; }
        public LogLevel Level { get; }
        public LogEntry(string text, LogLevel level) { Text = text; Level = level; }
    }

    // ── Result returned from every engine action call ──────────────────────
    public class CombatActionResult
    {
        public List<LogEntry> Log { get; } = new();
        public bool CombatEnded { get; set; }
        public bool Victory { get; set; }   // valid only if CombatEnded
        public bool Fled { get; set; }   // player fled successfully
        public bool NotEnoughMana { get; set; }   // cast blocked; player keeps their turn (legacy name)
        /// <summary>Alias — prefer this over NotEnoughMana for new code.</summary>
        [Newtonsoft.Json.JsonIgnore]
        public bool NotEnoughResource { get => NotEnoughMana; set => NotEnoughMana = value; }
        /// <summary>
        /// The round split into steps ("beats") so the screen can play it back slowly.
        /// Each beat points at a slice of Log and holds the HP/resource values after that step.
        /// </summary>
        public List<CombatBeat> Beats { get; } = new();
    }

    /// <summary>HP and resource values at one moment, for animating the health bars.</summary>
    public class CombatSnapshot
    {
        public int PlayerHp, PlayerMaxHp, PlayerResource, PlayerMaxResource;
        /// <summary>The player's resource at that moment (a Druid's bar changes with its form).</summary>
        public ResourceType PlayerResourceType;
        public int EnemyHp, EnemyMaxHp, EnemyResource;
    }

    /// <summary>What happened in one beat of a round, so the screen knows which animation to play.</summary>
    public enum BeatKind
    {
        /// <summary>"Round 3" header and who goes first.</summary>
        RoundStart,
        /// <summary>The player's action (spell, item, wait, flee).</summary>
        PlayerAction,
        /// <summary>The enemy's action (attack or spell).</summary>
        EnemyAction,
        /// <summary>DoTs/HoTs/buffs ticking on the player.</summary>
        PlayerEffectsTick,
        /// <summary>DoTs/HoTs/debuffs ticking on the enemy.</summary>
        EnemyEffectsTick,
        /// <summary>Round summary, cooldowns and regen.</summary>
        RoundEnd,
    }

    /// <summary>One step of a round: the log lines it added and the state after it.</summary>
    public class CombatBeat
    {
        public int LogStart;
        public int LogCount;
        public CombatSnapshot Snapshot = new();
        /// <summary>What this step is (the player's action, an enemy action, ticks...).</summary>
        public BeatKind Kind;
        /// <summary>Quick-time reactions that changed a number in this step (empty while QTEs are off).</summary>
        public List<ReactionRecord> Reactions = new();
    }

    public enum PlayerActionKind { CastSpell, Wait, Flee, UseConsumable }

    /// <summary>What the player chose for this round.</summary>
    public class PlayerAction
    {
        public PlayerActionKind Kind { get; private set; }
        public int SlotIndex { get; private set; } = -1;
        public ConsumableItem? Item { get; private set; }

        public static PlayerAction Cast(int slotIndex) => new() { Kind = PlayerActionKind.CastSpell, SlotIndex = slotIndex };
        public static PlayerAction Wait() => new() { Kind = PlayerActionKind.Wait };
        public static PlayerAction Flee() => new() { Kind = PlayerActionKind.Flee };
        public static PlayerAction UseItem(ConsumableItem item) => new() { Kind = PlayerActionKind.UseConsumable, Item = item };
    }

    // ── Active effect (DoT / HoT / CC) ────────────────────────────────────
    public class ActiveEffect
    {
        public string Name;
        public string Type;      // "dot", "hot", "cc"
        public int Magnitude;
        public int TurnsLeft;
        public bool IsBuff;
        public int StackCount = 1;
        public int MaxStacks = 1;
        public string Description = string.Empty;

        /// <summary>
        /// Ramping DoT (e.g. Bane of Agony): gains a stack each tick, and each tick deals
        /// Magnitude × StackCount. Re-applying refreshes the duration but keeps the stacks.
        /// </summary>
        public bool RampsEachTick;

        /// <summary>The DoT's spell school, so resistances apply to its ticks.</summary>
        public SpellSchool School = SpellSchool.Physical;

        /// <summary>Haunt: each tick deals this % more for every other DoT on the same target.</summary>
        public int BonusPerOtherDotPercent;

        /// <summary>Doom: when above 0, the DoT deals nothing while ticking, then this much when it ends.</summary>
        public int BurstDamage;

        /// <summary>Interrupt only: the spell school the target is locked out of.</summary>
        public SpellSchool? LockedSchool;

        /// <summary>True once damage has broken this CC. It is removed right after.</summary>
        public bool Broken;

        /// <summary>Damage taken while this CC was active. A Fear breaks once this gets too high.</summary>
        public int DamageTakenWhileActive;

        /// <summary>When true, damage never breaks this CC (for a future talent or gear set bonus).</summary>
        public bool UnbreakableByDamage;

        /// <summary>
        /// When true, the next TickEffects pass will skip decrementing TurnsLeft for this effect.
        /// Used for debuffs and self-buffs so the caster gets full effective turns before decay starts.
        /// DoTs, HoTs, and CC leave this false.
        /// </summary>
        public bool SkipNextTick;

        /// <summary>False for damage over time that isn't really an attack (Grit's delayed damage), so its ticks never crit.</summary>
        public bool CanCrit = true;

        /// <summary>Debuffs like Brittle: when set, this effect only raises damage of that school.</summary>
        public SpellSchool? OnlySchool;

        /// <summary>Debuffs on the enemy: damage it deals changes by this % (negative = weaker).</summary>
        public int DamageDealtModPercent;

        /// <summary>Damage buffs: the school it raises (null = physical only), or all damage.</summary>
        public SpellSchool? BuffSchool;
        public bool BuffAllDamage;

        /// <summary>Shield: damage this effect can still absorb. At 0 the shield is gone.</summary>
        public int AbsorbRemaining;

        /// <summary>Thorns: Nature damage dealt back to an enemy that hits you in melee.</summary>
        public int ThornsDamage;

        /// <summary>DoTs: Bleed, Poison or Magic, so cleanses (Abolish Poison) know what to remove.</summary>
        public DotKind DotKind = DotKind.None;

        /// <summary>Buffs like Thrill of the Hunt: extra crit chance in % points while active.</summary>
        public int CritModPercent;
        /// <summary>Buffs like Spirit Walker: extra dodge chance in % points while active.</summary>
        public int DodgeModPercent;

        // Armor / block modifiers (% — may be negative for debuffs like Recklessness)
        public int ArmorModPercent;
        public int BlockModPercent;
        /// <summary>Extra damage taken modifier in percent (positive = take more damage). Used by Recklessness.</summary>
        public int DamageTakenModPercent;

        // Event reaction hooks
        public string TriggerEventType = string.Empty;
        public float ProcChance = 1.0f;
        public bool ConsumeOnTrigger;
        public int RefreshDurationOnTrigger;
        public int ReduceCooldownTurnsOnTrigger;

        public ActiveEffect(string name, string type, int magnitude, int turns, bool isBuff)
        {
            Name = name;
            Type = type;
            Magnitude = magnitude;
            TurnsLeft = turns;
            IsBuff = isBuff;
        }

        public bool MatchesEvent(CombatEventType eventType)
            => !string.IsNullOrWhiteSpace(TriggerEventType) &&
               string.Equals(TriggerEventType, eventType.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  COMBAT ENGINE — pure game logic, no WinForms references
    // ══════════════════════════════════════════════════════════════════════
    public partial class CombatEngine
    {
        // ── Balance constants ────────────────────────────────────────────
        private const float EnemyCritMultiplier = 1.5f;
        internal const float HealCritMultiplier = 1.5f;
        /// <summary>How much of a hit an enemy's shield block stops (30%).</summary>
        private const double EnemyBlockReduction = 0.30;
        private const int EnemyAtkVarianceMin = -5;
        private const int EnemyAtkVarianceMax = 10;
        private const int EnemyResourceRegenPerTurn = 20;
        // ── Standard resource regen (Work Notes 12) ──────────────────────
        // Same for every class, so costs can be balanced against one number.
        // Energy and Focus are spent in bursts and come back slowly, like WoW.
        /// <summary>Energy and Focus gained each turn (max is usually 100).</summary>
        internal const int EnergyRegenPerTurn = 10;
        /// <summary>
        /// Monks get 20% more Energy each round (12 instead of 10). Their big kicks are
        /// free cooldowns and Tiger Palm is the Energy filler, so a Monk can weave
        /// "big kick, Tiger Palm, big kick" without stopping to Wait, while spamming
        /// Tiger Palm every round still drains the bar (20 cost vs 12 regen).
        /// One WoW global cooldown = one round: WoW gives about 10 Energy per GCD.
        /// </summary>
        internal const int MonkEnergyRegenPerTurn = 12;
        /// <summary>Mana gained each turn: 3% of max mana (plus a Spirit bonus).</summary>
        internal const double ManaRegenPercentPerTurn = 0.03;
        // Waiting costs your turn but gives back a good chunk of health and resource.
        internal const double WaitHealPercent = 0.10;
        internal const int WaitEnergy = 35;
        internal const double WaitManaPercent = 0.15;
        internal const int WaitAnger = 20;

        // ── Stat scaler (shared default instance) ────────────────────────
        private static readonly CombatStatScaler _scaler = CombatStatScaler.Default;

        // ── Public read-only state (form reads these to update UI) ───────
        public Character Player { get; private set; } = null!;
        public Enemy Enemy { get; private set; } = null!;
        public List<Spell> PlayerLoadout { get; private set; } = new();
        public int EnemyCurrentHP { get; set; }
        public int EnemyMaxHP { get; set; }
        public int EnemyCurrentResource { get; private set; }

        /// <summary>True when the player's speed is at least the enemy's (before slows).
        /// Shown on the combat screen; the real order is decided each round.</summary>
        public bool PlayerIsFaster => Player.EffectiveSpeed >= Enemy.Spd;

        public bool CombatActive { get; private set; }
        public int TurnCount { get; private set; }

        /// <summary>When true, detailed damage formula breakdowns are appended to the
        /// combat log each turn. Controlled by the Dev Mode toggle on the main menu.</summary>
        public bool DevMode { get; set; }

        public CombatMemory PlayerMemory { get; private set; } = new();
        public CombatMemory EnemyMemory { get; private set; } = new();

        /// <summary>Per-slot cooldown remaining (0 = ready, >0 = rounds left before you can cast it).</summary>
        public int[] SpellCooldowns { get; private set; } = new int[6];

        // Cooldowns started this round. The end-of-round countdown skips them, so a
        // 3-round cooldown really blocks the spell for the next 3 rounds (not 2).
        private readonly bool[] _cooldownStartedThisRound = new bool[6];
        private readonly HashSet<string> _enemyCooldownStartedThisRound = new(StringComparer.OrdinalIgnoreCase);

        public List<ActiveEffect> PlayerEffects { get; private set; } = new();
        public List<ActiveEffect> EnemyEffects { get; private set; } = new();

        /// <summary>Manages active Shaman totems. Null for non-Shaman classes.</summary>
        public ShamanTotemManager? TotemManager { get; private set; }

        // ── Channeled spell state ──────────────────────────────────────────
        /// <summary>The spell currently being channeled by the player (null if not channeling).</summary>
        public Spell? PlayerChannelingSpell { get; private set; }
        /// <summary>Turns remaining until the channeled spell resolves.</summary>
        public int PlayerChannelTurnsLeft { get; private set; }
        /// <summary>True if the player is currently channeling a spell.</summary>
        public bool IsPlayerChanneling => PlayerChannelingSpell != null && PlayerChannelTurnsLeft > 0;

        /// <summary>The spell currently being channeled by the enemy (null if not channeling).</summary>
        public Spell? EnemyChannelingSpell { get; private set; }
        /// <summary>Turns remaining until the enemy's channeled spell resolves.</summary>
        public int EnemyChannelTurnsLeft { get; private set; }
        /// <summary>True if the enemy is currently channeling a spell.</summary>
        public bool IsEnemyChanneling => EnemyChannelingSpell != null && EnemyChannelTurnsLeft > 0;

        /// <summary>
        /// Begin channeling a spell. The caster skips their next N turns
        /// while channeling. When channel completes, the spell is cast.
        /// </summary>
        public void StartChannel(Spell spell, int channelDuration, bool isPlayer)
        {
            if (isPlayer)
            {
                PlayerChannelingSpell = spell;
                PlayerChannelTurnsLeft = channelDuration;
                // Add a channeling effect for visual tracking and interrupt detection
                var channelEffect = new ActiveEffect($"Channeling: {spell.SpellName}", "channeling", 0, channelDuration, isBuff: false);
                channelEffect.Description = spell.SpellName;
                PlayerEffects.Add(channelEffect);
            }
            else
            {
                EnemyChannelingSpell = spell;
                EnemyChannelTurnsLeft = channelDuration;
                var channelEffect = new ActiveEffect($"Channeling: {spell.SpellName}", "channeling", 0, channelDuration, isBuff: false);
                channelEffect.Description = spell.SpellName;
                EnemyEffects.Add(channelEffect);
            }
        }

        /// <summary>
        /// Interrupt a channel. The channeler is stunned for 2 turns and loses 50% resource.
        /// Returns the interrupted spell (or null if not channeling).
        /// </summary>
        public Spell? InterruptChannel(bool isPlayer, List<LogEntry> log)
        {
            if (isPlayer)
            {
                if (PlayerChannelingSpell == null) return null;
                var spell = PlayerChannelingSpell;
                PlayerChannelingSpell = null;
                PlayerChannelTurnsLeft = 0;

                // Remove channeling effect
                PlayerEffects.RemoveAll(e => e.Type == "channeling");

                // Stun for 2 turns
                var stun = new ActiveEffect("Interrupted Stun", "cc", 0, 2, isBuff: false);
                var appliedStun = ApplyOrRefreshEffect(PlayerEffects, stun, log);

                // Lose 50% resource
                int loss = Player.Mana / 2;
                Player.Mana -= loss;
                string stunText = appliedStun.TurnsLeft > 0 ? $" Stunned {appliedStun.TurnsLeft} rounds." : "";
                log.Add(new LogEntry($"  Channel interrupted!{stunText} Lost {loss} {Player.ResourceName.ToLower()}!", LogLevel.CC));
                return spell;
            }
            else
            {
                if (EnemyChannelingSpell == null) return null;
                var spell = EnemyChannelingSpell;
                EnemyChannelingSpell = null;
                EnemyChannelTurnsLeft = 0;

                // Remove channeling effect
                EnemyEffects.RemoveAll(e => e.Type == "channeling");

                // Stun for 2 turns
                var stun = new ActiveEffect("Interrupted Stun", "cc", 0, 2, isBuff: false);
                var appliedStun = ApplyOrRefreshEffect(EnemyEffects, stun, log);

                // Lose 50% resource
                int loss = EnemyCurrentResource / 2;
                EnemyCurrentResource -= loss;
                string stunText = appliedStun.TurnsLeft > 0 ? $" Stunned {appliedStun.TurnsLeft} rounds." : "";
                log.Add(new LogEntry($"  {Enemy.Name}'s channel interrupted!{stunText} Lost {loss} {Enemy.ResourceName.ToLower()}!", LogLevel.CC));
                return spell;
            }
        }

        // Internal RNG shared across the engine.
        private readonly Random _rng;

        public CombatEngine() : this(GameRandom.Create("Combat")) { }

        /// <summary>Lets tests pass in a fixed Random so rolls are predictable.</summary>
        internal CombatEngine(Random rng)
        {
            _rng = rng;
        }

        // Enemy spell cooldowns by spell name (see enemy_spells.json).
        private readonly Dictionary<string, int> _enemySpellCooldowns = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Which move of a boss's script is next.</summary>
        private int _bossScriptIndex;

        // Diminishing returns on crowd control, one tracker per side.
        private readonly CcDiminishingReturns _playerCcDr = new();
        private readonly CcDiminishingReturns _enemyCcDr = new();

        // Event dispatcher for modular listener-based mechanics.
        private readonly CombatEventDispatcher _dispatcher = new();
        
        // Who has already acted this round. A CC that lands on a side that already
        // acted skips its first countdown, so a 2-turn stun always costs 2 turns.
        private bool _playerActedThisRound;
        private bool _enemyActedThisRound;

        /// <summary>
        /// Listeners that fire from DamageTaken events (which have no ActionContext) can append
        /// LogEntry objects here. CombatEngine flushes this into the result log after each event.
        /// </summary>
        public List<LogEntry> GritPendingLog { get; } = new List<LogEntry>();

        public void RegisterListener(ICombatListener listener) => _dispatcher.RegisterListener(listener);
        public void UnregisterListener(ICombatListener listener) => _dispatcher.UnregisterListener(listener);

        // ── Initialization ───────────────────────────────────────────────
        public void StartCombat(Character player, Enemy enemy, List<Spell> loadout,
            IEnumerable<ICombatListener>? extraListeners = null)
        {
            Player = player;
            Enemy = enemy;
            // Fight copies of the spells, with the player's talent changes (costs, cooldowns, damage...).
            PlayerLoadout = TalentCombat.ModifyLoadout(player, enemy, loadout);
            EnemyMaxHP = enemy.HP;
            EnemyCurrentHP = enemy.HP;
            EnemyCurrentResource = 100;
            CombatActive = true;
            TurnCount = 0;
            SpellCooldowns = new int[6];
            Array.Clear(_cooldownStartedThisRound);
            _enemyCooldownStartedThisRound.Clear();
            PlayerEffects = new List<ActiveEffect>();
            EnemyEffects = new List<ActiveEffect>();
            PlayerMemory = new CombatMemory();
            EnemyMemory = new CombatMemory();
            _playerActedThisRound = false;
            _enemyActedThisRound = false;
            _playerCcDr.Clear();
            _enemyCcDr.Clear();
            _enemySpellCooldowns.Clear();
            _bossScriptIndex = 0;
            StartForms();
            TalentsStartCombat();

            // Initialize Shaman totem manager if applicable
            TotemManager = player.ResourceType == ResourceType.Mana ? new ShamanTotemManager() : null;

            // Register default listeners
            _dispatcher.ClearListeners();
            _dispatcher.RegisterListener(new SelfCastListener());
            _dispatcher.RegisterListener(new GuaranteedCritListener());
            _dispatcher.RegisterListener(new LeechListener());
            _dispatcher.RegisterListener(new DotApplicationListener());
            _dispatcher.RegisterListener(new TigerPalmListener());
            _dispatcher.RegisterListener(new BlackoutKickListener());
            _dispatcher.RegisterListener(new DebuffApplicationListener());
            _dispatcher.RegisterListener(new EnemyDebuffAmplifierListener());
            _dispatcher.RegisterListener(new BuffApplicationListener());
            _dispatcher.RegisterListener(new PhysicalDamageBuffListener());
            _dispatcher.RegisterListener(new WarriorAngerListener());
            _dispatcher.RegisterListener(new GritListener());
            _dispatcher.RegisterListener(new SpellReflectListener());
            // Monk-specific listeners
            _dispatcher.RegisterListener(new SoothingMistListener());
            _dispatcher.RegisterListener(new GreenChiTeaListener());
            _dispatcher.RegisterListener(new MantraOfMantisListener());
            _dispatcher.RegisterListener(new ExpelHarmListener());
            _dispatcher.RegisterListener(new ComboBreakerListener());
            _dispatcher.RegisterListener(new GazeOfLustrousJadeListener());
            _dispatcher.RegisterListener(new OneInchPunchListener());
            _dispatcher.RegisterListener(new VivifyListener());
            _dispatcher.RegisterListener(new RisingSunKickListener());
            _dispatcher.RegisterListener(new WhirlingDragonKickListener());
            _dispatcher.RegisterListener(new SpearHandStrikeListener());
            _dispatcher.RegisterListener(new AyurvedaHealingListener());
            _dispatcher.RegisterListener(new TigersLustListener());
            _dispatcher.RegisterListener(new VulnerableAmplifierListener());
            // Shaman-specific listeners
            _dispatcher.RegisterListener(new ShamanTotemTickListener());
            _dispatcher.RegisterListener(new ShamanEchoListener());
            _dispatcher.RegisterListener(new ShamanFlameshockListener());
            _dispatcher.RegisterListener(new ShamanLavaBurstListener());
            _dispatcher.RegisterListener(new ShamanLightningBoltListener());
            _dispatcher.RegisterListener(new ShamanEarthshockListener());
            _dispatcher.RegisterListener(new ShamanFrostShockListener());
            _dispatcher.RegisterListener(new ShamanIcefuryListener());
            _dispatcher.RegisterListener(new ShamanHealingSurgeListener());
            _dispatcher.RegisterListener(new ShamanHexListener());
            _dispatcher.RegisterListener(new ShamanDownWindListener());
            _dispatcher.RegisterListener(new ShamanEarthquakeListener());
            _dispatcher.RegisterListener(new ShamanPurgeListener());
            _dispatcher.RegisterListener(new ShamanHailListener());
            _dispatcher.RegisterListener(new ShamanHealingRainListener());
            _dispatcher.RegisterListener(new ShamanRollingThunderListener());
            _dispatcher.RegisterListener(new ShamanHealingTotemListener());
            _dispatcher.RegisterListener(new ShamanEarthbindTotemListener());
            _dispatcher.RegisterListener(new ShamanCapacitorTotemListener());
            _dispatcher.RegisterListener(new ShamanTremorTotemListener());
            _dispatcher.RegisterListener(new ShamanBulwarkTotemListener());
            _dispatcher.RegisterListener(new ShamanEchoingStreamsTotemListener());
            // Extra listeners injected by the caller (e.g. audio, tests).
            // Note: these are registered after ClearListeners() has already run inside
            // this method, so any listener registered externally before StartCombat is called
            // will have been cleared. Always pass extra listeners via this parameter.
            if (extraListeners != null)
                foreach (var l in extraListeners)
                    _dispatcher.RegisterListener(l);
        }

        // ══════════════════════════════════════════════════════════════
        //  ROUND FLOW (Pokémon style)
        //  1. The player picks an action.
        //  2. Priority actions go first (flee, items, "strikes first" spells),
        //     otherwise the faster side goes first. A slowed side counts as half speed.
        //  3. Each side acts. Death is checked after every action.
        //  4. End of round: effects tick on the faster side first, then the
        //     slower side (death checked after every tick), then cooldowns and regen.
        // ══════════════════════════════════════════════════════════════
        public CombatActionResult ExecuteRound(PlayerAction action)
        {
            var result = new CombatActionResult();
            _currentRound = result;
            if (!CombatActive) return result;

            // An invalid choice does not use up the round — the player picks again.
            if (!IsValidChoice(action, result.Log))
            {
                result.NotEnoughResource = true;
                return result;
            }

            _playerActedThisRound = false;
            _enemyActedThisRound = false;
            _pendingReactions.Clear();

            result.Log.Add(new LogEntry($"\n  ══════ Round {TurnCount + 1} ══════", LogLevel.Header));
            TalentsRoundStart(result.Log);

            int playerHpAtStart = Player.Hp, enemyHpAtStart = EnemyCurrentHP;
            bool fasterIsPlayer = PlayerIsFasterThisRound();
            bool playerFirst = PlayerActsFirst(action, fasterIsPlayer, out string orderReason);
            if (!string.IsNullOrEmpty(orderReason))
                result.Log.Add(new LogEntry(orderReason, LogLevel.Dim));
            MarkBeat(result, BeatKind.RoundStart);

            // ── Actions ──
            for (int i = 0; i < 2; i++)
            {
                bool playerTurn = (i == 0) == playerFirst;
                if (playerTurn) PlayerActs(action, result);
                else EnemyActs(result);
                RemoveBrokenEffects(result);
                MarkBeat(result, playerTurn ? BeatKind.PlayerAction : BeatKind.EnemyAction);

                if (result.Fled || CheckForDeath(result))
                    return result;
            }

            // ── End of round: effects tick in speed order ──
            result.Log.Add(new LogEntry("  ── End of round ──", LogLevel.Dim));
            HealIncapacitated(result);
            foreach (bool playerSide in new[] { fasterIsPlayer, !fasterIsPlayer })
            {
                var effects = playerSide ? PlayerEffects : EnemyEffects;
                result.Log.AddRange(TickEffects(result, effects, affectsPlayer: playerSide));
                RemoveBrokenEffects(result);
                MarkBeat(result, playerSide ? BeatKind.PlayerEffectsTick : BeatKind.EnemyEffectsTick);
                if (CheckForDeath(result))
                    return result;
            }

            result.Log.Add(RoundSummary(playerHpAtStart, enemyHpAtStart));
            EndOfRound(result);
            MarkBeat(result, BeatKind.RoundEnd);
            return result;
        }

        /// <summary>One line at the end of each round: how both HP bars changed.</summary>
        private LogEntry RoundSummary(int playerHpAtStart, int enemyHpAtStart)
        {
            static string Change(int before, int after) => after == before ? "±0" : after < before ? $"-{before - after}" : $"+{after - before}";
            return new LogEntry(
                $"  📊 Round {TurnCount + 1}: {Enemy.Name} {enemyHpAtStart} → {EnemyCurrentHP} HP ({Change(enemyHpAtStart, EnemyCurrentHP)})" +
                $"  ·  You {playerHpAtStart} → {Player.Hp} HP ({Change(playerHpAtStart, Player.Hp)})",
                LogLevel.System);
        }

        /// <summary>Checks the player's choice before the round starts.</summary>
        private bool IsValidChoice(PlayerAction action, List<LogEntry> log)
        {
            switch (action.Kind)
            {
                case PlayerActionKind.CastSpell:
                {
                    int slot = action.SlotIndex;
                    if (slot < 0 || slot >= PlayerLoadout.Count)
                    {
                        log.Add(new LogEntry("  ✗ Invalid spell slot!", LogLevel.System));
                        return false;
                    }
                    var spell = PlayerLoadout[slot];
                    if (slot < SpellCooldowns.Length && SpellCooldowns[slot] > 0)
                    {
                        log.Add(new LogEntry($"  ✗ {spell.SpellName} is on cooldown ({SpellCooldowns[slot]} rounds).", LogLevel.System));
                        return false;
                    }
                    if (!AreConditionsMet(spell, true))
                    {
                        log.Add(new LogEntry($"  ✗ Conditions not met for {spell.SpellName}.", LogLevel.System));
                        return false;
                    }
                    string? ccReason = GetPlayerCcBlockReason(spell);
                    if (ccReason != null)
                    {
                        log.Add(new LogEntry($"  ✗ {ccReason}", LogLevel.CC));
                        return false;
                    }
                    if (!CanAffordSpell(spell, out string costReason))
                    {
                        log.Add(new LogEntry($"  ✗ {costReason}", LogLevel.Resource));
                        return false;
                    }
                    return true;
                }
                case PlayerActionKind.UseConsumable:
                    if (action.Item == null || !Player.Bag.Contains(action.Item) || action.Item.StackCount <= 0)
                    {
                        log.Add(new LogEntry("  ✗ You don't have that item.", LogLevel.System));
                        return false;
                    }
                    return true;
                default:
                    return true;
            }
        }

        /// <summary>Speed with slows applied: a slowed side counts as half speed.</summary>
        private float PlayerSpeedThisRound()
        {
            float speed = Player.EffectiveSpeed * FormSpeedMultiplier();
            return IsSlowed(PlayerEffects) ? speed / 2f : speed;
        }

        private float EnemySpeedThisRound()
            => IsSlowed(EnemyEffects) ? Enemy.Spd / 2f : Enemy.Spd;

        private static bool IsSlowed(List<ActiveEffect> effects) => HasCc(effects, CcFamily.Slow);

        /// <summary>
        /// For the combat screen: would you act first with a normal move this round
        /// (speed with slows, ties go to you)? Also gives both speeds.
        /// </summary>
        public bool PlayerIsFasterThisRoundPreview(out float playerSpeed, out float enemySpeed)
        {
            playerSpeed = PlayerSpeedThisRound();
            enemySpeed = EnemySpeedThisRound();
            return playerSpeed >= enemySpeed;
        }

        /// <summary>Faster side by speed only (ties go to the player). Used for end-of-round order.</summary>
        private bool PlayerIsFasterThisRound()
            => PlayerSpeedThisRound() >= EnemySpeedThisRound();

        /// <summary>
        /// Who acts first this round. Priority beats speed, like Quick Attack in Pokémon:
        /// fleeing, using an item, and "strikes first" spells always go first.
        /// </summary>
        private bool PlayerActsFirst(PlayerAction action, bool playerIsFaster, out string reason)
        {
            reason = string.Empty;
            switch (action.Kind)
            {
                case PlayerActionKind.Flee:
                case PlayerActionKind.UseConsumable:
                    return true;
                case PlayerActionKind.CastSpell when PlayerLoadout[action.SlotIndex].StrikesFirst:
                    reason = $"  ⚡ {PlayerLoadout[action.SlotIndex].SpellName} is a priority move — you strike first!";
                    return true;
                case PlayerActionKind.CastSpell when PlayerLoadout[action.SlotIndex].ActsLast:
                    reason = $"  🐢 {PlayerLoadout[action.SlotIndex].SpellName} is a slow cast — you act last.";
                    return false;
            }

            // Talents: Initiative (first action of the fight), Flurry (after a crit).
            if (!playerIsFaster && action.Kind == PlayerActionKind.CastSpell && TalentActsFirst(out string talentReason))
            {
                reason = talentReason;
                return true;
            }

            if (!playerIsFaster)
                reason = IsSlowed(PlayerEffects)
                    ? $"  You are slowed — {Enemy.Name} acts first."
                    : $"  {Enemy.Name} is faster and acts first.";
            else if (IsSlowed(EnemyEffects) && Player.EffectiveSpeed < Enemy.Spd)
                reason = $"  {Enemy.Name} is slowed — you act first.";
            return playerIsFaster;
        }

        /// <summary>Ends the combat if either side is at 0 HP. Returns true if it ended.</summary>
        private bool CheckForDeath(CombatActionResult result)
        {
            if (EnemyCurrentHP > 0 && Player.Hp > 0)
                return false;
            if (EnemyCurrentHP > 0 && TalentsCheatDeath(result.Log))
                return false;

            CombatActive = false;
            result.CombatEnded = true;
            result.Victory = EnemyCurrentHP <= 0 && Player.Hp > 0;
            EndForms();
            return true;
        }

        /// <summary>Closes the current beat: everything logged since the last beat, plus a snapshot.</summary>
        private void MarkBeat(CombatActionResult result, BeatKind kind)
        {
            int start = result.Beats.Count == 0 ? 0 : result.Beats[^1].LogStart + result.Beats[^1].LogCount;
            int count = result.Log.Count - start;
            var reactions = new List<ReactionRecord>(_pendingReactions);
            _pendingReactions.Clear();
            if (count <= 0) return;

            result.Beats.Add(new CombatBeat
            {
                LogStart = start,
                LogCount = count,
                Snapshot = TakeSnapshot(),
                Kind = kind,
                Reactions = reactions,
            });
        }

        // ── Reaction hook (QTEs) ─────────────────────────────────────

        /// <summary>
        /// Who answers quick-time reactions. Null (the default) = QTEs off: no question is asked
        /// and every number stays exactly as it was before QTEs existed.
        /// </summary>
        public ICombatReactions? Reactions { get; set; }

        private readonly List<ReactionRecord> _pendingReactions = new();
        private CombatActionResult? _currentRound;

        /// <summary>Asks <see cref="Reactions"/> how the player reacted and returns the changed amount.</summary>
        private int React(ReactionKind kind, int amount, Spell? spell, bool isCrit, List<LogEntry> log)
        {
            _talent.LastReaction = ReactionResult.None;
            if (Reactions == null || amount <= 0) return amount;
            var request = new ReactionRequest
            {
                Kind = kind,
                Spell = spell,
                SourceName = kind == ReactionKind.Defense ? Enemy.Name : Player.Name,
                Amount = amount,
                IsCritical = isCrit,
                IsBigHit = kind == ReactionKind.Defense && Enemy.UsesScript && spell != null,
                RoundSoFar = _currentRound,
            };
            var answer = Reactions.React(request);
            _talent.LastReaction = answer;   // quick-time talents look at the last press
            int after = ReactionRules.Apply(kind, answer, amount, request.Size);
            _pendingReactions.Add(new ReactionRecord(kind, answer, amount, after));
            if (after != amount)
                log.Add(new LogEntry(ReactionRules.Describe(kind, answer, amount, after),
                    kind == ReactionKind.Defense ? LogLevel.Dodge : kind == ReactionKind.Heal ? LogLevel.Heal : LogLevel.Damage));
            return after;
        }

        /// <summary>HP and resources right now (the screen compares these to animate hits and heals).</summary>
        public CombatSnapshot TakeSnapshot() => new CombatSnapshot
        {
            PlayerHp = Player.Hp, PlayerMaxHp = Player.MaxHp,
            PlayerResource = Player.Mana, PlayerMaxResource = Player.MaxMana, PlayerResourceType = Player.ResourceType,
            EnemyHp = EnemyCurrentHP, EnemyMaxHp = EnemyMaxHP,
            EnemyResource = EnemyCurrentResource
        };

        // ── Player turn ──────────────────────────────────────────────────
        private void PlayerActs(PlayerAction action, CombatActionResult result)
        {
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnStart, ActorIsPlayer = true });
            result.Log.Add(new LogEntry("\n  ─── Your turn ───", LogLevel.Dim));

            // CC works on the player too: stun, incapacitate and fear cost the turn.
            var blockingCC = PlayerEffects.FirstOrDefault(e => CrowdControl.PreventsAction(e));
            var charm = FindActiveCc(PlayerEffects, CcFamily.Charm);
            if (blockingCC != null)
            {
                string state = CrowdControl.Describe(CrowdControl.GetFamily(blockingCC.Name));
                result.Log.Add(new LogEntry(
                    $"  You are {state} ({blockingCC.Name}) and lose your turn!", LogLevel.CC));
            }
            else if (charm != null)
            {
                // Charmed: you attack yourself instead.
                int selfDamage = Math.Max(1, (int)(Player.MaxHp * 0.10));
                Player.Hp = Math.Max(0, Player.Hp - selfDamage);
                result.Log.Add(new LogEntry(
                    $"  You are charmed ({charm.Name}) and attack yourself for {selfDamage} damage!", LogLevel.CC));
                OnDamaged(toPlayer: true, selfDamage, result.Log);
            }
            else
            {
                // Disoriented (Blind): you don't get to pick. A random move happens instead.
                if (HasCc(PlayerEffects, CcFamily.Disorient))
                    action = PickRandomAction(result.Log);

                switch (action.Kind)
                {
                    case PlayerActionKind.CastSpell:     PerformPlayerSpell(action.SlotIndex, result); break;
                    case PlayerActionKind.Wait:          PerformPlayerWait(result); break;
                    case PlayerActionKind.Flee:          PerformPlayerFlee(result); break;
                    case PlayerActionKind.UseConsumable: PerformPlayerConsumable(action.Item!, result); break;
                }
            }

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnEnd, ActorIsPlayer = true });
            _playerActedThisRound = true;
        }

        private void PerformPlayerSpell(int slotIndex, CombatActionResult result)
        {
            var spell = PlayerLoadout[slotIndex];

            // Resource may have changed since the choice was made (e.g. drained by the enemy).
            // Talents can make it cheaper right now (Clearcasting, Elemental Focus): CanAffordSpell uses TalentCostNow.
            if (!CanAffordSpell(spell))
            {
                result.Log.Add(new LogEntry(
                    $"  ✗ Not enough {(PlayerForm != null ? "resource" : Player.ResourceName.ToLower())} — {spell.SpellName} fizzles!", LogLevel.Resource));
                return;
            }

            // A CC may have landed since the choice was made (e.g. the enemy rooted you first).
            string? ccReason = GetPlayerCcBlockReason(spell);
            if (ccReason != null)
            {
                result.Log.Add(new LogEntry($"  ✗ {ccReason}", LogLevel.CC));
                return;
            }

            // Druid: change form first if the spell needs it ("shift and act", same round).
            ShiftForSpell(spell, result.Log);
            if (!string.IsNullOrEmpty(spell.ShiftsToForm))
            {
                PlayerMemory.RecordSpellCast(spell.GetStableKey());
                if (spell.Cooldown > 0) { SpellCooldowns[slotIndex] = spell.Cooldown; _cooldownStartedThisRound[slotIndex] = true; }
                return;
            }

            string costText = CostLogText(spell);
            PayForSpell(spell);
            PlayerMemory.RecordSpellCast(spell.GetStableKey());
            TalentsSpellPaid(result.Log);

            // ── Charge — remove own CC effects ──────────────────────────────
            if (spell.RemovesOwnCC)
            {
                var ccEffects = PlayerEffects.Where(e => e.Type == "cc").ToList();
                foreach (var ccFx in ccEffects)
                {
                    PlayerEffects.Remove(ccFx);
                    result.Log.Add(new LogEntry($"  ⚡ Charge breaks {ccFx.Name}!", LogLevel.CC));
                }
            }

            // Create per-action context
            var ctx = new ActionContext
            {
                Caster = Player,
                Target = Enemy,
                Spell = spell,
                // Melee attacks and weapon (Physical school) shots, like a Hunter's, are physical.
                IsPhysical = spell.SpellRange == "Melee" || spell.School == SpellSchool.Physical,
                CanMiss = spell.CanSpellMiss,
                Engine = this
            };

            result.Log.Add(new LogEntry($"  ⚡ You cast {spell.SpellName}!  [{costText}]", LogLevel.Damage));
            TalentsOnCast(spell, result.Log);
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.SpellCastStarted, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });

            // ── Hit resolution ──────────────────────────────────────────
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.BeforeHitRoll, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });

            double hitChance = _scaler.GetHitChance(Player.Level, Player.HitRating, Enemy.Level)
                               + spell.TalentHitPct / 100.0;   // talents like Precision
            // Talent crit for this hit (Cruelty, Shatter vs Frozen targets...), used by both crit rolls below.
            ctx.BonusCritChance += TalentCombat.CritBonus(Player, spell, Enemy,
                EnemyMaxHP > 0 ? (double)EnemyCurrentHP / EnemyMaxHP : 1.0, status => TargetHasStatus(EnemyEffects, status))
                + TalentRuleCrit();
            if (HasCc(PlayerEffects, CcFamily.Disorient))
                hitChance -= CrowdControl.DisorientMissChance;   // Blind: harder to hit
            double hitRoll = _rng.NextDouble();
            bool enemyDodged = false, enemyParried = false;

            if (ctx.CanMiss && ctx.IsPhysical && IsAttack(spell))
            {
                // Physical attacks: WoW Classic's one-roll table (miss, dodge, parry, block, crit, hit).
                // Only melee attacks can be parried. Crit is decided from the same roll further down.
                double critEstimate = _scaler.GetCritChance(Player.Level, Player.CritRating) + ctx.BonusCritChance
                                      + PlayerBuffTotal(e => e.CritModPercent) / 100.0;
                var table = new AttackTable(
                    miss:  1.0 - hitChance,
                    dodge: Enemy.DodgeChance,
                    parry: spell.IsMeleeAttack ? Enemy.ParryChance : 0,
                    block: spell.IsMeleeAttack || spell.IsBlockable ? Enemy.BlockChance : 0,
                    crit:  critEstimate);
                var outcome = table.Roll(hitRoll);
                ctx.AttackTableRoll = hitRoll;
                ctx.AttackTableCritStart = table.CritStart;
                ctx.Blocked = outcome == AttackOutcome.Block;
                ctx.IsHit = outcome is AttackOutcome.Block or AttackOutcome.Crit or AttackOutcome.Hit;
                enemyDodged = outcome == AttackOutcome.Dodge;
                enemyParried = outcome == AttackOutcome.Parry;
                if (enemyDodged) EnemyMemory.DodgedThisTurn = true;

                if (DevMode)
                    result.Log.Add(new LogEntry($"  [DBG] Attack table ({table}) roll {hitRoll:F3} → {outcome}", LogLevel.Debug));
            }
            else
            {
                // Spells: two rolls like Classic. Hit or miss now, crit later.
                ctx.IsHit = ctx.CanMiss ? hitRoll < hitChance : true;

                if (DevMode && ctx.CanMiss)
                    result.Log.Add(new LogEntry(
                        $"  [DBG] Hit roll: {hitRoll:F3} vs {hitChance:F3} → {(ctx.IsHit ? "HIT" : "MISS")}",
                        LogLevel.Debug));

                // Spells marked dodgeable can still be dodged.
                if (ctx.IsHit && ctx.CanMiss && spell.IsDodgeable &&
                    Enemy.DodgeChance > 0 && _rng.NextDouble() < Enemy.DodgeChance)
                {
                    ctx.IsHit = false;
                    enemyDodged = true;
                    EnemyMemory.DodgedThisTurn = true;
                }
            }

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.AfterHitResolved, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });
            if (spell.SpendsComboPoints) ctx.ComboPointsSpent = ComboPoints;

            if (!ctx.IsHit)
            {
                result.Log.Add(enemyDodged ? new LogEntry($"     → {Enemy.Name} dodges!", LogLevel.Dodge)
                    : enemyParried ? new LogEntry($"     → {Enemy.Name} parries!", LogLevel.Parry)
                    : new LogEntry("     → Missed!", LogLevel.Miss));
                EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.SpellMiss, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, IsSuccessful = false, Context = ctx });
            }
            else
            {
                // ── Damage resolution ───────────────────────────────────
                if (spell.Damage.HasValue && spell.Damage > 0)
                {
                    // Compute scaling: physical spells use AP, magic use SP.
                    // Spells with BOTH modifiers (e.g. Raging Blow) add both contributions.
                    int scaledDamage = spell.Damage.Value;
                    if (spell.AttackPowerModifier.HasValue)
                        scaledDamage += (int)(spell.AttackPowerModifier.Value * Player.AttackPower);
                    else if (ctx.IsPhysical)
                        scaledDamage += (int)(spell.ScalingModifier * Player.AttackPower);
                    if (spell.SpellPowerModifier.HasValue)
                        scaledDamage += (int)(spell.SpellPowerModifier.Value * Player.SpellPower);
                    else if (!ctx.IsPhysical)
                        scaledDamage += (int)(spell.ScalingModifier * Player.SpellPower);
                    scaledDamage += ComboPointBonusDamage(spell, ctx);   // finishers (Ferocious Bite)
                    ctx.BaseDamage = scaledDamage;

                    if (DevMode)
                    {
                        float apMod = spell.AttackPowerModifier ?? (ctx.IsPhysical ? spell.ScalingModifier : 0f);
                        float spMod = spell.SpellPowerModifier ?? (!ctx.IsPhysical ? spell.ScalingModifier : 0f);
                        string scalingStr = ctx.IsPhysical
                            ? $"base {spell.Damage} + AP({Player.AttackPower})×{apMod:F2}"
                            : $"base {spell.Damage} + SP({Player.SpellPower})×{spMod:F2}";
                        result.Log.Add(new LogEntry(
                            $"  [DBG] {spell.SpellName} scaled: {scalingStr} = {ctx.BaseDamage}",
                            LogLevel.Debug));
                    }

                    double mitigation = ctx.IsPhysical
                        ? _scaler.GetArmorMitigation(Player.Level, Enemy.Def)
                        : _scaler.GetBlockMitigation(Player.Level, Enemy.Def);
                    int dmg = CalculateDamage(
                        ctx.BaseDamage,
                        ctx.IsPhysical,
                        defenderLevel: Player.Level,
                        defenderArmorRating: spell.PiercesArmor ? 0 : Enemy.Def,
                        defenderBlockRating: spell.PiercesArmor ? 0 : Enemy.Def);

                    if (DevMode)
                        result.Log.Add(new LogEntry(
                            $"  [DBG] Variance (±25%) + {(ctx.IsPhysical ? "armor" : "block")} mit ({mitigation:P1}): {ctx.BaseDamage} → {dmg}",
                            LogLevel.Debug));

                    // Talents: +% damage for this spell (Improved Rend, Fire Power...) and moment-based ones (Molten Fury).
                    double talentMult = (1.0 + spell.TalentDamagePct / 100.0)
                        * TalentCombat.MomentDamageMultiplier(Player, spell, Enemy, EnemyMaxHP > 0 ? (double)EnemyCurrentHP / EnemyMaxHP : 1.0)
                        * TalentRuleDamage(spell, result.Log);
                    if (talentMult != 1.0) dmg = Math.Max(1, (int)Math.Round(dmg * talentMult));

                    // ── Heroic Strike: double damage when caster is below 40% HP ──
                    if (string.Equals(spell.SpellName, "Heroic Strike", StringComparison.OrdinalIgnoreCase))
                    {
                        double hpPct = (double)Player.Hp / Player.MaxHp * 100.0;
                        if (hpPct <= 40.0)
                        {
                            dmg *= 2;
                            result.Log.Add(new LogEntry("     → Heroic Strike: LOW HP — damage doubled!", LogLevel.DamageCrit));
                        }
                    }

                    foreach (var bonus in GetActiveBonuses(spell, "DamageIfTargetHas"))
                    {
                        dmg = (int)(dmg * (1.0 + bonus.Value / 100.0));
                        result.Log.Add(new LogEntry(
                            $"     → {BonusLabel(bonus)}: +{bonus.Value}% damage!", LogLevel.Damage));
                    }

                    // Resistances: e.g. a Dragon is immune to Fire, a Yeti resists Frost.
                    dmg = ApplyEnemyResistance(dmg, spell.School, result.Log, spell.SpellName);

                    // Disarmed: weapon attacks deal half damage. Unarmed attacks (Monk) and spells don't care.
                    if (spell.UsesWeapon && HasCc(PlayerEffects, CcFamily.Disarm))
                    {
                        dmg = Math.Max(1, dmg / 2);
                        result.Log.Add(new LogEntry("     → You are disarmed — half damage.", LogLevel.CC));
                    }

                    // Blocked by the enemy's shield: the hit lands for less (and can't crit).
                    if (ctx.Blocked)
                    {
                        int blockedDmg = (int)Math.Round(dmg * EnemyBlockReduction);
                        dmg = Math.Max(1, dmg - blockedDmg);
                        result.Log.Add(new LogEntry($"     → {Enemy.Name} blocks {blockedDmg} damage with a shield.", LogLevel.Dodge));
                    }

                    // ── Crit resolution ─────────────────────────────────
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.BeforeCritRoll, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });

                    // Spell bonuses that depend on the target (e.g. Shatter: Ice Lance vs a Frozen target).
                    int bonusCritDamagePct = 0;
                    foreach (var bonus in GetActiveBonuses(spell, "CritIfTargetHas"))
                    {
                        ctx.CritGuaranteed = true;
                        bonusCritDamagePct += (int)bonus.Value;
                        string extra = bonus.Value > 0 ? $" (+{bonus.Value}% crit damage)" : "";
                        result.Log.Add(new LogEntry(
                            $"     → {BonusLabel(bonus)}: guaranteed critical strike!{extra}", LogLevel.DamageCrit));
                    }

                    double critChance = _scaler.GetCritChance(Player.Level, Player.CritRating) + ctx.BonusCritChance
                                        + PlayerBuffTotal(e => e.CritModPercent) / 100.0;
                    // Physical attacks use the same roll as the attack table (one-roll system);
                    // spells roll crit separately. A blocked hit can't crit.
                    double critRoll = ctx.AttackTableRoll ?? _rng.NextDouble();
                    bool critOnTable = ctx.AttackTableRoll.HasValue
                        ? !ctx.Blocked && critRoll >= ctx.AttackTableCritStart && critRoll < ctx.AttackTableCritStart + critChance
                        : critRoll < critChance;
                    ctx.IsCrit = ctx.CritGuaranteed || critOnTable;

                    if (DevMode)
                    {
                        string critSource = ctx.CritGuaranteed ? " (GUARANTEED)" : $" (roll {critRoll:F3} vs {critChance:F3})";
                        result.Log.Add(new LogEntry(
                            $"  [DBG] Crit: {(ctx.IsCrit ? "YES" : "no")}{critSource}",
                            LogLevel.Debug));
                    }

                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.AfterCritResolved, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });

                    if (ctx.IsCrit)
                    {
                        double critMult = _scaler.GetCritEffectMultiplier(Player.Level, Player.CritEffectRating)
                                        + bonusCritDamagePct / 100.0 + spell.TalentCritDamagePct / 100.0;
                        int preCritDmg = dmg;
                        dmg = (int)(dmg * critMult);
                        if (DevMode)
                            result.Log.Add(new LogEntry(
                                $"  [DBG] Crit ×{critMult:F2}: {preCritDmg} → {dmg}",
                                LogLevel.Debug));
                    }

                    // ── Final damage calculation ────────────────────────
                    ctx.FinalDamage = dmg;
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.BeforeDamageCalculated, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });
                    if (DevMode && ctx.FinalDamage != dmg)
                        result.Log.Add(new LogEntry(
                            $"  [DBG] Buff/debuff listeners: {dmg} → {ctx.FinalDamage}",
                            LogLevel.Debug));
                    dmg = ctx.FinalDamage; // listeners may have modified it

                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.AfterDamageCalculated, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });
                    if (DevMode && ctx.FinalDamage != dmg)
                        result.Log.Add(new LogEntry(
                            $"  [DBG] AfterDamageCalculated listeners: {dmg} → {ctx.FinalDamage}",
                            LogLevel.Debug));
                    dmg = ctx.FinalDamage; // listeners may have modified it again

                    if (DevMode)
                        result.Log.Add(new LogEntry(
                            $"  [DBG] Final damage applied: {dmg}",
                            LogLevel.Debug));

                    // ── Quick-time reaction (no change while QTEs are off) ──
                    dmg = React(ReactionKind.Attack, dmg, spell, ctx.IsCrit, result.Log);

                    // ── Apply damage ────────────────────────────────────
                    EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - dmg);

                    string critStr = ctx.IsCrit ? " ★ CRITICAL!" : "";
                    result.Log.Add(new LogEntry(
                        $"     → {dmg} damage dealt to {Enemy.Name}.{critStr}",
                        ctx.IsCrit ? LogLevel.DamageCrit : LogLevel.Damage));
                    OnDamaged(toPlayer: false, dmg, result.Log);

                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.SpellHit, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Amount = dmg, IsCritical = ctx.IsCrit, Context = ctx });
                    if (ctx.IsCrit)
                    {
                        PlayerMemory.CritThisTurn = true;
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.CriticalHit, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Amount = dmg, IsCritical = true, Context = ctx });
                    }

                    // DamageApplied — leech listener handles healing from here
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.DamageApplied, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Amount = dmg, IsCritical = ctx.IsCrit, Context = ctx });

                    // Talent chance effects on hits and crits (Deep Wounds, Ignite...) and attack quick-time talents.
                    TalentsAfterPlayerHit(spell, dmg, ctx.IsCrit, result.Log);
                    if (dmg > 0) TalentsStunReady(result.Log);

                }

                if (spell.HealAmount.HasValue && spell.HealAmount > 0 && !spell.HealOverTimeOnly)
                {
                    int heal = GetPlayerHealAmount(spell);
                    // Like Classic, direct heals can crit for 50% more.
                    bool healCrit = _rng.NextDouble() < _scaler.GetCritChance(Player.Level, Player.CritRating)
                                                        + TalentCombat.Chance(Player, "HealCrit");
                    if (healCrit) heal = (int)(heal * HealCritMultiplier);
                    heal = React(ReactionKind.Heal, heal, spell, healCrit, result.Log);
                    Player.Hp = Math.Min(Player.MaxHp, Player.Hp + heal);
                    result.Log.Add(healCrit
                        ? new LogEntry($"     → You restore {heal} HP. ★ CRITICAL HEAL!", LogLevel.HealCrit)
                        : new LogEntry($"     → You restore {heal} HP.", LogLevel.Heal));
                    TalentsAfterHeal(spell, heal, healCrit, result.Log);
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.HealApplied, ActorIsPlayer = true, TargetIsPlayer = true, Amount = heal, Spell = spell, Context = ctx });
                }

                else if (spell.HealPercentMaxHp.HasValue && !spell.IsHealOverTime)
                {
                    int heal = Math.Max(1, Player.MaxHp * spell.HealPercentMaxHp.Value / 100);
                    heal = (int)Math.Round(heal * (1.0 + spell.TalentHealPct / 100.0));
                    Player.Hp = Math.Min(Player.MaxHp, Player.Hp + heal);
                    result.Log.Add(new LogEntry($"     → You restore {heal} HP.", LogLevel.Heal));
                    TalentsAfterHeal(spell, heal, false, result.Log);
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.HealApplied, ActorIsPlayer = true, TargetIsPlayer = true, Amount = heal, Spell = spell, Context = ctx });
                }

                if (spell.RestoreResourcePercent.HasValue && spell.RestoreResourcePercent > 0)
                {
                    int restored = Math.Max(1, Player.MaxMana * spell.RestoreResourcePercent.Value / 100);
                    int before = Player.Mana;
                    Player.Mana = Math.Min(Player.MaxMana, Player.Mana + restored);
                    result.Log.Add(new LogEntry($"     → You restore {Player.Mana - before} {Player.ResourceName}.", LogLevel.Resource));
                }

                if (spell.SelfDamagePercentMaxHp.HasValue && spell.SelfDamagePercentMaxHp > 0)
                {
                    int hpCost = Math.Min(Player.Hp - 1, Math.Max(1, Player.MaxHp * spell.SelfDamagePercentMaxHp.Value / 100));
                    if (hpCost > 0)
                    {
                        Player.Hp -= hpCost;
                        result.Log.Add(new LogEntry($"     → {spell.SpellName} costs you {hpCost} HP.", LogLevel.DoT));
                    }
                }

                if (spell.ExtendsDotsByTurns.HasValue && spell.ExtendsDotsByTurns > 0)
                {
                    foreach (var dot in EnemyEffects.Where(e => e.Type == "dot" && e.TurnsLeft > 0 && e.BurstDamage <= 0))
                        dot.TurnsLeft += spell.ExtendsDotsByTurns.Value;
                    result.Log.Add(new LogEntry($"     → Your damage over time effects last {spell.ExtendsDotsByTurns} round(s) longer.", LogLevel.DoT));
                }

                if (spell.DrainsEnemyResource.HasValue && spell.DrainsEnemyResource > 0)
                {
                    int drained = Math.Min(EnemyCurrentResource, spell.DrainsEnemyResource.Value);
                    EnemyCurrentResource -= drained;
                    result.Log.Add(new LogEntry($"     → {Enemy.Name} loses {drained} {Enemy.ResourceName.ToLower()}.", LogLevel.Resource));
                }

                if (spell.DispelsEnemyBuffs.HasValue && spell.DispelsEnemyBuffs > 0)
                {
                    foreach (var buff in EnemyEffects.Where(e => e.IsBuff && e.TurnsLeft > 0).Take(spell.DispelsEnemyBuffs.Value).ToList())
                    {
                        EnemyEffects.Remove(buff);
                        result.Log.Add(new LogEntry($"     → {buff.Name} is stripped from {Enemy.Name}!", LogLevel.CC));
                    }
                }

                if (spell.ResetsCooldowns)
                {
                    for (int i = 0; i < SpellCooldowns.Length; i++) SpellCooldowns[i] = 0;
                    result.Log.Add(new LogEntry("     → All your cooldowns are reset!", LogLevel.Heal));
                }

                // TODO: Migrate to listener — HoT application
                if (spell.IsHealOverTime && spell.HotHealDuration.HasValue &&
                    (spell.HealAmount.HasValue || spell.HealPercentMaxHp.HasValue))
                {
                    int hotHeal = spell.HealPercentMaxHp.HasValue
                        ? Math.Max(1, (int)(Player.MaxHp * spell.HealPercentMaxHp.Value / 100.0 * (1.0 + spell.TalentHealPct / 100.0)))
                        : Math.Max(1, GetPlayerHealAmount(spell) / spell.HotHealDuration.Value);
                    var effect = new ActiveEffect($"{spell.SpellName} HoT", "hot", hotHeal, spell.HotHealDuration.Value, true);
                    effect.Description = spell.Description ?? string.Empty;
                    var activeHot = ApplyOrRefreshEffect(PlayerEffects, effect, result.Log);
                    if (activeHot == effect)
                    {
                        result.Log.Add(new LogEntry(
                            $"     → Healing over time: +{hotHeal}/round × {spell.HotHealDuration} rounds",
                            LogLevel.Heal));
                    }
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusApplied, ActorIsPlayer = true, TargetIsPlayer = true, Spell = spell, Status = activeHot, Context = ctx });
                }

                // TODO: Migrate to listener — CC application
                bool hasCc = !string.IsNullOrEmpty(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue;
                var ccFamily = hasCc ? CrowdControl.GetFamily(spell.CrowdControlEffect) : CcFamily.None;
                if (ccFamily == CcFamily.Interrupt)
                {
                    InterruptEnemy(spell, ctx, result);
                }
                else if (hasCc && spell.CrowdControlChance.HasValue && _rng.NextDouble() * 100 >= spell.CrowdControlChance.Value)
                {
                    // Chance-based CC (e.g. Ice Lance's 20% freeze) didn't proc this time.
                }
                else if (hasCc)
                {
                    var effect = new ActiveEffect(spell.CrowdControlEffect, "cc", 0, spell.CrowdControlDuration.Value, false);
                    effect.Description = spell.Description ?? string.Empty;
                    var activeCC = ApplyOrRefreshEffect(EnemyEffects, effect, result.Log);
                    if (activeCC.TurnsLeft > 0)
                    {
                        TalentsCcApplied(activeCC);
                        if (activeCC == effect)
                        {
                            result.Log.Add(new LogEntry(
                                $"     → {Enemy.Name} is {CrowdControl.Describe(ccFamily)} ({spell.CrowdControlEffect}) for {activeCC.TurnsLeft} rounds!",
                                LogLevel.CC));
                        }
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusApplied, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Status = activeCC, Context = ctx });
                    }
                }

                CleanseOwnDots(spell, result.Log);

                // SpellCastCompleted — DoT listener handles DoT application from here
                EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.SpellCastCompleted, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });
                HandleComboPoints(spell, ctx, result.Log);
            }

            if (spell.Cooldown > 0)
            {
                SpellCooldowns[slotIndex] = spell.Cooldown;
                _cooldownStartedThisRound[slotIndex] = true;
            }
            if (_resetCooldownSlot == slotIndex) SpellCooldowns[slotIndex] = 0;   // Mind Timing
            _resetCooldownSlot = -1;
            TalentsAfterPlayerAction(spell);
        }

        private void PerformPlayerWait(CombatActionResult result)
        {
            // Waiting gives up your turn but restores some health and some resource.
            int healed = Math.Min(Player.MaxHp - Player.Hp, Math.Max(1, (int)(Player.MaxHp * WaitHealPercent)));
            Player.Hp += Math.Max(0, healed);

            int before = Player.Mana;
            int gain = Player.ResourceType switch
            {
                ResourceType.Anger => WaitAnger,                                   // you brace and get angry
                ResourceType.Energy or ResourceType.Focus => WaitEnergy,
                _ => Math.Max(1, (int)(Player.MaxMana * WaitManaPercent)),
            };
            Player.Mana = Math.Min(Player.MaxMana, Player.Mana + gain);
            result.Log.Add(new LogEntry(
                $"  ⏸  You wait and catch your breath: +{healed} HP, +{Player.Mana - before} {Player.ResourceName.ToLower()}.",
                LogLevel.Resource));
        }

        /// <summary>
        /// Resource gained each turn, the same rule for every class:
        /// Anger 0 (it comes from hitting and being hit), Energy and Focus a flat
        /// <see cref="EnergyRegenPerTurn"/> (Monks <see cref="MonkEnergyRegenPerTurn"/>), Mana <see cref="ManaRegenPercentPerTurn"/> of max plus Spirit.
        /// </summary>
        internal static int GetPassiveResourceRegen(Character player, int spiritBonus) => player.ResourceType switch
        {
            ResourceType.Anger => 0,
            ResourceType.Energy when player.ClassType == "Monk" => MonkEnergyRegenPerTurn,
            ResourceType.Energy or ResourceType.Focus => EnergyRegenPerTurn,
            _ => Math.Max(1, (int)Math.Round(player.MaxMana * ManaRegenPercentPerTurn)) + spiritBonus,
        };

        private void PerformPlayerConsumable(ConsumableItem item, CombatActionResult result)
        {
            int hpBefore = Player.Hp;
            string effectDescription = item.Use(Player);
            if (item.StackCount <= 0)
                Player.Bag.Remove(item);
            result.Log.Add(new LogEntry($"  🧪 You used {item.ItemName}! {effectDescription}", LogLevel.Heal));
            TalentsPotionUsed(Player.Hp - hpBefore, result.Log);
        }

        private void PerformPlayerFlee(CombatActionResult result)
        {
            // Speeds include slows: a slowed enemy is easier to run from.
            float fleeChance = Math.Clamp(
                0.4f + (PlayerSpeedThisRound() - EnemySpeedThisRound()) * 0.01f, 0.15f, 0.75f);

            if (_rng.NextDouble() < fleeChance)
            {
                CombatActive = false;
                EndForms();
                result.Fled = true;
                result.CombatEnded = true;
                result.Log.Add(new LogEntry("  ↩  You successfully fled from battle!", LogLevel.Heal));
            }
            else
            {
                result.Log.Add(new LogEntry("  ↩  You failed to flee!", LogLevel.EnemyAttack));
            }
        }

        // ── Enemy turn ───────────────────────────────────────────────────
        private void EnemyActs(CombatActionResult result)
        {
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnStart, ActorIsPlayer = false });

            result.Log.Add(new LogEntry(
                $"\n  ─── {Enemy.Name}'s turn ───", LogLevel.EnemyAttack));

            // Stun, incapacitate and fear skip the turn.
            var blockingCC = EnemyEffects.FirstOrDefault(e => CrowdControl.PreventsAction(e));
            var charm = FindActiveCc(EnemyEffects, CcFamily.Charm);

            // Pick this turn's spell (null = basic attack). CC can rule spells out:
            // a rooted enemy can't cast melee spells, silence stops magic, a lockout stops a school.
            Spell? enemySpell = blockingCC == null && charm == null ? ChooseEnemySpell() : null;

            if (blockingCC != null)
            {
                string state = CrowdControl.Describe(CrowdControl.GetFamily(blockingCC.Name));
                result.Log.Add(new LogEntry(
                    $"  {Enemy.Name} is {state} ({blockingCC.Name}) and cannot act!", LogLevel.CC));
            }
            else if (charm != null)
            {
                // Charmed: the enemy hits itself (its own armor still counts).
                int selfDamage = CalculateDamage(Enemy.Atk, isPhysical: true, Player.Level, Enemy.Def, Enemy.Def, includeVariance: false);
                EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - selfDamage);
                result.Log.Add(new LogEntry(
                    $"  {Enemy.Name} is charmed ({charm.Name}) and attacks itself for {selfDamage} damage!", LogLevel.CC));
                OnDamaged(toPlayer: false, selfDamage, result.Log);
            }
            else if (Enemy.Style == AttackStyle.Melee && IsRooted(EnemyEffects) && enemySpell == null)
            {
                // Root: a melee enemy can't reach you. Casters and archers still attack.
                result.Log.Add(new LogEntry(
                    $"  {Enemy.Name} is {RootWord(EnemyEffects)} and can't reach you!", LogLevel.CC));
            }
            else if (Enemy.IsCaster && HasCc(EnemyEffects, CcFamily.Silence) && enemySpell == null)
            {
                result.Log.Add(new LogEntry($"  {Enemy.Name} is silenced and can't cast!", LogLevel.CC));
            }
            else if (Enemy.IsCaster && IsLockedOut(EnemyEffects, Enemy.AttackSchool) && enemySpell == null)
            {
                result.Log.Add(new LogEntry(
                    $"  {Enemy.Name} is locked out of {Enemy.AttackSchool} spells and can't cast!", LogLevel.CC));
            }
            else
            {
                // Shaman totem targeting: 20% chance per totem that enemy attacks a totem instead
                if (TotemManager != null && TotemManager.ActiveTotems.Count > 0)
                {
                    bool attackedTotem = false;
                    foreach (var totem in TotemManager.ActiveTotems.ToList())
                    {
                        if (_rng.NextDouble() < 0.20)
                        {
                            int totemDmg = ComputeEnemyDamage(out bool totemCrit);
                            result.Log.Add(new LogEntry(
                                $"  {Enemy.Name} targets {totem.Name}!", LogLevel.EnemyAttack));
                            TotemManager.DamageTotem(totem.Name, totemDmg, this, result.Log);
                            attackedTotem = true;
                            break;
                        }
                    }
                    if (attackedTotem)
                    {
                        EnemyCurrentResource = Math.Min(100, EnemyCurrentResource + EnemyResourceRegenPerTurn);
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnEnd, ActorIsPlayer = false });
                        _enemyActedThisRound = true;
                        return;
                    }
                }

                if (enemySpell != null)
                {
                    PerformEnemySpell(enemySpell, result);
                }
                else if (HasCc(EnemyEffects, CcFamily.Disorient) && _rng.NextDouble() < CrowdControl.DisorientMissChance)
                {
                    result.Log.Add(new LogEntry($"  {Enemy.Name} is disoriented and misses you!", LogLevel.Miss));
                }
                else
                {
                    // WoW Classic one-roll table: miss, dodge, parry, block, crit, then a normal hit.
                    var table = GetEnemyAttackTable();
                    double roll = _rng.NextDouble();
                    var outcome = table.Roll(roll);
                    if (DevMode)
                        result.Log.Add(new LogEntry($"  [DBG] {Enemy.Name}'s attack table ({table}) roll {roll:F3} → {outcome}", LogLevel.Debug));

                    if (outcome == AttackOutcome.Miss)
                    {
                        result.Log.Add(new LogEntry($"  {Enemy.Name} attacks and misses you!", LogLevel.Miss));
                    }
                    else if (outcome == AttackOutcome.Dodge)
                    {
                        PlayerMemory.DodgedThisTurn = true;
                        result.Log.Add(new LogEntry($"  You dodge {Enemy.Name}'s attack!", LogLevel.Dodge));
                        TalentsOnAvoid(result.Log);
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.Dodge, ActorIsPlayer = true, TargetIsPlayer = true });
                    }
                    else if (outcome == AttackOutcome.Parry)
                    {
                        // A parry stops the whole hit, like Classic.
                        PlayerMemory.ParriedThisTurn = true;
                        result.Log.Add(new LogEntry($"  You parry {Enemy.Name}'s attack!", LogLevel.Parry));
                        TalentsOnAvoid(result.Log);
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.Parry, ActorIsPlayer = true, TargetIsPlayer = true, Amount = 0, SourceEngine = this });
                    }
                    else
                    {
                        int dmg = ComputeEnemyDamage(out bool isCrit, out int blocked, canBeBlocked: true, outcome: outcome);
                        int angerBefore = Player.Mana;
                        dmg = React(ReactionKind.Defense, dmg, null, isCrit, result.Log);
                        dmg = TalentsIncomingHit(dmg, isCrit, blocked > 0, result.Log);
                        dmg = AbsorbPlayerDamage(dmg, result.Log);
                        Player.Hp = Math.Max(0, Player.Hp - dmg);
                        string crit = isCrit ? " ★ CRITICAL!" : "";
                        string blockStr = blocked > 0 ? $" (🛡 {blocked} blocked)" : "";
                        string disarmStr = IsEnemyDisarmed() ? " (disarmed — half damage)" : "";
                        result.Log.Add(new LogEntry(
                            $"  ⚡ {Enemy.Name} attacks for {dmg} damage!{crit}{blockStr}{disarmStr}", LogLevel.EnemyAttack));
                        OnDamaged(toPlayer: true, dmg, result.Log);
                        ApplyEnemyOnHitEffects(result.Log);
                        ApplyThorns(result.Log);
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.DamageTaken, ActorIsPlayer = false, TargetIsPlayer = true, Amount = dmg, IsCritical = isCrit, SourceEngine = this });
                        // Log anger gained (warrior only)
                        if (Player.ResourceType == ResourceType.Anger && Player.Mana != angerBefore)
                            result.Log.Add(new LogEntry($"  ⚡ Anger: +{Player.Mana - angerBefore} from {(isCrit ? "crit" : "hit")}. ({Player.Mana}/{Player.MaxMana})", LogLevel.Resource));
                    }
                }

                EnemyCurrentResource = Math.Min(100, EnemyCurrentResource + EnemyResourceRegenPerTurn);
            }

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnEnd, ActorIsPlayer = false });
            _enemyActedThisRound = true;
        }

        // ── Enemy spells (kits come from enemy_spells.json) ──────────────

        /// <summary>Spell is off cooldown, affordable, and not blocked by the enemy's own CC.</summary>
        private bool IsEnemySpellReady(Spell spell)
        {
            if (_enemySpellCooldowns.TryGetValue(spell.SpellName, out int cd) && cd > 0) return false;
            if (EnemyCurrentResource < spell.ResourceCost) return false;

            if (spell.IsMeleeAttack && IsRooted(EnemyEffects)) return false;                         // rooted: can't reach you
            if (spell.IsSpellCast && HasCc(EnemyEffects, CcFamily.Silence)) return false;          // silence: spells only
            if (spell.IsSpellCast && IsLockedOut(EnemyEffects, spell.School)) return false;       // interrupted school
            return true;
        }

        /// <summary>
        /// Simple priority list for the enemy's move (null = plain attack):
        /// 1. Heal when under 30% HP.  2. Control you (50% of the time) if you are free to act.
        /// 3. Put a DoT on you if it is not already there.  4. Cast the strongest ready damage spell.
        /// </summary>
        private Spell? ChooseEnemySpell()
        {
            if (Enemy.Spells.Count == 0) return null;
            if (Enemy.UsesScript) return ChooseScriptedMove();
            var ready = Enemy.Spells.Where(sp => IsEnemySpellReady(sp)).ToList();
            if (ready.Count == 0) return null;

            if (EnemyCurrentHP * 100 < EnemyMaxHP * 30)
            {
                var heal = ready.FirstOrDefault(sp => sp.HealPercentMaxHp.HasValue);
                if (heal != null) return heal;
            }

            bool playerIsControlled = PlayerEffects.Any(e => CrowdControl.PreventsAction(e));
            if (!playerIsControlled)
            {
                var control = ready.FirstOrDefault(sp =>
                    !string.IsNullOrEmpty(sp.CrowdControlEffect) && sp.CrowdControlDuration.HasValue &&
                    !HasCc(PlayerEffects, CrowdControl.GetFamily(sp.CrowdControlEffect)));
                if (control != null && _rng.NextDouble() < 0.5)
                    return control;
            }

            var dot = ready.FirstOrDefault(sp =>
                sp.IsDamageOverTime && sp.DotDamageDuration.HasValue &&
                !PlayerEffects.Any(e => e.Type == "dot" && e.TurnsLeft > 0 &&
                                        string.Equals(e.Name, $"{sp.SpellName} DoT", StringComparison.OrdinalIgnoreCase)));
            if (dot != null) return dot;

            return ready
                .Where(sp => !sp.HealPercentMaxHp.HasValue && EnemySpellLibrary.GetPower(sp, Enemy) > 0)
                .OrderByDescending(sp => EnemySpellLibrary.GetPower(sp, Enemy))
                .FirstOrDefault();
        }

        /// <summary>
        /// Boss move: the next move in the script that is ready. A move that is not ready
        /// (cooldown, cost, or blocked by the boss's own CC) is skipped, and the script
        /// carries on from the move after the one used. If nothing is ready, the boss attacks normally.
        /// </summary>
        private Spell? ChooseScriptedMove()
        {
            int count = Enemy.Spells.Count;
            for (int i = 0; i < count; i++)
            {
                int index = (_bossScriptIndex + i) % count;
                var move = Enemy.Spells[index];
                if (!IsEnemySpellReady(move)) continue;
                _bossScriptIndex = (index + 1) % count;
                return move;
            }
            return null;
        }

        /// <summary>
        /// Total healing of a spell: its base amount plus Spell Power × the spell's modifier
        /// (the same scaling rule as damage). A heal over time spreads this over its duration.
        /// </summary>
        internal int GetPlayerHealAmount(Spell spell)
        {
            float modifier = spell.SpellPowerModifier ?? spell.ScalingModifier;
            int heal = (spell.HealAmount ?? 0) + (int)(modifier * Player.SpellPower);
            // Healing talents (Spiritual Healing, Improved Renew...) are on the fight's copy of the spell.
            return spell.TalentHealPct == 0 ? heal : (int)Math.Round(heal * (1.0 + spell.TalentHealPct / 100.0));
        }

        /// <summary>
        /// Shields soak damage before HP does. Returns the damage that gets through.
        /// A shield that runs dry is removed.
        /// </summary>
        internal int AbsorbPlayerDamage(int damage, List<LogEntry> log)
        {
            if (damage <= 0) return damage;

            foreach (var shield in PlayerEffects.Where(e => e.AbsorbRemaining > 0 && e.TurnsLeft > 0).ToList())
            {
                int soaked = Math.Min(damage, shield.AbsorbRemaining);
                shield.AbsorbRemaining -= soaked;
                damage -= soaked;
                log.Add(new LogEntry(
                    $"     → {shield.Name} absorbs {soaked} damage." + (shield.AbsorbRemaining <= 0 ? " It breaks!" : $" ({shield.AbsorbRemaining} left)"),
                    LogLevel.Heal));
                if (shield.AbsorbRemaining <= 0) PlayerEffects.Remove(shield);
                if (damage <= 0) break;
            }
            return damage;
        }

        /// <summary>Weakening curses lower the damage the enemy deals.</summary>
        private int ApplyEnemyDamageDealt(int damage)
        {
            int percent = EnemyEffects.Where(e => e.TurnsLeft > 0).Sum(e => e.DamageDealtModPercent);
            if (percent == 0 || damage <= 0) return damage;
            return Math.Max(1, (int)(damage * Math.Max(0.0, 1.0 + percent / 100.0)));
        }

        /// <summary>Sum of one modifier over the player's active buffs.</summary>
        private int PlayerBuffTotal(Func<ActiveEffect, int> selector)
            => PlayerEffects.Where(e => e.TurnsLeft > 0).Sum(selector);

        /// <summary>The player's dodge chance: from rating, plus dodge buffs.</summary>
        /// <summary>
        /// The enemy's basic attack against you, as a Classic attack table:
        /// its miss chance, your dodge, parry and block, then its crit.
        /// Bulwark Shield stops enemy crits.
        /// </summary>
        internal AttackTable GetEnemyAttackTable()
        {
            int effectiveBlock = Player.Block;
            foreach (var fx in PlayerEffects)
                if (fx.TurnsLeft > 0 && fx.BlockModPercent != 0)
                    effectiveBlock = (int)(effectiveBlock * (1.0 + fx.BlockModPercent / 100.0));
            bool bulwark = PlayerEffects.Any(e => e.TurnsLeft > 0 &&
                string.Equals(e.Name, "Bulwark Shield", StringComparison.OrdinalIgnoreCase));
            bool melee = Enemy.Style == AttackStyle.Melee;
            // Talents add straight % points: Deflection (parry), Anticipation (dodge), Shield Specialization (block),
            // Heightened Senses (enemy misses more), Sleight of Hand (enemy crits less).
            return new AttackTable(
                miss:  1.0 - _scaler.GetHitChance(Enemy.Level, 0, Player.Level) + TalentCombat.Chance(Player, "EnemyHit"),
                dodge: GetPlayerDodgeChance(),
                parry: melee ? _scaler.GetParryChance(Player.Level, Player.ParryRating) + TalentCombat.Chance(Player, "Parry") : 0,   // can't parry arrows or bolts
                block: (effectiveBlock > 0 ? GetBlockChance(Player.Level, Math.Max(0, effectiveBlock)) : 0) + TalentCombat.Chance(Player, "Block") + TalentBlockBonus(),
                crit:  bulwark ? 0 : Math.Max(0, Enemy.CritChance - TalentCombat.Chance(Player, "CritTaken")));
        }

        /// <summary>True for a spell that attacks the enemy (damage or crowd control), not a buff or heal.</summary>
        private static bool IsAttack(Spell spell)
            => !spell.IsSelfCast &&
               ((spell.Damage ?? 0) > 0 || string.Equals(spell.SpellType, "Damage", StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrEmpty(spell.CrowdControlEffect));

        private double GetPlayerDodgeChance()
            => Math.Clamp(_scaler.GetDodgeChance(Player.Level, Player.DodgeRating) + PlayerBuffTotal(e => e.DodgeModPercent) / 100.0
                          + TalentCombat.Chance(Player, "Dodge"), 0.0, 0.75);

        /// <summary>The player's armor and extra-damage-taken % after buffs and debuffs.</summary>
        private void GetPlayerDefense(out int armor, out int extraDamageTakenPct)
        {
            armor = Player.Armor;
            extraDamageTakenPct = 0;
            foreach (var fx in PlayerEffects)
            {
                if (fx.TurnsLeft <= 0) continue;
                if (fx.ArmorModPercent != 0)
                    armor = (int)(armor * (1.0 + fx.ArmorModPercent / 100.0));
                extraDamageTakenPct += fx.DamageTakenModPercent;
            }
            armor = Math.Max(0, armor);
        }

        /// <summary>
        /// The enemy casts one of its spells. Same pieces as a player spell: damage (armor for
        /// physical, half armor for magic until Phase 4 adds resistances), a DoT, a crowd control, or a heal.
        /// </summary>
        private void PerformEnemySpell(Spell spell, CombatActionResult result)
        {
            EnemyCurrentResource -= spell.ResourceCost;
            _enemySpellCooldowns[spell.SpellName] = spell.Cooldown;
            if (spell.Cooldown > 0) _enemyCooldownStartedThisRound.Add(spell.SpellName);
            result.Log.Add(new LogEntry($"  ✦ {Enemy.Name} casts {spell.SpellName}!", LogLevel.EnemyAttack));

            // Heal itself.
            if (spell.HealPercentMaxHp.HasValue)
            {
                int heal = Math.Max(1, EnemyMaxHP * spell.HealPercentMaxHp.Value / 100);
                EnemyCurrentHP = Math.Min(EnemyMaxHP, EnemyCurrentHP + heal);
                result.Log.Add(new LogEntry(
                    $"     → {Enemy.Name} heals {heal} HP. ({EnemyCurrentHP}/{EnemyMaxHP})", LogLevel.Heal));
                return;
            }

            // Melee spells can be dodged, like a normal attack.
            if (spell.IsMeleeAttack && _rng.NextDouble() < GetPlayerDodgeChance())
            {
                PlayerMemory.DodgedThisTurn = true;
                result.Log.Add(new LogEntry($"     → You dodge {spell.SpellName}!", LogLevel.Dodge));
                TalentsOnAvoid(result.Log);
                EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.Dodge, ActorIsPlayer = true, TargetIsPlayer = true });
                return;
            }

            int power = EnemySpellLibrary.GetPower(spell, Enemy);
            // Healing Grace: a chance to shrug off a magic spell's damage.
            double spellResist = TalentCombat.Chance(Player, "SpellResist");
            if (power > 0 && spell.School != SpellSchool.Physical && spellResist > 0 && _rng.NextDouble() < spellResist)
            {
                result.Log.Add(new LogEntry($"     → You resist {spell.SpellName}'s damage!", LogLevel.Miss));
                power = 0;
            }
            if (power > 0)
            {
                bool physical = spell.School == SpellSchool.Physical;
                GetPlayerDefense(out int armor, out int extraPct);
                int dmg = CalculateDamage(power, physical, Player.Level, armor, armor / 2);
                if (physical && IsEnemyDisarmed())
                    dmg = Math.Max(1, dmg / 2);
                dmg = ApplyEnemyDamageDealt(dmg);
                if (extraPct != 0)
                    dmg = (int)(dmg * (1.0 + extraPct / 100.0));

                bool bulwark = PlayerEffects.Any(e =>
                    string.Equals(e.Name, "Bulwark Shield", StringComparison.OrdinalIgnoreCase) && e.TurnsLeft > 0);
                bool isCrit = !bulwark && _rng.Next(100) < (int)Math.Round(Math.Max(0, Enemy.CritChance - TalentCombat.Chance(Player, "CritTaken")) * 100);
                if (isCrit) dmg = (int)(dmg * EnemyCritMultiplier);

                int angerBefore = Player.Mana;
                dmg = React(ReactionKind.Defense, dmg, spell, isCrit, result.Log);
                dmg = TalentsIncomingHit(dmg, isCrit, false, result.Log);
                dmg = AbsorbPlayerDamage(dmg, result.Log);
                Player.Hp = Math.Max(0, Player.Hp - dmg);
                result.Log.Add(new LogEntry(
                    $"     → {spell.SpellName} hits you for {dmg} {spell.School} damage!{(isCrit ? " ★ CRITICAL!" : "")}",
                    LogLevel.EnemyAttack));
                OnDamaged(toPlayer: true, dmg, result.Log);
                EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.DamageTaken, ActorIsPlayer = false, TargetIsPlayer = true, Amount = dmg, IsCritical = isCrit, SourceEngine = this });
                if (Player.ResourceType == ResourceType.Anger && Player.Mana != angerBefore)
                    result.Log.Add(new LogEntry($"  ⚡ Anger: +{Player.Mana - angerBefore} from the hit. ({Player.Mana}/{Player.MaxMana})", LogLevel.Resource));
            }

            // Damage over time on the player.
            if (spell.IsDamageOverTime && spell.DotDamageDuration.HasValue && Player.Hp > 0)
            {
                int perTurn = EnemySpellLibrary.GetDotPerTurn(spell, Enemy);
                var dot = new ActiveEffect($"{spell.SpellName} DoT", "dot", perTurn, spell.DotDamageDuration.Value, false)
                {
                    School = spell.School,
                    DotKind = spell.DotType,
                    Description = spell.Description ?? string.Empty
                };
                var active = ApplyOrRefreshEffect(PlayerEffects, dot, result.Log);
                if (active == dot)
                    result.Log.Add(new LogEntry(
                        $"     → You are afflicted with {spell.SpellName}! ({perTurn}/round × {dot.TurnsLeft} rounds)", LogLevel.DoT));
            }

            // Crowd control on the player (may have a chance to land).
            if (!string.IsNullOrEmpty(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue && Player.Hp > 0 &&
                !(spell.CrowdControlChance.HasValue && _rng.NextDouble() * 100 >= spell.CrowdControlChance.Value) &&
                !ResistedByTalent(spell.CrowdControlEffect, result.Log))
            {
                var fx = new ActiveEffect(spell.CrowdControlEffect, "cc", 0, TalentShorterCc(spell.CrowdControlEffect, spell.CrowdControlDuration.Value), false)
                {
                    Description = spell.Description ?? string.Empty
                };
                var active = ApplyOrRefreshEffect(PlayerEffects, fx, result.Log);
                if (active == fx && active.TurnsLeft > 0)
                {
                    string state = CrowdControl.Describe(CrowdControl.GetFamily(fx.Name));
                    result.Log.Add(new LogEntry(
                        $"     → You are {state} ({fx.Name}) for {active.TurnsLeft} rounds!", LogLevel.CC));
                }
            }
        }

        /// <summary>Talents like Iron Will: a chance to shrug off a stun, fear... Logs it when it happens.</summary>
        private bool ResistedByTalent(string ccName, List<LogEntry> log)
        {
            double chance = TalentCombat.CcResist(Player, CrowdControl.GetFamily(ccName));
            if (chance <= 0 || _rng.NextDouble() >= chance) return false;
            log.Add(new LogEntry($"     → You resist {ccName}!", LogLevel.CC));
            return true;
        }

        // ── Enemy attribute helpers ──────────────────────────────────────

        private bool IsEnemyImmuneTo(CcFamily family)
            => Enemy.CcImmunities.Contains(family) ||
               (family == CcFamily.Freeze && Enemy.CcImmunities.Contains(CcFamily.Root));

        /// <summary>
        /// Lowers damage by the enemy's resistance to that school.
        /// 100% or more = immune (0 damage). Negative = takes extra damage.
        /// </summary>
        private int ApplyEnemyResistance(int damage, SpellSchool school, List<LogEntry> log, string source)
        {
            int resist = Enemy.GetResistance(school);
            // Arcane Subtlety: your spells ignore some resistance (never turns it into a weakness).
            if (resist > 0 && resist < 100) resist = Math.Max(0, resist - TalentCombat.ResistIgnored(Player));
            if (resist == 0 || damage <= 0) return damage;

            if (resist >= 100)
            {
                log.Add(new LogEntry($"     → {Enemy.Name} is immune to {school}! ({source})", LogLevel.Miss));
                return 0;
            }

            int changed = Math.Max(1, (int)(damage * (1.0 - resist / 100.0)));
            string text = resist > 0
                ? $"     → {Enemy.Name} resists {resist}% of the {school} damage."
                : $"     → {Enemy.Name} is weak to {school}! (+{-resist}% damage)";
            log.Add(new LogEntry(text, resist > 0 ? LogLevel.Dim : LogLevel.Damage));
            return changed;
        }

        /// <summary>Rolls the enemy's on-hit effects (e.g. Toxic poison) after it hits you.</summary>
        private void ApplyEnemyOnHitEffects(List<LogEntry> log)
        {
            foreach (var onHit in Enemy.OnHitEffects)
            {
                if (_rng.Next(100) >= onHit.Chance) continue;

                int perTurn = Math.Max(1, Enemy.Atk * onHit.DamagePercentOfAtk / 100);
                var dot = new ActiveEffect(onHit.Name, "dot", perTurn, onHit.Turns, false)
                {
                    Description = $"{Enemy.Name}'s {onHit.Name}: {perTurn} damage per turn."
                };
                var active = ApplyOrRefreshEffect(PlayerEffects, dot, log);
                if (active == dot)
                    log.Add(new LogEntry(
                        $"  ☠ {Enemy.Name}'s hit gives you {onHit.Name}! ({perTurn}/round × {onHit.Turns} rounds)", LogLevel.DoT));
            }
        }

        // ── Spell bonus helpers ──────────────────────────────────────────

        /// <summary>The spell's bonuses of this type whose target status is on the enemy right now.</summary>
        private IEnumerable<SpellBonusData> GetActiveBonuses(Spell spell, string bonusType)
            => (spell.Bonuses ?? new List<SpellBonusData>()).Where(b =>
                string.Equals(b.BonusType, bonusType, StringComparison.OrdinalIgnoreCase) &&
                TargetHasStatus(EnemyEffects, b.TargetStatus));

        /// <summary>
        /// True when the target has a status: an effect whose name contains the text
        /// (e.g. "Flameshock" matches "Flameshock DoT"), or an active CC of that family
        /// (e.g. "Freeze" matches Frost Nova's Frozen and Freeze).
        /// </summary>
        internal static bool TargetHasStatus(List<ActiveEffect> effects, string status)
        {
            if (string.IsNullOrWhiteSpace(status)) return false;
            bool isFamily = Enum.TryParse(status, ignoreCase: true, out CcFamily family) && family != CcFamily.None;
            return effects.Any(e => e.TurnsLeft > 0 && !e.Broken &&
                (e.Name.Contains(status, StringComparison.OrdinalIgnoreCase) ||
                 (isFamily && CrowdControl.IsActive(e) && CrowdControl.GetFamily(e.Name) == family)));
        }

        private static string BonusLabel(SpellBonusData bonus)
            => string.IsNullOrWhiteSpace(bonus.Description) ? $"Target has {bonus.TargetStatus}" : bonus.Description;

        // ── Crowd control helpers ────────────────────────────────────────
        private static ActiveEffect? FindActiveCc(List<ActiveEffect> effects, CcFamily family)
            => effects.FirstOrDefault(e => CrowdControl.IsActive(e) && CrowdControl.GetFamily(e.Name) == family);

        private static bool HasCc(List<ActiveEffect> effects, CcFamily family)
            => FindActiveCc(effects, family) != null;

        private static bool IsRooted(List<ActiveEffect> effects)
            => effects.Any(e => CrowdControl.IsActive(e) && CrowdControl.IsRoot(CrowdControl.GetFamily(e.Name)));

        /// <summary>"frozen" for Frost Nova, "rooted" for other roots.</summary>
        private static string RootWord(List<ActiveEffect> effects)
            => HasCc(effects, CcFamily.Freeze) ? "frozen in place" : "rooted";

        private static bool IsLockedOut(List<ActiveEffect> effects, SpellSchool school)
            => effects.Any(e => CrowdControl.IsActive(e) &&
                                CrowdControl.GetFamily(e.Name) == CcFamily.Interrupt &&
                                e.LockedSchool == school);

        /// <summary>Disarm only hurts enemies that use weapons: not casters, and not Monks (they fight unarmed).</summary>
        private bool IsEnemyDisarmed()
            => !Enemy.IsCaster && !string.Equals(Enemy.Class, "Monk", StringComparison.OrdinalIgnoreCase) &&
               HasCc(EnemyEffects, CcFamily.Disarm);

        /// <summary>
        /// Why a CC stops the player from casting this spell, or null if it doesn't.
        /// Root stops melee attacks, Silence stops magic, an interrupt locks one school.
        /// </summary>
        /// <summary>Why crowd control stops the player casting this spell right now (silence, school lockout...), or null.</summary>
        public string? PlayerCcBlockReason(Spell spell) => GetPlayerCcBlockReason(spell);

        private string? GetPlayerCcBlockReason(Spell spell)
        {
            if (spell.IsMeleeAttack && IsRooted(PlayerEffects))
                return $"You are {RootWord(PlayerEffects)} and can't reach {Enemy.Name} with {spell.SpellName}.";
            // Silence and interrupts only stop cast spells. Weapon strikes, Monk punches
            // and kicks and other physical abilities still work.
            if (spell.IsSpellCast && HasCc(PlayerEffects, CcFamily.Silence))
                return $"You are silenced and can't cast {spell.SpellName}.";
            if (spell.IsSpellCast && IsLockedOut(PlayerEffects, spell.School))
                return $"You are locked out of {spell.School} spells and can't cast {spell.SpellName}.";
            return null;
        }

        /// <summary>
        /// Blind on the player: pick a random spell that can be cast right now.
        /// If nothing can be cast, the player just stumbles (waits).
        /// </summary>
        private PlayerAction PickRandomAction(List<LogEntry> log)
        {
            var usable = new List<int>();
            for (int i = 0; i < PlayerLoadout.Count; i++)
            {
                var spell = PlayerLoadout[i];
                bool ready = i >= SpellCooldowns.Length || SpellCooldowns[i] <= 0;
                if (ready && AreConditionsMet(spell, true) && CanAffordSpell(spell) &&
                    GetPlayerCcBlockReason(spell) == null)
                    usable.Add(i);
            }

            if (usable.Count == 0)
            {
                log.Add(new LogEntry("  You are disoriented and stumble around!", LogLevel.CC));
                return PlayerAction.Wait();
            }

            int slot = usable[_rng.Next(usable.Count)];
            log.Add(new LogEntry(
                $"  You are disoriented and use {PlayerLoadout[slot].SpellName} by mistake!", LogLevel.CC));
            return PlayerAction.Cast(slot);
        }

        /// <summary>
        /// Counterspell and other interrupts. A channel gets cut short. A caster is locked
        /// out of its spell school. A melee enemy isn't casting, so nothing happens.
        /// </summary>
        private void InterruptEnemy(Spell spell, ActionContext ctx, CombatActionResult result)
        {
            if (IsEnemyChanneling)
            {
                InterruptChannel(isPlayer: false, result.Log);
                return;
            }
            if (!Enemy.IsCaster)
            {
                result.Log.Add(new LogEntry(
                    $"     → {Enemy.Name} isn't casting anything, so there is nothing to interrupt.", LogLevel.Dim));
                return;
            }

            var lockout = new ActiveEffect(spell.CrowdControlEffect, "cc", 0, spell.CrowdControlDuration!.Value, false)
            {
                LockedSchool = Enemy.AttackSchool,
                Description = spell.Description ?? string.Empty
            };
            var active = ApplyOrRefreshEffect(EnemyEffects, lockout, result.Log);
            result.Log.Add(new LogEntry(
                $"     → {Enemy.Name} is interrupted and locked out of {Enemy.AttackSchool} spells for {active.TurnsLeft} rounds!",
                LogLevel.CC));
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusApplied, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Status = active, Context = ctx });
        }

        /// <summary>
        /// Call whenever a side takes damage. Incapacitate (Polymorph, Hex, Sleep) breaks on
        /// any damage. Fear breaks once the target has taken 20% of its max HP.
        /// This only marks the CC as broken; RemoveBrokenEffects takes it off later,
        /// so it is safe to call while an effect list is being looped over.
        /// </summary>
        private void OnDamaged(bool toPlayer, int amount, List<LogEntry> log)
        {
            if (amount <= 0) return;

            var effects = toPlayer ? PlayerEffects : EnemyEffects;
            int maxHp = toPlayer ? Player.MaxHp : EnemyMaxHP;
            int fearLimit = Math.Max(1, (int)(maxHp * CrowdControl.FearBreakPercent));

            foreach (var fx in effects)
            {
                if (!CrowdControl.IsActive(fx) || fx.UnbreakableByDamage) continue;
                var family = CrowdControl.GetFamily(fx.Name);
                if (!CrowdControl.BreaksOnDamage(family)) continue;

                fx.DamageTakenWhileActive += amount;
                bool breaks = family == CcFamily.Incapacitate || fx.DamageTakenWhileActive >= fearLimit;
                if (!breaks) continue;

                fx.Broken = true;
                fx.TurnsLeft = 0;
                string who = toPlayer ? "your" : $"{Enemy.Name}'s";
                log.Add(new LogEntry($"  💥 The damage breaks {who} {fx.Name}!", LogLevel.CC));
            }
        }

        /// <summary>Takes broken CC off both sides and tells listeners (e.g. Hex cleans up).</summary>
        private void RemoveBrokenEffects(CombatActionResult result)
        {
            foreach (bool playerSide in new[] { true, false })
            {
                var effects = playerSide ? PlayerEffects : EnemyEffects;
                foreach (var fx in effects.Where(e => e.Broken).ToList())
                {
                    effects.Remove(fx);
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusConsumed, ActorIsPlayer = playerSide, TargetIsPlayer = playerSide, Status = fx });
                }
            }
        }

        /// <summary>
        /// Like Polymorph in WoW: an incapacitated target heals 10% of its max HP
        /// at the end of each round, so you can't just sheep it and walk away for free.
        /// </summary>
        private void HealIncapacitated(CombatActionResult result)
        {
            var mine = FindActiveCc(PlayerEffects, CcFamily.Incapacitate);
            if (mine != null && Player.Hp > 0 && Player.Hp < Player.MaxHp)
            {
                int heal = Math.Max(1, (int)(Player.MaxHp * CrowdControl.IncapacitateHealPercent));
                Player.Hp = Math.Min(Player.MaxHp, Player.Hp + heal);
                result.Log.Add(new LogEntry($"  💚 You recover {heal} HP while incapacitated ({mine.Name}).", LogLevel.Heal));
            }

            var theirs = FindActiveCc(EnemyEffects, CcFamily.Incapacitate);
            if (theirs != null && EnemyCurrentHP > 0 && EnemyCurrentHP < EnemyMaxHP)
            {
                int heal = Math.Max(1, (int)(EnemyMaxHP * CrowdControl.IncapacitateHealPercent));
                EnemyCurrentHP = Math.Min(EnemyMaxHP, EnemyCurrentHP + heal);
                result.Log.Add(new LogEntry($"  💚 {Enemy.Name} recovers {heal} HP while incapacitated ({theirs.Name}).", LogLevel.Heal));
            }
        }

        // ── Private helpers ──────────────────────────────────────────────
        private void EndOfRound(CombatActionResult result)
        {
            TurnCount++;

            // Shift "this turn" combat memory (dodged / parried) into "last turn",
            // so reactive spells like OverPower can check it next round.
            PlayerMemory.StartTurn();
            EnemyMemory.StartTurn();

            // Cooldowns count down once per full round (your turn + the enemy's turn).
            // One started this round doesn't count down yet: casting a 3-round cooldown
            // spell in round 1 blocks it in rounds 2, 3 and 4, and it is ready in round 5.
            for (int i = 0; i < SpellCooldowns.Length; i++)
            {
                if (SpellCooldowns[i] > 0 && !_cooldownStartedThisRound[i])
                    SpellCooldowns[i]--;
            }
            Array.Clear(_cooldownStartedThisRound);
            foreach (var name in _enemySpellCooldowns.Keys.ToList())
            {
                if (_enemySpellCooldowns[name] > 0 && !_enemyCooldownStartedThisRound.Contains(name))
                    _enemySpellCooldowns[name]--;
            }
            _enemyCooldownStartedThisRound.Clear();

            // Enemy regeneration (e.g. Trolls, "Healing" prefix).
            if (Enemy.RegenPercent > 0 && EnemyCurrentHP > 0 && EnemyCurrentHP < EnemyMaxHP)
            {
                int regen = Math.Max(1, EnemyMaxHP * Enemy.RegenPercent / 100);
                EnemyCurrentHP = Math.Min(EnemyMaxHP, EnemyCurrentHP + regen);
                result.Log.Add(new LogEntry($"  ✦ {Enemy.Name} regenerates {regen} HP. ({EnemyCurrentHP}/{EnemyMaxHP})", LogLevel.Heal));
            }

            // Check if Enraged is suppressing all regen
            bool enrageActive = PlayerEffects.Any(e =>
                e.Type == "buff" && e.TurnsLeft > 0 &&
                string.Equals(e.Name, "Enraged", StringComparison.OrdinalIgnoreCase));

            if (enrageActive)
            {
                result.Log.Add(new LogEntry("  🔥 Enraged! HP and resource recovery suppressed.", LogLevel.System));
                return;
            }

            int spiritBonus = (Player.Spirit / 6) * 3;
            RegenStoredMana(spiritBonus, result.Log);
            int effectiveManaRegen = TalentRegen(GetPassiveResourceRegen(Player, spiritBonus));
            int effectiveHpRegen = Player.HpRegen + spiritBonus;

            if (effectiveManaRegen > 0 && Player.Mana < Player.MaxMana)
            {
                Player.Mana = Math.Min(Player.MaxMana, Player.Mana + effectiveManaRegen);
                string resName = Player.ResourceName.ToLower();
                result.Log.Add(new LogEntry(
                    $"  ✦ Passive regen: +{effectiveManaRegen} {resName}. ({Player.Mana}/{Player.MaxMana})",
                    LogLevel.Resource));
            }

            if (effectiveHpRegen > 0 && Player.Hp < Player.MaxHp)
            {
                Player.Hp = Math.Min(Player.MaxHp, Player.Hp + effectiveHpRegen);
                result.Log.Add(new LogEntry(
                    $"  ✦ Passive regen: +{effectiveHpRegen} HP. ({Player.Hp}/{Player.MaxHp})",
                    LogLevel.Heal));
            }
        }

        private List<LogEntry> TickEffects(CombatActionResult result, List<ActiveEffect> effects, bool affectsPlayer)
        {
            var log = new List<LogEntry>();
            var toRemove = new List<ActiveEffect>();

            // Loop over a copy: a spell listener can add or remove effects while a tick is running
            // (that used to crash with "Collection was modified"). New effects wait for next round.
            foreach (var fx in effects.ToList())
            {
                if (!effects.Contains(fx))
                    continue;   // removed by an earlier tick this round

                // Death is checked after every tick: once someone is down, stop ticking.
                if (Player.Hp <= 0 || EnemyCurrentHP <= 0)
                    break;

                // Broken CC is removed after the tick phase (RemoveBrokenEffects).
                if (fx.Broken)
                    continue;

                if (fx.Type == "dot")
                {
                    var tickEvt = new CombatEvent
                    {
                        Type = CombatEventType.BeforeEffectTick,
                        Status = fx,
                        ActorIsPlayer = !affectsPlayer,
                        SourceEngine = this
                    };
                    EmitCombatEvent(result, tickEvt);

                    int variance = _rng.Next(-2, 4);
                    int baseDot = tickEvt.DamageOverride.HasValue
                        ? tickEvt.DamageOverride.Value
                        : (int)(Math.Max(1, fx.Magnitude + variance) * tickEvt.DamageMultiplier);
                    int dot = baseDot;
                    if (fx.RampsEachTick)
                        dot = baseDot * Math.Max(1, fx.StackCount);
                    string stackInfo = fx.StackCount > 1 ? $" [{fx.StackCount}x]" : "";

                    // Haunt: stronger for every other DoT on the target.
                    if (fx.BonusPerOtherDotPercent > 0)
                    {
                        int otherDots = effects.Count(e => e != fx && e.Type == "dot" && e.TurnsLeft > 0);
                        if (otherDots > 0)
                        {
                            dot = (int)(dot * (1.0 + fx.BonusPerOtherDotPercent / 100.0 * otherDots));
                            stackInfo += $" [+{fx.BonusPerOtherDotPercent * otherDots}% from {otherDots} other DoT{(otherDots == 1 ? "" : "s")}]";
                        }
                    }

                    // Doom: counts down quietly, then hits hard on its last tick.
                    if (fx.BurstDamage > 0)
                    {
                        bool lastTick = !fx.SkipNextTick && fx.TurnsLeft <= 1;
                        if (!lastTick)
                        {
                            int turnsLeft = fx.TurnsLeft - (fx.SkipNextTick ? 0 : 1);
                            string target = affectsPlayer ? "you" : Enemy.Name;
                            log.Add(new LogEntry(
                                $"  ⏳ {fx.Name}: strikes {target} in {turnsLeft} round{(turnsLeft == 1 ? "" : "s")}…",
                                LogLevel.DoT));
                            dot = 0;
                        }
                        else
                        {
                            dot = fx.BurstDamage;
                            stackInfo += " 💀 BURST!";
                        }
                    }

                    // DoT and bleed ticks can crit (like modern WoW): your ticks use your
                    // crit chance and crit damage, the enemy's ticks use its own.
                    if (dot > 0 && fx.CanCrit && RollTickCrit(affectsPlayer, out double tickCritMult))
                    {
                        dot = (int)(dot * tickCritMult);
                        stackInfo += " ★ CRITICAL!";
                    }

                    if (DevMode)
                        log.Add(new LogEntry(
                            $"  [DBG] DoT tick '{fx.Name}': base {fx.Magnitude} + variance({variance:+#;-#;0}) × mult({tickEvt.DamageMultiplier:F2}) = {dot}",
                            LogLevel.Debug));
                    if (!affectsPlayer && dot > 0)
                        dot = ApplyEnemyResistance(dot, fx.School, log, fx.Name);

                    if (dot <= 0)
                    {
                        // Doom countdown, or the enemy is immune: nothing to deal this tick.
                    }
                    else if (affectsPlayer)
                    {
                        dot = AbsorbPlayerDamage(dot, log);
                        Player.Hp = Math.Max(0, Player.Hp - dot);
                        log.Add(new LogEntry(
                            $"  🔥 {fx.Name}{stackInfo}: you take {dot} damage. ({Player.Hp}/{Player.MaxHp} HP)",
                            LogLevel.DoT));
                        OnDamaged(toPlayer: true, dot, log);
                    }
                    else
                    {
                        EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - dot);
                        log.Add(new LogEntry(
                            $"  🔥 {fx.Name}{stackInfo}: {Enemy.Name} takes {dot} damage. ({EnemyCurrentHP}/{EnemyMaxHP} HP)",
                            LogLevel.DoT));
                        OnDamaged(toPlayer: false, dot, log);

                        // Leech heals from your DoTs too.
                        int leechHeal = GetLeechHealing(dot);
                        if (leechHeal > 0 && Player.Hp > 0)
                        {
                            Player.Hp = Math.Min(Player.MaxHp, Player.Hp + leechHeal);
                            log.Add(new LogEntry($"     → Leech: +{leechHeal} HP restored.", LogLevel.Heal));
                        }
                    }

                    // Ramping DoTs grow one stack per tick, up to the cap.
                    if (fx.RampsEachTick && fx.StackCount < fx.MaxStacks)
                        fx.StackCount++;
                }
                else if (fx.Type == "hot")
                {
                    var hotTickEvt = new CombatEvent
                    {
                        Type = CombatEventType.BeforeEffectTick,
                        Status = fx,
                        ActorIsPlayer = true,
                        SourceEngine = this
                    };
                    EmitCombatEvent(result, hotTickEvt);

                    Player.Hp = Math.Min(Player.MaxHp, Player.Hp + fx.Magnitude);
                    log.Add(new LogEntry(
                        $"  💚 {fx.Name}: +{fx.Magnitude} HP healed. ({Player.Hp}/{Player.MaxHp} HP)",
                        LogLevel.Heal));
                }
                else if (fx.Type == "debuff")
                {
                    // Duration-only debuff; no per-tick action needed.
                    // TurnsLeft is decremented below for all effect types.
                }

                if (fx.SkipNextTick)
                    fx.SkipNextTick = false;
                else
                    fx.TurnsLeft--;

                if (fx.TurnsLeft <= 0)
                    toRemove.Add(fx);
            }

            foreach (var fx in toRemove)
            {
                if (fx.Broken) continue;   // RemoveBrokenEffects takes care of it
                effects.Remove(fx);
                log.Add(new LogEntry($"  {fx.Name} fades.", LogLevel.Dim));
                EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusConsumed, ActorIsPlayer = affectsPlayer, TargetIsPlayer = affectsPlayer, Status = fx });
            }

            return log;
        }

        /// <summary>
        /// Crit roll for one damage-over-time tick. Ticks on the enemy use your crit chance and
        /// crit damage; ticks on you use the enemy's (Bulwark Shield still stops enemy crits).
        /// </summary>
        private bool RollTickCrit(bool onPlayer, out double multiplier)
        {
            if (onPlayer)
            {
                multiplier = EnemyCritMultiplier;
                bool bulwark = PlayerEffects.Any(e =>
                    string.Equals(e.Name, "Bulwark Shield", StringComparison.OrdinalIgnoreCase) && e.TurnsLeft > 0);
                return !bulwark && _rng.NextDouble() < Enemy.CritChance;
            }

            multiplier = _scaler.GetCritEffectMultiplier(Player.Level, Player.CritEffectRating);
            double chance = _scaler.GetCritChance(Player.Level, Player.CritRating)
                            + PlayerBuffTotal(e => e.CritModPercent) / 100.0;
            return _rng.NextDouble() < chance;
        }

        /// <summary>Leech healing for a given amount of damage the player dealt.</summary>
        private int GetLeechHealing(int damage)
        {
            if (Player.Leech <= 0 || damage <= 0) return 0;
            double leechPct = _scaler.GetLeechPercent(Player.Level, Player.Leech);
            return Math.Max(0, (int)(damage * leechPct));
        }

        private void EmitCombatEvent(CombatActionResult result, CombatEvent evt)
        {
            // Ensure SourceEngine is always available for listeners
            evt.SourceEngine ??= this;

            HandleActiveEffectReactions(result, evt, PlayerEffects, ownerIsPlayer: true);
            HandleActiveEffectReactions(result, evt, EnemyEffects, ownerIsPlayer: false);
            HandlePassiveModifierReactions(result, evt);
            _dispatcher.Publish(evt.Type, evt);

            // Flush any log entries listeners added via the ActionContext
            if (evt.Context != null && evt.Context.Log.Count > 0)
            {
                result.Log.AddRange(evt.Context.Log);
                evt.Context.Log.Clear();
            }

            // Flush log entries that context-less listeners (Grit, etc.) queued via GritPendingLog
            if (GritPendingLog.Count > 0)
            {
                result.Log.AddRange(GritPendingLog);
                GritPendingLog.Clear();
            }
        }

        private void HandleActiveEffectReactions(CombatActionResult result, CombatEvent evt, List<ActiveEffect> effects, bool ownerIsPlayer)
        {
            var consumed = new List<ActiveEffect>();
            foreach (var fx in effects)
            {
                if (!fx.MatchesEvent(evt.Type))
                    continue;

                if (_rng.NextDouble() > fx.ProcChance)
                    continue;

                if (fx.RefreshDurationOnTrigger > 0)
                {
                    fx.TurnsLeft = Math.Max(fx.TurnsLeft, fx.RefreshDurationOnTrigger);
                    result.Log.Add(new LogEntry($"  ↻ {fx.Name} duration refreshed to {fx.TurnsLeft}.", LogLevel.System));
                }

                if (fx.ReduceCooldownTurnsOnTrigger > 0)
                {
                    ReduceFirstActiveCooldown(fx.ReduceCooldownTurnsOnTrigger);
                    result.Log.Add(new LogEntry($"  ⏱ {fx.Name} reduces cooldown by {fx.ReduceCooldownTurnsOnTrigger}.", LogLevel.System));
                }

                if (fx.ConsumeOnTrigger)
                    consumed.Add(fx);
            }

            foreach (var fx in consumed)
            {
                effects.Remove(fx);
                result.Log.Add(new LogEntry($"  ✧ {fx.Name} is consumed.", LogLevel.System));
                EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusConsumed, ActorIsPlayer = ownerIsPlayer, TargetIsPlayer = ownerIsPlayer, Status = fx });
            }
        }

        private void HandlePassiveModifierReactions(CombatActionResult result, CombatEvent evt)
        {
            foreach (var spell in PlayerLoadout)
            {
                if (spell.PassiveModifiers == null || spell.PassiveModifiers.Count == 0)
                    continue;

                foreach (var modifier in spell.PassiveModifiers)
                {
                    if (!string.Equals(modifier.TriggerEventType, evt.Type.ToString(), StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (_rng.NextDouble() > modifier.ProcChance)
                        continue;

                    if (modifier.RefreshDurationTurns > 0)
                    {
                        var target = FindStatusByName(modifier.TargetSpellId);
                        if (target != null)
                        {
                            target.TurnsLeft = Math.Max(target.TurnsLeft, modifier.RefreshDurationTurns);
                            result.Log.Add(new LogEntry($"  ✧ {modifier.Name}: refreshed {target.Name}.", LogLevel.System));
                        }
                    }

                    if (modifier.ReduceCooldownTurns > 0)
                    {
                        ReduceCooldownForSpell(modifier.TargetSpellId, modifier.ReduceCooldownTurns);
                        result.Log.Add(new LogEntry($"  ✧ {modifier.Name}: reduced cooldown by {modifier.ReduceCooldownTurns}.", LogLevel.System));
                    }

                    if (modifier.ConsumeStack)
                    {
                        var consume = FindStatusByName(modifier.TargetSpellId);
                        if (consume != null)
                        {
                            PlayerEffects.Remove(consume);
                            EnemyEffects.Remove(consume);
                            result.Log.Add(new LogEntry($"  ✧ {modifier.Name}: consumed {consume.Name}.", LogLevel.System));
                            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusConsumed, ActorIsPlayer = true, TargetIsPlayer = false, Status = consume, Spell = spell });
                        }
                    }
                }
            }
        }

        private void ReduceFirstActiveCooldown(int amount)
        {
            for (int i = 0; i < SpellCooldowns.Length; i++)
            {
                if (SpellCooldowns[i] > 0)
                {
                    SpellCooldowns[i] = Math.Max(0, SpellCooldowns[i] - amount);
                    return;
                }
            }
        }

        public void ReduceAllCooldowns(int amount)
        {
            for (int i = 0; i < SpellCooldowns.Length; i++)
            {
                if (SpellCooldowns[i] > 0)
                    SpellCooldowns[i] = Math.Max(0, SpellCooldowns[i] - amount);
            }
        }

        public void ApplyDamageToEnemy(int amount)
        {
            EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - amount);
            OnDamaged(toPlayer: false, amount, GritPendingLog);
        }

        private void ReduceCooldownForSpell(string targetSpellId, int amount)
        {
            if (string.IsNullOrWhiteSpace(targetSpellId))
            {
                ReduceFirstActiveCooldown(amount);
                return;
            }

            for (int i = 0; i < PlayerLoadout.Count && i < SpellCooldowns.Length; i++)
            {
                if (string.Equals(PlayerLoadout[i].GetStableKey(), targetSpellId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(PlayerLoadout[i].SpellName, targetSpellId, StringComparison.OrdinalIgnoreCase))
                {
                    SpellCooldowns[i] = Math.Max(0, SpellCooldowns[i] - amount);
                    return;
                }
            }
        }

        public ActiveEffect ApplyOrRefreshEffect(
            List<ActiveEffect> effectList,
            ActiveEffect newEffect,
            List<LogEntry> log)
        {
            // Diminishing returns: repeated CC of the same family gets shorter, then immune.
            if (newEffect.Type == "cc")
            {
                var family = CrowdControl.GetFamily(newEffect.Name);

                // Some enemies ignore some CC (bosses can't be incapacitated, undead ignore Fear).
                if (ReferenceEquals(effectList, EnemyEffects) && IsEnemyImmuneTo(family))
                {
                    newEffect.TurnsLeft = 0;
                    log.Add(new LogEntry($"  ✗ {Enemy.Name} is immune to {newEffect.Name}!", LogLevel.CC));
                    return newEffect;   // not added
                }
                CcDiminishingReturns? dr =
                    ReferenceEquals(effectList, EnemyEffects) ? _enemyCcDr :
                    ReferenceEquals(effectList, PlayerEffects) ? _playerCcDr : null;

                if (dr != null && CrowdControl.HasDiminishingReturns(family))
                {
                    int baseTurns = newEffect.TurnsLeft;
                    int turns = dr.Apply(CrowdControl.DrCategory(family), baseTurns, TurnCount);
                    string who = ReferenceEquals(effectList, EnemyEffects) ? Enemy.Name : "You";
                    if (turns <= 0)
                    {
                        newEffect.TurnsLeft = 0;
                        log.Add(new LogEntry(
                            $"  ✗ {who} {(who == "You" ? "are" : "is")} immune to {newEffect.Name} (diminishing returns).",
                            LogLevel.CC));
                        return newEffect;   // not added
                    }
                    if (turns < baseTurns)
                    {
                        log.Add(new LogEntry(
                            $"  ↓ Diminishing returns: {newEffect.Name} lasts {turns} rounds instead of {baseTurns} rounds.",
                            LogLevel.CC));
                    }
                    newEffect.TurnsLeft = turns;
                }

                // If the target already acted this round, don't let the end-of-round
                // countdown eat the first turn of the CC.
                bool targetAlreadyActed =
                    (ReferenceEquals(effectList, EnemyEffects) && _enemyActedThisRound) ||
                    (ReferenceEquals(effectList, PlayerEffects) && _playerActedThisRound);
                if (targetAlreadyActed && family != CcFamily.Slow)
                    newEffect.SkipNextTick = true;
            }

            // A broken CC is on its way out, so a fresh one is added instead of refreshing it.
            var existing = effectList.FirstOrDefault(e => !e.Broken &&
                string.Equals(e.Name, newEffect.Name, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                existing.TurnsLeft = Math.Max(existing.TurnsLeft, newEffect.TurnsLeft);
                existing.Magnitude = newEffect.Magnitude;
                existing.SkipNextTick |= newEffect.SkipNextTick;
                existing.LockedSchool = newEffect.LockedSchool ?? existing.LockedSchool;
                if (newEffect.BurstDamage > 0)
                    existing.BurstDamage = newEffect.BurstDamage;

                // Ramping DoTs (Bane of Agony) keep their stacks; re-casting only refreshes.
                if (existing.RampsEachTick)
                {
                    log.Add(new LogEntry(
                        $"  ↻ {existing.Name} duration refreshed to {existing.TurnsLeft} rounds ({existing.StackCount} stacks kept).",
                        LogLevel.System));
                }
                else if (existing.MaxStacks > 1 && existing.StackCount < existing.MaxStacks)
                {
                    existing.StackCount++;
                    log.Add(new LogEntry(
                        $"  ↻ {existing.Name} stacks to {existing.StackCount}/{existing.MaxStacks}.",
                        LogLevel.System));
                }
                else
                {
                    log.Add(new LogEntry(
                        $"  ↻ {existing.Name} duration refreshed to {existing.TurnsLeft} rounds.",
                        LogLevel.System));
                }
                return existing;
            }

            effectList.Add(newEffect);
            return newEffect;
        }

        private ActiveEffect? FindStatusByName(string statusKey)
        {
            if (string.IsNullOrWhiteSpace(statusKey)) return null;

            return PlayerEffects.Concat(EnemyEffects).FirstOrDefault(e =>
                string.Equals(e.Name, statusKey, StringComparison.OrdinalIgnoreCase) ||
                e.Name.Contains(statusKey, StringComparison.OrdinalIgnoreCase));
        }

        public bool AreConditionsMet(Spell spell, bool casterIsPlayer)
        {
            if (spell.Conditions == null || spell.Conditions.Count == 0)
                return true;

            return spell.Conditions.All(c => EvaluateCondition(c, spell, casterIsPlayer));
        }

        private bool EvaluateCondition(SpellConditionData condition, Spell spell, bool casterIsPlayer)
        {
            var casterMemory = casterIsPlayer ? PlayerMemory : EnemyMemory;
            var targetEffects = casterIsPlayer ? EnemyEffects : PlayerEffects;

            switch (condition.ConditionType)
            {
                case "ConsecutiveCastsOfSpell":
                    if (!string.Equals(casterMemory.LastSpellCastId, spell.GetStableKey(), StringComparison.OrdinalIgnoreCase))
                        return false;
                    return casterMemory.ConsecutiveCastsOfLastSpell >= (int)condition.Value;

                // These check LAST turn's values (preserved in StartTurn) so OverPower
                // can fire on the player's NEXT turn after a dodge/parry.
                case "AfterSuccessfulParry":
                    return casterMemory.WasParriedLastTurn;

                case "AfterSuccessfulDodge":
                    return casterMemory.WasDodgedLastTurn;

                case "AfterSuccessfulParryOrDodge":
                    return casterMemory.WasParriedLastTurn || casterMemory.WasDodgedLastTurn;

                // Description holds an effect name on the caster, e.g. "Summon Beast" for Beast Stomp.
                case "CasterHasStatus":
                    var caster = casterIsPlayer ? PlayerEffects : EnemyEffects;
                    return caster.Any(e => e.TurnsLeft > 0 &&
                                           e.Name.Contains(condition.Description, StringComparison.OrdinalIgnoreCase));

                case "AfterOwnCrit":
                    return casterMemory.CritLastTurn;

                case "CasterManaAbovePercent":
                    return Player.MaxMana > 0 && (double)Player.Mana / Player.MaxMana * 100.0 > condition.Value;

                // Description holds a comma list of effect names or CC families, e.g. "Snare, Brittle".
                case "TargetHasAnyStatus":
                    return condition.Description.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .Any(status => targetEffects.Any(e => e.TurnsLeft > 0 &&
                            (e.Name.Contains(status, StringComparison.OrdinalIgnoreCase) ||
                             (e.Type == "cc" && string.Equals(CrowdControl.GetFamily(e.Name).ToString(), status, StringComparison.OrdinalIgnoreCase)))));

                // Charge: the enemy is channeling, or the caster is crowd controlled.
                case "EnemyChannelingOrCasterControlled":
                    return IsEnemyChanneling ||
                           PlayerEffects.Any(e => e.Type == "cc" && e.TurnsLeft > 0 && CrowdControl.GetFamily(e.Name) != CcFamily.None);

                case "CasterHpBelowPercent":
                    double hpPercent = (double)Player.Hp / Player.MaxHp * 100.0;
                    return hpPercent <= condition.Value;

                case "TargetHpBelowPercent":
                    if (EnemyMaxHP <= 0) return false;
                    double targetHpPercent = (double)EnemyCurrentHP / EnemyMaxHP * 100.0;
                    return targetHpPercent <= condition.Value;

                case "TargetHasStatus":
                    return targetEffects.Any(e => e.Name.Contains(condition.Description, StringComparison.OrdinalIgnoreCase));

                case "PerSpellCastStreakAtLeast":
                    return casterMemory.GetSpellStreak(condition.Description) >= (int)condition.Value;

                case "TargetIsFamily":
                {
                    // e.g. Hibernate: "Beast, Dragonkin". Families come from EnemyFrame (Beast, Undead, Humanoid...).
                    string family = casterIsPlayer ? EnemyFrame.FamilyOf(Enemy.Type) : "Humanoid";
                    return (condition.Description ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .Any(f => string.Equals(f, family, StringComparison.OrdinalIgnoreCase));
                }

                case "CasterHasChiStacks":
                    var casterEffects = casterIsPlayer ? PlayerEffects : EnemyEffects;
                    var chi = casterEffects.FirstOrDefault(e =>
                        string.Equals(e.Name, "Chi", StringComparison.OrdinalIgnoreCase));
                    return chi != null && chi.StackCount >= (int)condition.Value;

                default:
                    return true;
            }
        }

        private int ComputeEnemyDamage(out bool isCrit)
            => ComputeEnemyDamage(out isCrit, out _, canBeBlocked: false);

        /// <summary>
        /// Enemy melee damage against the player.
        /// When canBeBlocked is true, the player may block: a block subtracts
        /// the block value from the raw hit before armor, like a shield in WoW.
        /// Blocked hits cannot crit.
        /// </summary>
        private int ComputeEnemyDamage(out bool isCrit, out int blockedAmount, bool canBeBlocked, AttackOutcome? outcome = null)
        {
            int baseDmg = Enemy.Atk + _rng.Next(EnemyAtkVarianceMin, EnemyAtkVarianceMax);
            if (IsEnemyDisarmed())
                baseDmg = Math.Max(1, baseDmg / 2);   // Disarm: weapon hits deal half damage
            baseDmg = ApplyEnemyDamageDealt(baseDmg);
            blockedAmount = 0;

            // Apply armor/block modifiers from active player buff/debuff effects
            int effectiveArmor = Player.Armor;
            int effectiveBlock = Player.Block;
            int extraDamageTakenPct = 0;   // positive = take more damage (e.g. Recklessness)
            foreach (var fx in PlayerEffects)
            {
                if (fx.TurnsLeft <= 0) continue;
                if (fx.ArmorModPercent != 0)
                    effectiveArmor = (int)(effectiveArmor * (1.0 + fx.ArmorModPercent / 100.0));
                if (fx.BlockModPercent != 0)
                    effectiveBlock = (int)(effectiveBlock * (1.0 + fx.BlockModPercent / 100.0));
                if (fx.DamageTakenModPercent != 0)
                    extraDamageTakenPct += fx.DamageTakenModPercent;
            }
            effectiveArmor = Math.Max(0, effectiveArmor);
            effectiveBlock = Math.Max(0, effectiveBlock);

            // ── Shield block: chance to subtract a flat amount from the raw hit ──
            // With an attack-table outcome, the table already decided block and crit.
            bool blocks = outcome.HasValue
                ? outcome == AttackOutcome.Block && effectiveBlock > 0
                : canBeBlocked && effectiveBlock > 0 && _rng.NextDouble() < GetBlockChance(Player.Level, effectiveBlock);
            if (blocks)
            {
                int blockValue = GetBlockValue(effectiveBlock, Player.Strength);
                blockedAmount = Math.Min(baseDmg, blockValue);
                baseDmg -= blockedAmount;
            }

            int dmg = CalculateDamage(
                baseDmg,
                isPhysical: true,
                defenderLevel: Player.Level,
                 defenderArmorRating: effectiveArmor,
                defenderBlockRating: effectiveBlock,
                includeVariance: false);

            // Apply Recklessness-style damage taken amplification
            if (extraDamageTakenPct != 0)
                dmg = (int)(dmg * (1.0 + extraDamageTakenPct / 100.0));

            // Bulwark Shield prevents enemy crits
            bool bulwarkActive = PlayerEffects.Any(e =>
                string.Equals(e.Name, "Bulwark Shield", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);
            isCrit = outcome.HasValue
                ? !bulwarkActive && outcome == AttackOutcome.Crit
                : !bulwarkActive && blockedAmount == 0 && _rng.Next(100) < (int)Math.Round(Enemy.CritChance * 100);
            if (isCrit) dmg = (int)(dmg * EnemyCritMultiplier);
            return dmg;
        }

        /// <summary>
        /// Chance to block a physical hit. Uses the Block rating scaler, halved,
        /// so it tops out at 30%.
        /// </summary>
        internal static double GetBlockChance(int level, int blockRating)
            => _scaler.GetBlockMitigation(level, blockRating) * 0.5;

        /// <summary>
        /// How much damage one block soaks: a quarter of Block rating plus a tenth
        /// of Strength (Classic WoW: Strength also makes blocks bigger).
        /// </summary>
        internal static int GetBlockValue(int blockRating, int strength)
            => Math.Max(0, blockRating / 4 + strength / 10);

        private int CalculateDamage(
            int baseDamage,
            bool isPhysical,
            int defenderLevel,
            int defenderArmorRating,
            int defenderBlockRating,
            bool includeVariance = true)
            => CalculateDamage(
                baseDamage,
                isPhysical,
                defenderLevel,
                defenderArmorRating,
                defenderBlockRating,
                _rng,
                includeVariance);

        internal static int CalculateDamage(
            int baseDamage,
            bool isPhysical,
            int defenderLevel,
            int defenderArmorRating,
            int defenderBlockRating,
            Random rng,
            bool includeVariance = true)
        {
            int variance = (int)(baseDamage * 0.25f);
            int raw = includeVariance
                ? baseDamage + rng.Next(-variance, variance + 1)
                : baseDamage;
            double reduction;

            if (isPhysical)
            {
                reduction = _scaler.GetArmorMitigation(defenderLevel, defenderArmorRating);
            }
            else
            {
                reduction = _scaler.GetBlockMitigation(defenderLevel, defenderBlockRating);
            }

            return Math.Max(1, (int)(raw * (1.0 - reduction)));
        }
    }
}

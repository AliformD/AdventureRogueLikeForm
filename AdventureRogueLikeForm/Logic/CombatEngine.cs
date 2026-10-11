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
        Debug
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
        public Dictionary<string, int> PerSpellCastStreaks { get; } = new();

        public void StartTurn()
        {
            // Carry last-turn state forward BEFORE clearing current turn
            WasDodgedLastTurn = DodgedThisTurn;
            WasParriedLastTurn = ParriedThisTurn;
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
        /// <summary>True when a StrikesFirst spell was cast, overriding normal phase order this round.</summary>
        public bool SpellForcedPhase1 { get; set; }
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
        /// When true, the next TickEffects pass will skip decrementing TurnsLeft for this effect.
        /// Used for debuffs and self-buffs so the caster gets full effective turns before decay starts.
        /// DoTs, HoTs, and CC leave this false.
        /// </summary>
        public bool SkipNextTick;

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
    public class CombatEngine
    {
        // ── Balance constants ────────────────────────────────────────────
        private const float EnemyCritMultiplier = 1.5f;
        private const int EnemyCritChance = 12;   // 12%
        private const int EnemyAtkVarianceMin = -5;
        private const int EnemyAtkVarianceMax = 10;
        private const int EnemyResourceRegenPerTurn = 20;
        private const int PlayerManaRegenOnWait = 30;
        private const int EnergyRegenPerTurn = 25;

        // ── Stat scaler (shared default instance) ────────────────────────
        private static readonly CombatStatScaler _scaler = CombatStatScaler.Default;

        // ── Public read-only state (form reads these to update UI) ───────
        public Character Player { get; private set; } = null!;
        public Enemy Enemy { get; private set; } = null!;
        public List<Spell> PlayerLoadout { get; private set; } = new();
        public int EnemyCurrentHP { get; set; }
        public int EnemyMaxHP { get; set; }
        public int EnemyCurrentResource { get; private set; }

        /// <summary>True if the player is the Phase-1 actor this combat.
        /// Set once from speed at StartCombat and never changed.</summary>
        public bool PlayerGoesFirst { get; private set; }

        public bool CombatActive { get; private set; }
        public int TurnCount { get; private set; }

        /// <summary>When true, detailed damage formula breakdowns are appended to the
        /// combat log each turn. Controlled by the Dev Mode toggle on the main menu.</summary>
        public bool DevMode { get; set; }

        public CombatMemory PlayerMemory { get; private set; } = new();
        public CombatMemory EnemyMemory { get; private set; } = new();

        /// <summary>Per-slot cooldown remaining (0 = ready, >0 = turns left).</summary>
        public int[] SpellCooldowns { get; private set; } = new int[6];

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
                string stunText = appliedStun.TurnsLeft > 0 ? $" Stunned {appliedStun.TurnsLeft} turns." : "";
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
                string stunText = appliedStun.TurnsLeft > 0 ? $" Stunned {appliedStun.TurnsLeft} turns." : "";
                log.Add(new LogEntry($"  {Enemy.Name}'s channel interrupted!{stunText} Lost {loss} resource!", LogLevel.CC));
                return spell;
            }
        }

        // Internal RNG shared across the engine.
        private readonly Random _rng;

        public CombatEngine() : this(new Random()) { }

        /// <summary>Lets tests pass in a fixed Random so rolls are predictable.</summary>
        internal CombatEngine(Random rng)
        {
            _rng = rng;
        }

        // Diminishing returns on crowd control, one tracker per side.
        private readonly CcDiminishingReturns _playerCcDr = new();
        private readonly CcDiminishingReturns _enemyCcDr = new();

        // Event dispatcher for modular listener-based mechanics.
        private readonly CombatEventDispatcher _dispatcher = new();
        
        /// <summary>
        /// When true (set by StrikesFirst spells like Raging Blow), this round the player is treated
        /// as Phase 1 regardless of normal speed-based ordering. Reset in EndOfRound.
        /// </summary>
        private bool _forcedPhase1ThisRound;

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
            PlayerLoadout = loadout;
            EnemyMaxHP = enemy.HP;
            EnemyCurrentHP = enemy.HP;
            EnemyCurrentResource = 100;
            PlayerGoesFirst = player.EffectiveSpeed >= enemy.Spd;
            CombatActive = true;
            TurnCount = 0;
            SpellCooldowns = new int[6];
            PlayerEffects = new List<ActiveEffect>();
            EnemyEffects = new List<ActiveEffect>();
            PlayerMemory = new CombatMemory();
            EnemyMemory = new CombatMemory();
            _forcedPhase1ThisRound = false;
            _playerCcDr.Clear();
            _enemyCcDr.Clear();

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

        // ── Player actions ───────────────────────────────────────────────
        public CombatActionResult ExecutePlayerSpell(int slotIndex)
        {
            var result = new CombatActionResult();
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnStart, ActorIsPlayer = true });
            PlayerMemory.StartTurn();

            if (slotIndex < 0 || slotIndex >= PlayerLoadout.Count)
            {
                result.Log.Add(new LogEntry("  ✗ Invalid spell slot!", LogLevel.System));
                result.NotEnoughMana = true;
                return result;
            }

            var spell = PlayerLoadout[slotIndex];
            if (!AreConditionsMet(spell, true))
            {
                result.Log.Add(new LogEntry($"  ✗ Conditions not met for {spell.SpellName}.", LogLevel.System));
                result.NotEnoughMana = true;
                return result;
            }

            if (Player.Mana < spell.ResourceCost)
            {
                string resName = Player.ResourceName.ToLower();
                result.Log.Add(new LogEntry(
                    $"  ✗ Not enough {resName} to cast {spell.SpellName}! ({Player.Mana}/{spell.ResourceCost} {resName} needed)",
                    LogLevel.Resource));
                result.NotEnoughResource = true;
                return result;
            }

            Player.Mana -= spell.ResourceCost;
            PlayerMemory.RecordSpellCast(spell.GetStableKey());

            // ── Raging Blow / StrikesFirst ──────────────────────────────────
            if (spell.StrikesFirst)
            {
                _forcedPhase1ThisRound = true;
                result.SpellForcedPhase1 = true;
            }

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
                IsPhysical = spell.SpellRange == "Melee",
                CanMiss = spell.CanSpellMiss,
                Engine = this
            };

            result.Log.Add(new LogEntry($"\n  T{TurnCount + 1} ─── Your turn ───", LogLevel.Dim));
            result.Log.Add(new LogEntry($"  ⚡ You cast {spell.SpellName}!  [-{spell.ResourceCost} {Player.ResourceName.ToLower()}]", LogLevel.Damage));
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.SpellCastStarted, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });

            // ── Hit resolution ──────────────────────────────────────────
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.BeforeHitRoll, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });

            double hitChance = _scaler.GetHitChance(Player.Level, Player.HitRating);
            double hitRoll = _rng.NextDouble();
            ctx.IsHit = ctx.CanMiss ? hitRoll < hitChance : true;

            if (DevMode && ctx.CanMiss)
                result.Log.Add(new LogEntry(
                    $"  [DBG] Hit roll: {hitRoll:F3} vs {hitChance:F3} → {(ctx.IsHit ? "HIT" : "MISS")}",
                    LogLevel.Debug));

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.AfterHitResolved, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });

            if (!ctx.IsHit)
            {
                result.Log.Add(new LogEntry("     → Missed!", LogLevel.Miss));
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
                        defenderArmorRating: Enemy.Def,
                        defenderBlockRating: Enemy.Def);

                    if (DevMode)
                        result.Log.Add(new LogEntry(
                            $"  [DBG] Variance (±25%) + {(ctx.IsPhysical ? "armor" : "block")} mit ({mitigation:P1}): {ctx.BaseDamage} → {dmg}",
                            LogLevel.Debug));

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

                    // ── Crit resolution ─────────────────────────────────
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.BeforeCritRoll, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });

                    double critChance = _scaler.GetCritChance(Player.Level, Player.CritRating) + ctx.BonusCritChance;
                    double critRoll = _rng.NextDouble();
                    ctx.IsCrit = ctx.CritGuaranteed || critRoll < critChance;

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
                        double critMult = _scaler.GetCritEffectMultiplier(Player.Level, Player.CritEffectRating);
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

                    // ── Apply damage ────────────────────────────────────
                    EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - dmg);

                    string critStr = ctx.IsCrit ? " ★ CRITICAL!" : "";
                    result.Log.Add(new LogEntry(
                        $"     → {dmg} damage dealt to {Enemy.Name}.{critStr}",
                        ctx.IsCrit ? LogLevel.DamageCrit : LogLevel.Damage));

                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.SpellHit, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Amount = dmg, IsCritical = ctx.IsCrit, Context = ctx });
                    if (ctx.IsCrit)
                    {
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.CriticalHit, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Amount = dmg, IsCritical = true, Context = ctx });
                    }

                    // DamageApplied — leech listener handles healing from here
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.DamageApplied, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Amount = dmg, IsCritical = ctx.IsCrit, Context = ctx });

                    // TODO: Migrate to listener — mastery secondary effect
                    if (spell.HasSecondaryEffect && Player.MasteryRating > 0)
                    {
                        double finalProcChance = _scaler.GetFinalMasteryProcChance(
                            Player.Level, Player.MasteryRating, spell.BaseSecondaryProcChance);
                        if (_rng.NextDouble() < finalProcChance)
                        {
                            result.Log.Add(new LogEntry(
                                $"     → Mastery: secondary effect triggered! ({finalProcChance:P0} chance)",
                                LogLevel.Damage));
                        }
                    }
                }

                if (spell.HealAmount.HasValue && spell.HealAmount > 0)
                {
                    int heal = spell.HealAmount.Value;
                    Player.Hp = Math.Min(Player.MaxHp, Player.Hp + heal);
                    result.Log.Add(new LogEntry($"     → You restore {heal} HP.", LogLevel.Heal));
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.HealApplied, ActorIsPlayer = true, TargetIsPlayer = true, Amount = heal, Spell = spell, Context = ctx });
                }

                // TODO: Migrate to listener — HoT application
                if (spell.IsHealOverTime && spell.HotHealDuration.HasValue &&
                    (spell.HealAmount.HasValue || spell.HealPercentMaxHp.HasValue))
                {
                    int hotHeal = spell.HealPercentMaxHp.HasValue
                        ? Math.Max(1, (int)(Player.MaxHp * spell.HealPercentMaxHp.Value / 100.0))
                        : Math.Max(1, spell.HealAmount!.Value / spell.HotHealDuration.Value);
                    var effect = new ActiveEffect($"{spell.SpellName} HoT", "hot", hotHeal, spell.HotHealDuration.Value, true);
                    effect.Description = spell.Description ?? string.Empty;
                    var activeHot = ApplyOrRefreshEffect(PlayerEffects, effect, result.Log);
                    if (activeHot == effect)
                    {
                        result.Log.Add(new LogEntry(
                            $"     → Healing over time: +{hotHeal}/turn × {spell.HotHealDuration}t",
                            LogLevel.Heal));
                    }
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusApplied, ActorIsPlayer = true, TargetIsPlayer = true, Spell = spell, Status = activeHot, Context = ctx });
                }

                // TODO: Migrate to listener — CC application
                if (!string.IsNullOrEmpty(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue)
                {
                    var effect = new ActiveEffect(spell.CrowdControlEffect, "cc", 0, spell.CrowdControlDuration.Value, false);
                    effect.Description = spell.Description ?? string.Empty;
                    var activeCC = ApplyOrRefreshEffect(EnemyEffects, effect, result.Log);
                    if (activeCC.TurnsLeft > 0)
                    {
                        if (activeCC == effect)
                        {
                            result.Log.Add(new LogEntry(
                                $"     → {Enemy.Name} is {spell.CrowdControlEffect} for {activeCC.TurnsLeft}t!",
                                LogLevel.CC));
                        }
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusApplied, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Status = activeCC, Context = ctx });
                    }
                }

                // SpellCastCompleted — DoT listener handles DoT application from here
                EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.SpellCastCompleted, ActorIsPlayer = true, TargetIsPlayer = false, Spell = spell, Context = ctx });
            }

            if (spell.Cooldown > 0)
                SpellCooldowns[slotIndex] = spell.Cooldown;

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnEnd, ActorIsPlayer = true });
            ApplyPostActionChecks(result, PlayerEffects, isPlayerEffects: true);
            return result;
        }

        public CombatActionResult ExecutePlayerWait()
        {
            var result = new CombatActionResult();
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnStart, ActorIsPlayer = true });
            PlayerMemory.StartTurn();
       
            result.Log.Add(new LogEntry($"\n  T{TurnCount + 1} ─── Your turn ───", LogLevel.Dim));

            // Warriors (Anger) generate anger by being hit, not by waiting.
            // Energy users get flat energy regen instead of the generic mana regen on wait.
            if (Player.ResourceType == ResourceType.Anger)
            {
                result.Log.Add(new LogEntry("  ⏸  You wait and brace for impact.", LogLevel.Dim));
            }
            else
            {
                int waitRegen = Player.ResourceType == ResourceType.Energy
                    ? EnergyRegenPerTurn
                    : PlayerManaRegenOnWait;
                Player.Mana = Math.Min(Player.MaxMana, Player.Mana + waitRegen);
                result.Log.Add(new LogEntry(
                    $"  ⏸  You wait and regenerate {waitRegen} {Player.ResourceName.ToLower()}.", LogLevel.Resource));
            }

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnEnd, ActorIsPlayer = true });
            ApplyPostActionChecks(result, PlayerEffects, isPlayerEffects: true);
            return result;
        }

        public CombatActionResult ExecutePlayerConsumable(string itemName, string effectDescription)
        {
            var result = new CombatActionResult();
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnStart, ActorIsPlayer = true });
            PlayerMemory.StartTurn();

            result.Log.Add(new LogEntry($"\n  T{TurnCount + 1} ─── Your turn ───", LogLevel.Dim));
            result.Log.Add(new LogEntry($"  🧪 You used {itemName}! {effectDescription}", LogLevel.Heal));

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnEnd, ActorIsPlayer = true });
            ApplyPostActionChecks(result, PlayerEffects, isPlayerEffects: true);
            return result;
        }

        public CombatActionResult ExecutePlayerFlee()
        {
            var result = new CombatActionResult();
            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnStart, ActorIsPlayer = true });
            PlayerMemory.StartTurn();

            // A slowed (snared) enemy has half speed, so it is easier to run from.
            bool enemySlowed = EnemyEffects.Any(e =>
                e.Type == "cc" && e.TurnsLeft > 0 && CrowdControl.GetFamily(e.Name) == CcFamily.Slow);
            float enemySpeed = enemySlowed ? Enemy.Spd / 2f : Enemy.Spd;

            float fleeChance = Math.Clamp(
                0.4f + (Player.EffectiveSpeed - enemySpeed) * 0.01f, 0.15f, 0.75f);

            if (_rng.NextDouble() < fleeChance)
            {
                CombatActive = false;
                result.Fled = true;
                result.CombatEnded = true;
                result.Log.Add(new LogEntry("\n  ↩  You successfully fled from battle!", LogLevel.Heal));
            }
            else
            {
                result.Log.Add(new LogEntry("\n  ↩  You failed to flee!", LogLevel.EnemyAttack));
            }

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnEnd, ActorIsPlayer = true });

            // A failed flee still uses up your turn, so run the normal end-of-turn step
            // (effects tick, and the round ends if you are the slower side).
            if (!result.Fled)
                ApplyPostActionChecks(result, PlayerEffects, isPlayerEffects: true);
            return result;
        }

        // ── Enemy turn ───────────────────────────────────────────────────
        public CombatActionResult ExecuteEnemyTurn()
        {
            var result = new CombatActionResult();
            if (!CombatActive) return result;

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnStart, ActorIsPlayer = false });
            EnemyMemory.StartTurn();

            result.Log.Add(new LogEntry(
                $"\n  T{TurnCount + 1} ─── {Enemy.Name}'s turn ───", LogLevel.EnemyAttack));

            // Any CC whose family stops actions (stun, incapacitate, fear, freeze) skips the turn.
            var blockingCC = EnemyEffects.FirstOrDefault(e => CrowdControl.PreventsAction(e));

            if (blockingCC != null)
            {
                string state = CrowdControl.Describe(CrowdControl.GetFamily(blockingCC.Name));
                result.Log.Add(new LogEntry(
                    $"  {Enemy.Name} is {state} ({blockingCC.Name}) and cannot act!", LogLevel.CC));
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
                        ApplyPostActionChecks(result, EnemyEffects, isPlayerEffects: false);
                        return result;
                    }
                }

                double dodgeChance = _scaler.GetDodgeChance(Player.Level, Player.DodgeRating);
                if (_rng.NextDouble() < dodgeChance)
                {
                    PlayerMemory.DodgedThisTurn = true;
                    result.Log.Add(new LogEntry($"  You dodge {Enemy.Name}'s attack!", LogLevel.Dodge));
                    EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.Dodge, ActorIsPlayer = true, TargetIsPlayer = true });
                }
                else
                {
                    double parryChance = _scaler.GetParryChance(Player.Level, Player.ParryRating);
                    if (_rng.NextDouble() < parryChance)
                    {
                        PlayerMemory.ParriedThisTurn = true;
                        int dmg = ComputeEnemyDamage(out bool isCrit);
                        dmg = Math.Max(1, dmg / 2);
                        int angerBefore = Player.Mana;
                        Player.Hp = Math.Max(0, Player.Hp - dmg);
                        string crit = isCrit ? " ★ CRITICAL!" : "";
                        result.Log.Add(new LogEntry(
                            $"  You parry {Enemy.Name}'s attack! ({dmg} damage){crit}", LogLevel.Parry));
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.Parry, ActorIsPlayer = true, TargetIsPlayer = true, Amount = dmg, IsCritical = isCrit, SourceEngine = this });
                        // Log anger gained (warrior only)
                        if (Player.ResourceType == ResourceType.Anger && Player.Mana != angerBefore)
                            result.Log.Add(new LogEntry($"  ⚡ Anger: +{Player.Mana - angerBefore} from parry. ({Player.Mana}/{Player.MaxMana})", LogLevel.Resource));
                    }
                    else
                    {
                        int dmg = ComputeEnemyDamage(out bool isCrit, out int blocked, canBeBlocked: true);
                        int angerBefore = Player.Mana;
                        Player.Hp = Math.Max(0, Player.Hp - dmg);
                        string crit = isCrit ? " ★ CRITICAL!" : "";
                        string blockStr = blocked > 0 ? $" (🛡 {blocked} blocked)" : "";
                        result.Log.Add(new LogEntry(
                            $"  ⚡ {Enemy.Name} attacks for {dmg} damage!{crit}{blockStr}", LogLevel.EnemyAttack));
                        EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.DamageTaken, ActorIsPlayer = false, TargetIsPlayer = true, Amount = dmg, IsCritical = isCrit, SourceEngine = this });
                        // Log anger gained (warrior only)
                        if (Player.ResourceType == ResourceType.Anger && Player.Mana != angerBefore)
                            result.Log.Add(new LogEntry($"  ⚡ Anger: +{Player.Mana - angerBefore} from {(isCrit ? "crit" : "hit")}. ({Player.Mana}/{Player.MaxMana})", LogLevel.Resource));
                    }
                }

                EnemyCurrentResource = Math.Min(100, EnemyCurrentResource + EnemyResourceRegenPerTurn);
            }

            EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.TurnEnd, ActorIsPlayer = false });
            ApplyPostActionChecks(result, EnemyEffects, isPlayerEffects: false);
            return result;
        }

        // ── Private helpers ──────────────────────────────────────────────
        private void ApplyPostActionChecks(
            CombatActionResult result,
            List<ActiveEffect> effects,
            bool isPlayerEffects)
        {
            result.Log.AddRange(TickEffects(result, effects, isPlayerEffects));

            if (EnemyCurrentHP <= 0 || Player.Hp <= 0)
            {
                CombatActive = false;
                result.CombatEnded = true;
                result.Victory = EnemyCurrentHP <= 0 && Player.Hp > 0;
                return;
            }

            // _forcedPhase1ThisRound makes the player act as Phase 1 this round regardless of speed.
            bool effectivePlayerGoesFirst = PlayerGoesFirst || _forcedPhase1ThisRound;
            bool isPhase2 =
                (isPlayerEffects && !effectivePlayerGoesFirst) ||
                (!isPlayerEffects && effectivePlayerGoesFirst);

            if (isPhase2)
                EndOfRound(result);
        }

        private void EndOfRound(CombatActionResult result)
        {
            TurnCount++;
            _forcedPhase1ThisRound = false;

            for (int i = 0; i < SpellCooldowns.Length; i++)
            {
                if (SpellCooldowns[i] > 0)
                    SpellCooldowns[i]--;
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
            // Warriors (Anger) generate anger by being hit, not from passive regen.
            // Energy users (Monk, Rogue) get flat 25/turn — no spirit bonus.
            int effectiveManaRegen;
            if (Player.ResourceType == ResourceType.Anger)
                effectiveManaRegen = 0;
            else if (Player.ResourceType == ResourceType.Energy)
                effectiveManaRegen = EnergyRegenPerTurn;
            else
                effectiveManaRegen = Player.ManaRegen + spiritBonus;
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

            foreach (var fx in effects)
            {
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
                    string stackInfo = fx.StackCount > 1 ? $" [{fx.StackCount}x]" : "";
                    if (DevMode)
                        log.Add(new LogEntry(
                            $"  [DBG] DoT tick '{fx.Name}': base {fx.Magnitude} + variance({variance:+#;-#;0}) × mult({tickEvt.DamageMultiplier:F2}) = {dot}",
                            LogLevel.Debug));
                    if (affectsPlayer)
                    {
                        Player.Hp = Math.Max(0, Player.Hp - dot);
                        log.Add(new LogEntry(
                            $"  🔥 {fx.Name}{stackInfo}: you take {dot} damage. ({Player.Hp}/{Player.MaxHp} HP)",
                            LogLevel.DoT));
                    }
                    else
                    {
                        EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - dot);
                        log.Add(new LogEntry(
                            $"  🔥 {fx.Name}{stackInfo}: {Enemy.Name} takes {dot} damage. ({EnemyCurrentHP}/{EnemyMaxHP} HP)",
                            LogLevel.DoT));
                    }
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
                effects.Remove(fx);
                log.Add(new LogEntry($"  {fx.Name} fades.", LogLevel.Dim));
                EmitCombatEvent(result, new CombatEvent { Type = CombatEventType.StatusConsumed, ActorIsPlayer = affectsPlayer, TargetIsPlayer = affectsPlayer, Status = fx });
            }

            return log;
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
                CcDiminishingReturns? dr =
                    ReferenceEquals(effectList, EnemyEffects) ? _enemyCcDr :
                    ReferenceEquals(effectList, PlayerEffects) ? _playerCcDr : null;

                if (dr != null && CrowdControl.PreventsAction(family))
                {
                    int baseTurns = newEffect.TurnsLeft;
                    int turns = dr.Apply(family, baseTurns, TurnCount);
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
                            $"  ↓ Diminishing returns: {newEffect.Name} lasts {turns}t instead of {baseTurns}t.",
                            LogLevel.CC));
                    }
                    newEffect.TurnsLeft = turns;
                }
            }

            var existing = effectList.FirstOrDefault(e =>
                string.Equals(e.Name, newEffect.Name, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                existing.TurnsLeft = Math.Max(existing.TurnsLeft, newEffect.TurnsLeft);
                existing.Magnitude = newEffect.Magnitude;

                if (existing.MaxStacks > 1 && existing.StackCount < existing.MaxStacks)
                {
                    existing.StackCount++;
                    log.Add(new LogEntry(
                        $"  ↻ {existing.Name} stacks to {existing.StackCount}/{existing.MaxStacks}.",
                        LogLevel.System));
                }
                else
                {
                    log.Add(new LogEntry(
                        $"  ↻ {existing.Name} duration refreshed to {existing.TurnsLeft}t.",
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
        private int ComputeEnemyDamage(out bool isCrit, out int blockedAmount, bool canBeBlocked)
        {
            int baseDmg = Enemy.Atk + _rng.Next(EnemyAtkVarianceMin, EnemyAtkVarianceMax);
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
            if (canBeBlocked && effectiveBlock > 0 &&
                _rng.NextDouble() < GetBlockChance(Player.Level, effectiveBlock))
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
            isCrit = !bulwarkActive && blockedAmount == 0 && _rng.Next(100) < EnemyCritChance;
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

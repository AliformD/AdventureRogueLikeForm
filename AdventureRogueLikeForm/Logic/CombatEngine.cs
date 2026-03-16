using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    // ── Log entry returned to the form for display ─────────────────────────
    public enum LogLevel
    {
        Dim, Header, Damage, DamageCrit, Heal, DoT, CC, Miss,
        EnemyAttack, Gold, Mana, System
    }

    public class LogEntry
    {
        public string   Text  { get; }
        public LogLevel Level { get; }
        public LogEntry(string text, LogLevel level) { Text = text; Level = level; }
    }

    // ── Result returned from every engine action call ──────────────────────
    public class CombatActionResult
    {
        public List<LogEntry> Log           { get; } = new();
        public bool           CombatEnded   { get; set; }
        public bool           Victory       { get; set; }   // valid only if CombatEnded
        public bool           Fled          { get; set; }   // player fled successfully
        public bool           NotEnoughMana { get; set; }   // cast blocked; player keeps their turn
    }

    public enum EffectType
    {
        DamageOverTime,
        HealOverTime,
        CrowdControl,
        Status
    }

    public enum EffectStackingRule
    {
        Independent,
        RefreshDuration,
        Replace
    }

    public enum EffectHook
    {
        OnApply,
        OnTickStart,
        OnTickEnd,
        OnExpire,
        OnEvent
    }

    public enum CombatEventType
    {
        PlayerSpellCast,
        EnemyAttack,
        DamageApplied,
        HealingApplied
    }

    // ── Effect instance (DoT / HoT / CC / tagged statuses) ────────────────
    public class EffectInstance
    {
        public int                 InstanceId;
        public string              Name;
        public EffectType          Type;
        public string              SourceEntityId;
        public string              TargetEntityId;
        public int                 RemainingTurns;
        public int                 StackCount;
        public int                 MaxStacks;
        public EffectStackingRule  StackingRule;
        public string?             Stat;
        public int                 Magnitude;
        public bool                IsBuff;
        public HashSet<string>     Tags;

        public EffectInstance(
            string name,
            EffectType type,
            string sourceEntityId,
            string targetEntityId,
            int remainingTurns,
            int stackCount,
            int maxStacks,
            EffectStackingRule stackingRule,
            string? stat,
            int magnitude,
            bool isBuff,
            IEnumerable<string>? tags = null)
        {
            Name           = name;
            Type           = type;
            SourceEntityId = sourceEntityId;
            TargetEntityId = targetEntityId;
            RemainingTurns = remainingTurns;
            StackCount     = stackCount;
            MaxStacks      = Math.Max(1, maxStacks);
            StackingRule   = stackingRule;
            Stat           = stat;
            Magnitude      = magnitude;
            IsBuff         = isBuff;
            Tags           = new HashSet<string>(tags ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }

        public bool HasTag(string tag) => Tags.Contains(tag);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  COMBAT ENGINE — pure game logic, no WinForms references
    // ══════════════════════════════════════════════════════════════════════
    public class CombatEngine
    {
        // ── Balance constants ────────────────────────────────────────────
        private const float EnemyCritMultiplier        = 1.5f;
        private const int   EnemyCritChance            = 12;   // 12%
        private const int   EnemyAtkVarianceMin        = -5;
        private const int   EnemyAtkVarianceMax        = 10;
        private const int   EnemyArmorDivisor          = 4;
        private const int   EnemyResourceRegenPerTurn  = 20;
        private const int   PlayerManaRegenOnWait      = 30;

        // ── Stat scaler (shared default instance) ────────────────────────
        private static readonly CombatStatScaler _scaler = CombatStatScaler.Default;

        // ── Public read-only state (form reads these to update UI) ───────
        public Character         Player               { get; private set; } = null!;
        public Enemy             Enemy                { get; private set; } = null!;
        public List<Spell>       PlayerLoadout        { get; private set; } = new();
        public int               EnemyCurrentHP       { get; private set; }
        public int               EnemyMaxHP           { get; private set; }
        public int               EnemyCurrentResource { get; private set; }

        /// <summary>True if the player is the Phase-1 actor this combat.
        /// Set once from speed at StartCombat and never changed.</summary>
        public bool              PlayerGoesFirst      { get; private set; }

        public bool              CombatActive         { get; private set; }
        public int               TurnCount            { get; private set; }

        /// <summary>Per-slot cooldown remaining (0 = ready, >0 = turns left).</summary>
        public int[]             SpellCooldowns       { get; private set; } = new int[6];

        public const string PlayerEntityId = "player";
        public const string EnemyEntityId  = "enemy";

        public List<EffectInstance> ActiveEffects      { get; private set; } = new();
        public List<EffectInstance> PlayerEffects =>
            ActiveEffects.Where(e => e.TargetEntityId == PlayerEntityId).ToList();
        public List<EffectInstance> EnemyEffects  =>
            ActiveEffects.Where(e => e.TargetEntityId == EnemyEntityId).ToList();

        // Internal RNG shared across the engine.
        private readonly Random _rng = new Random();
        private int _nextEffectInstanceId = 1;

        // ── Initialization ───────────────────────────────────────────────
        /// <summary>
        /// Resets and starts a new combat encounter.
        /// </summary>
        public void StartCombat(Character player, Enemy enemy, List<Spell> loadout)
        {
            Player               = player;
            Enemy                = enemy;
            PlayerLoadout        = loadout;
            EnemyMaxHP           = enemy.HP;
            EnemyCurrentHP       = enemy.HP;
            EnemyCurrentResource = 100;
            PlayerGoesFirst      = player.EffectiveSpeed >= enemy.Spd;
            CombatActive         = true;
            TurnCount            = 0;
            SpellCooldowns       = new int[6];
            ActiveEffects        = new List<EffectInstance>();
            _nextEffectInstanceId = 1;
        }

        // ── Player actions ───────────────────────────────────────────────

        /// <summary>Player casts the spell in the given loadout slot.</summary>
        public CombatActionResult ExecutePlayerSpell(int slotIndex)
        {
            var result = new CombatActionResult();
            if (slotIndex < 0 || slotIndex >= PlayerLoadout.Count)
            {
                result.Log.Add(new LogEntry("  ✗ Invalid spell slot!", LogLevel.System));
                result.NotEnoughMana = true;
                return result;
            }
            var spell  = PlayerLoadout[slotIndex];

            // Mana check — block the cast and return the turn to the player
            if (Player.Mana < spell.ManaCost)
            {
                result.Log.Add(new LogEntry(
                    $"  ✗ Not enough mana to cast {spell.SpellName}! ({Player.Mana}/{spell.ManaCost} mana needed)",
                    LogLevel.Mana));
                result.NotEnoughMana = true;
                return result;
            }

            // Deduct mana cost
            Player.Mana -= spell.ManaCost;

            result.Log.Add(new LogEntry($"\n  T{TurnCount + 1} ─── Your turn ───", LogLevel.Dim));
            result.Log.Add(new LogEntry($"  ⚡ You cast {spell.SpellName}!  [-{spell.ManaCost} mana]", LogLevel.Damage));

            // Hit check — scaled from HitRating (floor 70%, cap 100%)
            double hitChance = _scaler.GetHitChance(Player.Level, Player.HitRating);
            if (_rng.NextDouble() >= hitChance)
            {
                result.Log.Add(new LogEntry("     → Missed!", LogLevel.Miss));
            }
            else
            {
                // ── Direct damage ────────────────────────────────────────
                if (spell.Damage.HasValue && spell.Damage > 0)
                {
                    bool isPhysical = spell.SpellRange == "Melee";
                    int  scalingStat = isPhysical ? Player.AttackPower : Player.SpellPower;
                    int  baseDamage  = spell.Damage.Value + (int)(spell.ScalingModifier * scalingStat);
                    int  dmg         = CalculateDamage(baseDamage, isPhysical);

                    // Crit roll — scaled from CritRating
                    double critChance = _scaler.GetCritChance(Player.Level, Player.CritRating);
                    bool   isCrit     = _rng.NextDouble() < critChance;
                    if (isCrit)
                    {
                        double critMult = _scaler.GetCritEffectMultiplier(Player.Level, Player.CritEffectRating);
                        dmg = (int)(dmg * critMult);
                    }

                    int hpBefore   = EnemyCurrentHP;
                    EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - dmg);

                    string critStr = isCrit ? " ★ CRITICAL!" : "";
                    result.Log.Add(new LogEntry(
                        $"     → {dmg} damage dealt to {Enemy.Name}.{critStr}",
                        isCrit ? LogLevel.DamageCrit : LogLevel.Damage));

                    // Leech — scaled from LeechRating
                    if (Player.Leech > 0)
                    {
                        double leechPct = _scaler.GetLeechPercent(Player.Level, Player.Leech);
                        int    healing  = Math.Max(0, (int)(dmg * leechPct));
                        if (healing > 0)
                        {
                            Player.Hp = Math.Min(Player.MaxHp, Player.Hp + healing);
                            result.Log.Add(new LogEntry(
                                $"     → Leech: +{healing} HP restored.", LogLevel.Heal));
                        }
                    }

                    // Mastery — only for spells that have a secondary effect
                    if (spell.HasSecondaryEffect && Player.MasteryRating > 0)
                    {
                        double finalProcChance = _scaler.GetFinalMasteryProcChance(
                            Player.Level, Player.MasteryRating, spell.BaseSecondaryProcChance);
                        if (_rng.NextDouble() < finalProcChance)
                        {
                            // Secondary effect triggered — placeholder log until effect handling is implemented
                            result.Log.Add(new LogEntry(
                                $"     → Mastery: secondary effect triggered! ({finalProcChance:P0} chance)",
                                LogLevel.Damage));
                        }
                    }
                }

                // ── Direct heal ──────────────────────────────────────────
                if (spell.HealAmount.HasValue && spell.HealAmount > 0)
                {
                    int heal  = spell.HealAmount.Value;
                    Player.Hp = Math.Min(Player.MaxHp, Player.Hp + heal);
                    result.Log.Add(new LogEntry($"     → You restore {heal} HP.", LogLevel.Heal));
                }

                // ── Damage over time ─────────────────────────────────────
                if (spell.IsDamageOverTime && spell.DotDamageDuration.HasValue)
                {
                    int dotDmg = (spell.Damage ?? 10) / spell.DotDamageDuration.Value;
                    ApplyEffect(result, new EffectInstance(
                        name: $"{spell.SpellName} DoT",
                        type: EffectType.DamageOverTime,
                        sourceEntityId: PlayerEntityId,
                        targetEntityId: EnemyEntityId,
                        remainingTurns: spell.DotDamageDuration.Value,
                        stackCount: 1,
                        maxStacks: 5,
                        stackingRule: EffectStackingRule.RefreshDuration,
                        stat: "Health",
                        magnitude: dotDmg,
                        isBuff: false,
                        tags: new[] { "DoT", spell.SpellName, "Rend" }));
                }

                // ── Heal over time ───────────────────────────────────────
                if (spell.IsHealOverTime && spell.HotHealDuration.HasValue && spell.HealAmount.HasValue)
                {
                    int hotHeal = spell.HealAmount.Value / spell.HotHealDuration.Value;
                    ApplyEffect(result, new EffectInstance(
                        name: $"{spell.SpellName} HoT",
                        type: EffectType.HealOverTime,
                        sourceEntityId: PlayerEntityId,
                        targetEntityId: PlayerEntityId,
                        remainingTurns: spell.HotHealDuration.Value,
                        stackCount: 1,
                        maxStacks: 3,
                        stackingRule: EffectStackingRule.RefreshDuration,
                        stat: "Health",
                        magnitude: hotHeal,
                        isBuff: true,
                        tags: new[] { "HoT", spell.SpellName, "ChanneledLock" }));
                }

                // ── Crowd control ────────────────────────────────────────
                if (!string.IsNullOrEmpty(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue)
                {
                    ApplyEffect(result, new EffectInstance(
                        name: spell.CrowdControlEffect,
                        type: EffectType.CrowdControl,
                        sourceEntityId: PlayerEntityId,
                        targetEntityId: EnemyEntityId,
                        remainingTurns: spell.CrowdControlDuration.Value,
                        stackCount: 1,
                        maxStacks: 1,
                        stackingRule: EffectStackingRule.Replace,
                        stat: null,
                        magnitude: 0,
                        isBuff: false,
                        tags: new[] { spell.CrowdControlEffect, "Frozen" }));
                }
            }

            // Start cooldown for this spell slot
            if (spell.Cooldown > 0)
                SpellCooldowns[slotIndex] = spell.Cooldown;

            TriggerEventHooks(result, CombatEventType.PlayerSpellCast, PlayerEntityId, EnemyEntityId);

            // Post-action checks
            ApplyPostActionChecks(result, PlayerEntityId);
            return result;
        }

        /// <summary>Player waits, regenerating mana.</summary>
        public CombatActionResult ExecutePlayerWait()
        {
            var result = new CombatActionResult();

            Player.Mana = Math.Min(Player.MaxMana, Player.Mana + PlayerManaRegenOnWait);
            result.Log.Add(new LogEntry($"\n  T{TurnCount + 1} ─── Your turn ───", LogLevel.Dim));
            result.Log.Add(new LogEntry(
                $"  ⏸  You wait and regenerate {PlayerManaRegenOnWait} mana.", LogLevel.Mana));

            ApplyPostActionChecks(result, PlayerEntityId);
            return result;
        }

        /// <summary>
        /// Handles turn-sequencing when the player uses a consumable item.
        /// The item effect is applied externally; this method handles post-action
        /// checks (DoT/HoT ticks, death checks, passive regen, turn advancement).
        /// </summary>
        public CombatActionResult ExecutePlayerConsumable(string itemName, string effectDescription)
        {
            var result = new CombatActionResult();
            result.Log.Add(new LogEntry($"\n  T{TurnCount + 1} ─── Your turn ───", LogLevel.Dim));
            result.Log.Add(new LogEntry($"  🧪 You used {itemName}! {effectDescription}", LogLevel.Heal));
            ApplyPostActionChecks(result, PlayerEntityId);
            return result;
        }

        /// <summary>Player attempts to flee. If Fled is true, combat is over.</summary>
        public CombatActionResult ExecutePlayerFlee()
        {
            var result = new CombatActionResult();

            float fleeChance = Math.Clamp(
                0.4f + (Player.EffectiveSpeed - Enemy.Spd) * 0.01f, 0.15f, 0.75f);

            if (_rng.NextDouble() < fleeChance)
            {
                CombatActive         = false;
                result.Fled          = true;
                result.CombatEnded   = true;
                result.Log.Add(new LogEntry("\n  ↩  You successfully fled from battle!", LogLevel.Heal));
            }
            else
            {
                result.Log.Add(new LogEntry("\n  ↩  You failed to flee!", LogLevel.EnemyAttack));
            }

            return result;
        }

        // ── Enemy turn ───────────────────────────────────────────────────

        /// <summary>Execute the enemy's action phase. Called from the form's timer callback.</summary>
        public CombatActionResult ExecuteEnemyTurn()
        {
            var result = new CombatActionResult();
            if (!CombatActive) return result;

            result.Log.Add(new LogEntry(
                $"\n  T{TurnCount + 1} ─── {Enemy.Name}'s turn ───", LogLevel.EnemyAttack));

            bool stunned = HasTag(EnemyEntityId, "Stun")
                || HasTag(EnemyEntityId, "Incapacitate")
                || HasTag(EnemyEntityId, "Knockdown")
                || HasTag(EnemyEntityId, "Frozen");

            if (stunned)
            {
                result.Log.Add(new LogEntry(
                    $"  {Enemy.Name} is stunned and cannot act!", LogLevel.CC));
            }
            else
            {
                // Dodge applies to all attack types
                double dodgeChance = _scaler.GetDodgeChance(Player.Level, Player.DodgeRating);
                if (_rng.NextDouble() < dodgeChance)
                {
                    result.Log.Add(new LogEntry($"  You dodge {Enemy.Name}'s attack!", LogLevel.Heal));
                }
                else
                {
                    // Parry applies to physical attacks only (all enemy basic attacks are physical)
                    double parryChance = _scaler.GetParryChance(Player.Level, Player.ParryRating);
                    if (_rng.NextDouble() < parryChance)
                    {
                        int dmg    = ComputeEnemyDamage(out bool isCrit);
                        dmg        = Math.Max(1, dmg / 2);  // parry halves damage
                        Player.Hp  = Math.Max(0, Player.Hp - dmg);
                        string crit = isCrit ? " ★ CRITICAL!" : "";
                        result.Log.Add(new LogEntry(
                            $"  You parry {Enemy.Name}'s attack! ({dmg} damage){crit}", LogLevel.Gold));
                    }
                    else
                    {
                        int dmg    = ComputeEnemyDamage(out bool isCrit);
                        Player.Hp  = Math.Max(0, Player.Hp - dmg);
                        string crit = isCrit ? " ★ CRITICAL!" : "";
                        result.Log.Add(new LogEntry(
                            $"  ⚡ {Enemy.Name} attacks for {dmg} damage!{crit}", LogLevel.EnemyAttack));
                    }
                }

                EnemyCurrentResource = Math.Min(100, EnemyCurrentResource + EnemyResourceRegenPerTurn);
                TriggerEventHooks(result, CombatEventType.EnemyAttack, EnemyEntityId, PlayerEntityId);
            }

            ApplyPostActionChecks(result, EnemyEntityId);
            return result;
        }

        // ── Private helpers ──────────────────────────────────────────────

        /// <summary>
        /// After any actor's action: tick that actor's effects, check for deaths,
        /// and advance the round counter if both actors have now acted.
        /// This is the ONLY place TurnCount is incremented.
        /// </summary>
        private void ApplyPostActionChecks(CombatActionResult result, string actingEntityId)
        {
            result.Log.AddRange(TickEffects(result, actingEntityId, EffectHook.OnTickStart));
            result.Log.AddRange(TickEffects(result, actingEntityId, EffectHook.OnTickEnd));

            if (EnemyCurrentHP <= 0 || Player.Hp <= 0)
            {
                CombatActive       = false;
                result.CombatEnded = true;
                result.Victory     = EnemyCurrentHP <= 0;
                return;
            }

            bool isPlayerEffects = actingEntityId == PlayerEntityId;
            bool isPhase2 =
                (isPlayerEffects  && !PlayerGoesFirst) ||
                (!isPlayerEffects &&  PlayerGoesFirst);

            if (isPhase2)
                EndOfRound(result);
        }

        /// <summary>Increment turn counter, tick spell cooldowns, and apply passive HP/mana regen. Called once per full round.</summary>
        private void EndOfRound(CombatActionResult result)
        {
            TurnCount++;
            for (int i = 0; i < SpellCooldowns.Length; i++)
            {
                if (SpellCooldowns[i] > 0)
                    SpellCooldowns[i]--;
            }

            int spiritBonus        = (Player.Spirit / 6) * 3;
            int effectiveManaRegen = Player.ManaRegen + spiritBonus;
            int effectiveHpRegen   = Player.HpRegen   + spiritBonus;

            if (effectiveManaRegen > 0 && Player.Mana < Player.MaxMana)
            {
                Player.Mana = Math.Min(Player.MaxMana, Player.Mana + effectiveManaRegen);
                result.Log.Add(new LogEntry(
                    $"  ✦ Passive regen: +{effectiveManaRegen} mana. ({Player.Mana}/{Player.MaxMana})",
                    LogLevel.Mana));
            }

            if (effectiveHpRegen > 0 && Player.Hp < Player.MaxHp)
            {
                Player.Hp = Math.Min(Player.MaxHp, Player.Hp + effectiveHpRegen);
                result.Log.Add(new LogEntry(
                    $"  ✦ Passive regen: +{effectiveHpRegen} HP. ({Player.Hp}/{Player.MaxHp})",
                    LogLevel.Heal));
            }
        }

        private List<LogEntry> TickEffects(CombatActionResult result, string targetEntityId, EffectHook hook)
        {
            var log = new List<LogEntry>();
            var toExpire = new List<EffectInstance>();
            var ordered = ActiveEffects
                .Where(e => e.TargetEntityId == targetEntityId)
                .OrderBy(e => e.Type)
                .ThenBy(e => e.Name, StringComparer.Ordinal)
                .ThenBy(e => e.InstanceId)
                .ToList();

            foreach (var fx in ordered)
            {
                log.AddRange(RunEffectHook(result, fx, hook));
                if (hook == EffectHook.OnTickEnd)
                {
                    fx.RemainingTurns--;
                    if (fx.RemainingTurns <= 0)
                        toExpire.Add(fx);
                }
            }

            foreach (var fx in toExpire.OrderBy(e => e.InstanceId))
            {
                log.AddRange(RunEffectHook(result, fx, EffectHook.OnExpire));
                ActiveEffects.Remove(fx);
            }

            return log;
        }

        private List<LogEntry> RunEffectHook(CombatActionResult result, EffectInstance fx, EffectHook hook)
        {
            var log = new List<LogEntry>();

            switch (hook)
            {
                case EffectHook.OnApply:
                    log.Add(new LogEntry(
                        $"     → {GetEntityDisplayName(fx.TargetEntityId)} gains {fx.Name} ({fx.RemainingTurns}t).",
                        fx.IsBuff ? LogLevel.Heal : LogLevel.CC));
                    break;

                case EffectHook.OnTickStart:
                    if (fx.Type == EffectType.DamageOverTime)
                    {
                        int dotBase = Math.Max(1, fx.Magnitude * Math.Max(1, fx.StackCount));
                        int dot     = Math.Max(1, dotBase + _rng.Next(-2, 4));
                        ApplyDeltaHp(fx.TargetEntityId, -dot);
                        TriggerEventHooks(result, CombatEventType.DamageApplied, fx.SourceEntityId, fx.TargetEntityId);
                        log.Add(new LogEntry(
                            $"  🔥 {fx.Name}: {GetDamageText(fx.TargetEntityId, dot)} ({GetEntityCurrentHp(fx.TargetEntityId)}/{GetEntityMaxHp(fx.TargetEntityId)} HP)",
                            LogLevel.DoT));
                    }
                    else if (fx.Type == EffectType.HealOverTime)
                    {
                        int heal = Math.Max(1, fx.Magnitude * Math.Max(1, fx.StackCount));
                        ApplyDeltaHp(fx.TargetEntityId, heal);
                        TriggerEventHooks(result, CombatEventType.HealingApplied, fx.SourceEntityId, fx.TargetEntityId);
                        log.Add(new LogEntry(
                            $"  💚 {fx.Name}: +{heal} HP healed. ({GetEntityCurrentHp(fx.TargetEntityId)}/{GetEntityMaxHp(fx.TargetEntityId)} HP)",
                            LogLevel.Heal));
                    }
                    break;

                case EffectHook.OnTickEnd:
                    if (HasTag(fx.TargetEntityId, "Rend") && GetStackCount(fx.TargetEntityId, "Rend") >= 3)
                    {
                        log.Add(new LogEntry(
                            $"  ✦ {GetEntityDisplayName(fx.TargetEntityId)} suffers deep wounds from Rend stacks ({GetStackCount(fx.TargetEntityId, "Rend")}).",
                            LogLevel.CC));
                    }
                    break;

                case EffectHook.OnExpire:
                    log.Add(new LogEntry($"  {fx.Name} fades.", LogLevel.Dim));
                    break;

                case EffectHook.OnEvent:
                    if (fx.HasTag("Trauma"))
                    {
                        log.Add(new LogEntry($"  ✦ {fx.Name} reacts to combat flow.", LogLevel.System));
                    }
                    break;
            }

            return log;
        }

        private void ApplyEffect(CombatActionResult result, EffectInstance incoming)
        {
            incoming.InstanceId = _nextEffectInstanceId++;

            var existing = ActiveEffects
                .Where(e => e.TargetEntityId == incoming.TargetEntityId && e.Name == incoming.Name)
                .OrderBy(e => e.InstanceId)
                .FirstOrDefault();

            if (existing == null || incoming.StackingRule == EffectStackingRule.Independent)
            {
                ActiveEffects.Add(incoming);
                result.Log.AddRange(RunEffectHook(result, incoming, EffectHook.OnApply));
                return;
            }

            if (incoming.StackingRule == EffectStackingRule.Replace)
            {
                ActiveEffects.Remove(existing);
                ActiveEffects.Add(incoming);
                result.Log.AddRange(RunEffectHook(result, incoming, EffectHook.OnApply));
                return;
            }

            existing.StackCount = Math.Min(existing.MaxStacks, existing.StackCount + incoming.StackCount);
            existing.RemainingTurns = Math.Max(existing.RemainingTurns, incoming.RemainingTurns);
            existing.Magnitude = Math.Max(existing.Magnitude, incoming.Magnitude);
            foreach (var tag in incoming.Tags)
                existing.Tags.Add(tag);
            result.Log.Add(new LogEntry(
                $"     → {existing.Name} refreshed ({existing.StackCount}/{existing.MaxStacks} stacks, {existing.RemainingTurns}t).",
                existing.IsBuff ? LogLevel.Heal : LogLevel.CC));
        }

        private void TriggerEventHooks(CombatActionResult result, CombatEventType eventType, string sourceEntityId, string targetEntityId)
        {
            var ordered = ActiveEffects
                .OrderBy(e => e.Type)
                .ThenBy(e => e.Name, StringComparer.Ordinal)
                .ThenBy(e => e.InstanceId)
                .ToList();

            foreach (var fx in ordered)
            {
                if (fx.TargetEntityId != sourceEntityId && fx.TargetEntityId != targetEntityId)
                    continue;
                result.Log.AddRange(RunEffectHook(result, fx, EffectHook.OnEvent));
            }
        }

        public bool HasTag(string targetEntityId, string tag) =>
            ActiveEffects.Any(e => e.TargetEntityId == targetEntityId && e.HasTag(tag));

        public bool HasTag(string tag) => HasTag(EnemyEntityId, tag);

        public int StackCount(string tag) => GetStackCount(EnemyEntityId, tag);

        public int GetStackCount(string targetEntityId, string tag) =>
            ActiveEffects
                .Where(e => e.TargetEntityId == targetEntityId && e.HasTag(tag))
                .Sum(e => Math.Max(1, e.StackCount));

        private string GetEntityDisplayName(string entityId) =>
            entityId == PlayerEntityId ? "You" : Enemy.Name;

        private int GetEntityCurrentHp(string entityId) =>
            entityId == PlayerEntityId ? Player.Hp : EnemyCurrentHP;

        private int GetEntityMaxHp(string entityId) =>
            entityId == PlayerEntityId ? Player.MaxHp : EnemyMaxHP;

        private void ApplyDeltaHp(string entityId, int delta)
        {
            if (entityId == PlayerEntityId)
                Player.Hp = Math.Clamp(Player.Hp + delta, 0, Player.MaxHp);
            else
                EnemyCurrentHP = Math.Clamp(EnemyCurrentHP + delta, 0, EnemyMaxHP);
        }

        private string GetDamageText(string entityId, int amount) =>
            entityId == PlayerEntityId ? $"you take {amount} damage." : $"{Enemy.Name} takes {amount} damage.";

        private int ComputeEnemyDamage(out bool isCrit)
        {
            int baseDmg = Enemy.Atk + _rng.Next(EnemyAtkVarianceMin, EnemyAtkVarianceMax);
            // Enemy attacks are physical — player Armor mitigates them
            double armorMit = _scaler.GetArmorMitigation(Player.Level, Player.Armor);
            int dmg = Math.Max(1, (int)(baseDmg * (1.0 - armorMit)));
            isCrit  = _rng.Next(100) < EnemyCritChance;
            if (isCrit) dmg = (int)(dmg * EnemyCritMultiplier);
            return dmg;
        }

        /// <summary>
        /// Calculates final spell or melee damage after mitigation.
        ///   isPhysical = true  → Armor mitigation (cap 60%)
        ///   isPhysical = false → Block mitigation for spells (cap 60%)
        /// </summary>
        private int CalculateDamage(int baseDamage, bool isPhysical)
        {
            int    variance  = (int)(baseDamage * 0.25f);
            int    raw       = baseDamage + _rng.Next(-variance, variance + 1);
            double reduction;

            if (isPhysical)
            {
                // Physical → mitigated by Armor rating
                reduction = _scaler.GetArmorMitigation(Player.Level, Player.Armor);
            }
            else
            {
                // Non-physical spells → mitigated by Block rating
                reduction = _scaler.GetBlockMitigation(Player.Level, Player.Block);
            }

            return Math.Max(1, (int)(raw * (1.0 - reduction)));
        }
    }
}

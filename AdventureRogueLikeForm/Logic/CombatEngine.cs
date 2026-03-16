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

    // ── Active effect (DoT / HoT / CC) ────────────────────────────────────
    public class ActiveEffect
    {
        public string Name;
        public string Type;      // "dot", "hot", "cc"
        public int    Magnitude;
        public int    TurnsLeft;
        public bool   IsBuff;

        public ActiveEffect(string name, string type, int magnitude, int turns, bool isBuff)
        {
            Name      = name;
            Type      = type;
            Magnitude = magnitude;
            TurnsLeft = turns;
            IsBuff    = isBuff;
        }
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

        public List<ActiveEffect> PlayerEffects       { get; private set; } = new();
        public List<ActiveEffect> EnemyEffects        { get; private set; } = new();

        // Internal RNG shared across the engine.
        private readonly Random _rng = new Random();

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
            EnemyCurrentResource = enemy.MaxMana > 0 ? enemy.MaxMana : 100;
            Enemy.Mana = EnemyCurrentResource;
            PlayerGoesFirst      = player.EffectiveSpeed >= enemy.Spd;
            CombatActive         = true;
            TurnCount            = 0;
            SpellCooldowns       = new int[6];
            PlayerEffects        = new List<ActiveEffect>();
            EnemyEffects         = new List<ActiveEffect>();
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
                    EnemyEffects.Add(new ActiveEffect(
                        $"{spell.SpellName} DoT", "dot", dotDmg,
                        spell.DotDamageDuration.Value, false));
                    result.Log.Add(new LogEntry(
                        $"     → {Enemy.Name} is afflicted with {spell.SpellName}! ({dotDmg}/turn × {spell.DotDamageDuration}t)",
                        LogLevel.CC));
                }

                // ── Heal over time ───────────────────────────────────────
                if (spell.IsHealOverTime && spell.HotHealDuration.HasValue && spell.HealAmount.HasValue)
                {
                    int hotHeal = spell.HealAmount.Value / spell.HotHealDuration.Value;
                    PlayerEffects.Add(new ActiveEffect(
                        $"{spell.SpellName} HoT", "hot", hotHeal,
                        spell.HotHealDuration.Value, true));
                    result.Log.Add(new LogEntry(
                        $"     → Healing over time: +{hotHeal}/turn × {spell.HotHealDuration}t",
                        LogLevel.Heal));
                }

                // ── Crowd control ────────────────────────────────────────
                if (!string.IsNullOrEmpty(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue)
                {
                    EnemyEffects.Add(new ActiveEffect(
                        spell.CrowdControlEffect, "cc", 0,
                        spell.CrowdControlDuration.Value, false));
                    result.Log.Add(new LogEntry(
                        $"     → {Enemy.Name} is {spell.CrowdControlEffect} for {spell.CrowdControlDuration}t!",
                        LogLevel.CC));
                }
            }

            // Start cooldown for this spell slot
            if (spell.Cooldown > 0)
                SpellCooldowns[slotIndex] = spell.Cooldown;

            // Post-action checks
            ApplyPostActionChecks(result, PlayerEffects, isPlayerEffects: true);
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

            ApplyPostActionChecks(result, PlayerEffects, isPlayerEffects: true);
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
            ApplyPostActionChecks(result, PlayerEffects, isPlayerEffects: true);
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

            bool stunned = EnemyEffects.Any(e => e.Type == "cc" &&
                (e.Name == "Stun" || e.Name == "Incapacitate" || e.Name == "Knockdown"));

            if (stunned)
            {
                result.Log.Add(new LogEntry(
                    $"  {Enemy.Name} is stunned and cannot act!", LogLevel.CC));
            }
            else
            {
                var candidates = BuildEnemyCandidates();
                var policy = CombatAiPolicyFactory.CreateForClass(Enemy.Class);
                var context = new CombatAiContext
                {
                    Enemy = Enemy,
                    Player = Player,
                    EnemyCurrentHP = EnemyCurrentHP,
                    EnemyMaxHP = EnemyMaxHP,
                    EnemyCurrentResource = EnemyCurrentResource,
                    PlayerCurrentHP = Player.Hp,
                    PlayerMaxHP = Player.MaxHp,
                    Candidates = candidates
                };

                Spell? chosenSpell = policy.ChooseAction(context);
                if (chosenSpell != null)
                    ExecuteEnemySpell(result, chosenSpell);
                else
                    ExecuteEnemyBasicAttack(result);

                int enemyMaxResource = Enemy.MaxMana > 0 ? Enemy.MaxMana : 100;
                EnemyCurrentResource = Math.Min(enemyMaxResource, EnemyCurrentResource + EnemyResourceRegenPerTurn);
                Enemy.Mana = EnemyCurrentResource;
            }

            ApplyPostActionChecks(result, EnemyEffects, isPlayerEffects: false);
            return result;
        }

        // ── Private helpers ──────────────────────────────────────────────

        /// <summary>
        /// After any actor's action: tick that actor's effects, check for deaths,
        /// and advance the round counter if both actors have now acted.
        /// This is the ONLY place TurnCount is incremented.
        /// </summary>
        private void ApplyPostActionChecks(
            CombatActionResult result,
            List<ActiveEffect> effects,
            bool isPlayerEffects)
        {
            // 1. Tick the acting entity's effects
            result.Log.AddRange(TickEffects(effects, isPlayerEffects));

            // 2. Check for a death
            if (EnemyCurrentHP <= 0 || Player.Hp <= 0)
            {
                CombatActive       = false;
                result.CombatEnded = true;
                result.Victory     = EnemyCurrentHP <= 0;
                return;
            }

            // 3. Advance the round if this was Phase 2
            //    Phase 2 = enemy when player goes first, OR player when enemy goes first.
            bool isPhase2 =
                (isPlayerEffects  && !PlayerGoesFirst) ||   // player acted second
                (!isPlayerEffects &&  PlayerGoesFirst);     // enemy acted second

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

            if (Enemy.Cooldowns != null)
            {
                var keys = Enemy.Cooldowns.Keys.ToList();
                foreach (var key in keys)
                {
                    if (Enemy.Cooldowns[key] > 0)
                        Enemy.Cooldowns[key]--;
                }
            }

            // Passive regen — recomputed each round from current stats so mid-combat
            // changes to Spirit (gear swaps, buffs/debuffs) are always reflected.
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

        private List<LogEntry> TickEffects(List<ActiveEffect> effects, bool affectsPlayer)
        {
            var log      = new List<LogEntry>();
            var toRemove = new List<ActiveEffect>();

            foreach (var fx in effects)
            {
                if (fx.Type == "dot")
                {
                    int dot = Math.Max(1, fx.Magnitude + _rng.Next(-2, 4));
                    if (affectsPlayer)
                    {
                        Player.Hp = Math.Max(0, Player.Hp - dot);
                        log.Add(new LogEntry(
                            $"  🔥 {fx.Name}: you take {dot} damage. ({Player.Hp}/{Player.MaxHp} HP)",
                            LogLevel.DoT));
                    }
                    else
                    {
                        EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - dot);
                        log.Add(new LogEntry(
                            $"  🔥 {fx.Name}: {Enemy.Name} takes {dot} damage. ({EnemyCurrentHP}/{EnemyMaxHP} HP)",
                            LogLevel.DoT));
                    }
                }
                else if (fx.Type == "hot")
                {
                    Player.Hp = Math.Min(Player.MaxHp, Player.Hp + fx.Magnitude);
                    log.Add(new LogEntry(
                        $"  💚 {fx.Name}: +{fx.Magnitude} HP healed. ({Player.Hp}/{Player.MaxHp} HP)",
                        LogLevel.Heal));
                }

                fx.TurnsLeft--;
                if (fx.TurnsLeft <= 0)
                    toRemove.Add(fx);
            }

            foreach (var fx in toRemove)
            {
                effects.Remove(fx);
                log.Add(new LogEntry($"  {fx.Name} fades.", LogLevel.Dim));
            }

            return log;
        }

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

        private void ExecuteEnemyBasicAttack(CombatActionResult result)
        {
            // Dodge applies to all attack types
            double dodgeChance = _scaler.GetDodgeChance(Player.Level, Player.DodgeRating);
            if (_rng.NextDouble() < dodgeChance)
            {
                result.Log.Add(new LogEntry($"  You dodge {Enemy.Name}'s attack!", LogLevel.Heal));
                return;
            }

            // Parry applies to physical attacks only (enemy basic attacks are physical)
            double parryChance = _scaler.GetParryChance(Player.Level, Player.ParryRating);
            if (_rng.NextDouble() < parryChance)
            {
                int dmg = ComputeEnemyDamage(out bool isCrit);
                dmg = Math.Max(1, dmg / 2);
                Player.Hp = Math.Max(0, Player.Hp - dmg);
                string crit = isCrit ? " ★ CRITICAL!" : "";
                result.Log.Add(new LogEntry(
                    $"  You parry {Enemy.Name}'s attack! ({dmg} damage){crit}", LogLevel.Gold));
                return;
            }

            int hit = ComputeEnemyDamage(out bool critHit);
            Player.Hp = Math.Max(0, Player.Hp - hit);
            string critStr = critHit ? " ★ CRITICAL!" : "";
            result.Log.Add(new LogEntry(
                $"  ⚡ {Enemy.Name} attacks for {hit} damage!{critStr}", LogLevel.EnemyAttack));
        }

        private List<EnemyActionCandidate> BuildEnemyCandidates()
        {
            if (Enemy.EquippedSpells == null || Enemy.EquippedSpells.Count == 0)
                return new List<EnemyActionCandidate>();

            return Enemy.EquippedSpells.Select(spell =>
            {
                string key = spell.GetStableKey();
                int cooldownRemaining = Enemy.Cooldowns.TryGetValue(key, out int turns) ? turns : 0;
                bool hasResource = EnemyCurrentResource >= spell.ManaCost;
                bool conditionsMet = AreEnemySpellConditionsMet(spell);

                return new EnemyActionCandidate
                {
                    Spell = spell,
                    ResourceCost = spell.ManaCost,
                    CooldownRemaining = cooldownRemaining,
                    IsValid = cooldownRemaining <= 0 && hasResource && conditionsMet
                };
            }).ToList();
        }

        private bool AreEnemySpellConditionsMet(Spell spell)
        {
            if (spell.Conditions == null || spell.Conditions.Count == 0)
                return true;

            foreach (var condition in spell.Conditions)
            {
                if (condition == null || string.IsNullOrWhiteSpace(condition.ConditionType))
                    continue;

                if (condition.ConditionType.Equals("TargetHpBelowPercent", StringComparison.OrdinalIgnoreCase))
                {
                    int playerHpPct = (int)((Player.Hp / (double)Math.Max(1, Player.MaxHp)) * 100.0);
                    if (playerHpPct >= condition.Value)
                        return false;
                }
                else if (condition.ConditionType.Equals("CasterHpBelowPercent", StringComparison.OrdinalIgnoreCase))
                {
                    int enemyHpPct = (int)((EnemyCurrentHP / (double)Math.Max(1, EnemyMaxHP)) * 100.0);
                    if (enemyHpPct >= condition.Value)
                        return false;
                }
            }

            return true;
        }

        private void ExecuteEnemySpell(CombatActionResult result, Spell spell)
        {
            EnemyCurrentResource = Math.Max(0, EnemyCurrentResource - spell.ManaCost);
            Enemy.Mana = EnemyCurrentResource;

            result.Log.Add(new LogEntry(
                $"  ✦ {Enemy.Name} casts {spell.SpellName}! [-{spell.ManaCost} mana]",
                LogLevel.EnemyAttack));

            bool attemptedDamage = spell.Damage.HasValue && spell.Damage.Value > 0;
            bool isPhysical = string.Equals(spell.SpellRange, "Melee", StringComparison.OrdinalIgnoreCase);

            if (attemptedDamage)
            {
                if (spell.IsDodgeable)
                {
                    double dodgeChance = _scaler.GetDodgeChance(Player.Level, Player.DodgeRating);
                    if (_rng.NextDouble() < dodgeChance)
                    {
                        result.Log.Add(new LogEntry($"  You dodge {spell.SpellName}!", LogLevel.Heal));
                        StartEnemySpellCooldown(spell);
                        return;
                    }
                }

                if (isPhysical)
                {
                    double parryChance = _scaler.GetParryChance(Player.Level, Player.ParryRating);
                    if (_rng.NextDouble() < parryChance)
                    {
                        int baseDamage = spell.Damage!.Value + (int)(spell.ScalingModifier * Enemy.Atk);
                        int reduced = Math.Max(1, CalculateDamage(baseDamage, isPhysical: true) / 2);
                        Player.Hp = Math.Max(0, Player.Hp - reduced);
                        result.Log.Add(new LogEntry(
                            $"  You parry {spell.SpellName}! ({reduced} damage)", LogLevel.Gold));
                        StartEnemySpellCooldown(spell);
                        return;
                    }
                }

                int scalingStat = isPhysical ? Enemy.Atk : Enemy.Atk;
                int castBaseDamage = spell.Damage!.Value + (int)(spell.ScalingModifier * scalingStat);
                int finalDamage;
                if (spell.PiercesArmor)
                {
                    int variance = (int)(castBaseDamage * 0.25f);
                    int raw = castBaseDamage + _rng.Next(-variance, variance + 1);
                    finalDamage = Math.Max(1, raw);
                }
                else
                {
                    finalDamage = CalculateDamage(castBaseDamage, isPhysical);
                }

                Player.Hp = Math.Max(0, Player.Hp - finalDamage);
                result.Log.Add(new LogEntry(
                    $"     → {spell.SpellName} hits for {finalDamage} damage.",
                    LogLevel.EnemyAttack));
            }

            if (spell.HealAmount.HasValue && spell.HealAmount.Value > 0)
            {
                int heal = spell.HealAmount.Value;
                EnemyCurrentHP = Math.Min(EnemyMaxHP, EnemyCurrentHP + heal);
                result.Log.Add(new LogEntry($"     → {Enemy.Name} heals {heal} HP.", LogLevel.Heal));
            }

            if (spell.IsDamageOverTime && spell.DotDamageDuration.HasValue && spell.DotDamageDuration.Value > 0)
            {
                int dotDamage = Math.Max(1, (spell.Damage ?? 8) / spell.DotDamageDuration.Value);
                PlayerEffects.Add(new ActiveEffect(
                    $"{spell.SpellName} DoT", "dot", dotDamage, spell.DotDamageDuration.Value, false));
                result.Log.Add(new LogEntry(
                    $"     → You are afflicted by {spell.SpellName} ({dotDamage}/turn × {spell.DotDamageDuration}t).",
                    LogLevel.CC));
            }

            if (spell.IsHealOverTime && spell.HotHealDuration.HasValue && spell.HotHealDuration.Value > 0 && spell.HealAmount.HasValue)
            {
                int hot = Math.Max(1, spell.HealAmount.Value / spell.HotHealDuration.Value);
                EnemyEffects.Add(new ActiveEffect(
                    $"{spell.SpellName} HoT", "hot", hot, spell.HotHealDuration.Value, true));
                result.Log.Add(new LogEntry(
                    $"     → {Enemy.Name} gains {spell.SpellName} ({hot}/turn × {spell.HotHealDuration}t).",
                    LogLevel.Heal));
            }

            if (!string.IsNullOrWhiteSpace(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue)
            {
                PlayerEffects.Add(new ActiveEffect(
                    spell.CrowdControlEffect, "cc", 0, spell.CrowdControlDuration.Value, false));
                result.Log.Add(new LogEntry(
                    $"     → You are {spell.CrowdControlEffect} for {spell.CrowdControlDuration}t!",
                    LogLevel.CC));
            }

            StartEnemySpellCooldown(spell);
        }

        private void StartEnemySpellCooldown(Spell spell)
        {
            if (spell.Cooldown <= 0) return;
            Enemy.Cooldowns[spell.GetStableKey()] = spell.Cooldown;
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

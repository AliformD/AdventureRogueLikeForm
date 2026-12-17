using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Talent chance effects (procs), rule changes and quick-time talents, worked into the fight.
    /// Plain numbers (crit, dodge, damage %, spell upgrades) are in TalentCombat; this part needs the
    /// fight's own state (the enemy's effects, the last QTE press, what happened this fight).
    /// </summary>
    public partial class CombatEngine
    {
        /// <summary>Talent state for one fight (reset by StartCombat).</summary>
        private sealed class TalentFightState
        {
            public int PlayerActions;
            public string? LastSpell;
            public int HitComboStacks;
            public bool CheatDeathUsed;
            public bool Clearcasting;
            public bool StunNextAttack;
            /// <summary>Next N spells cost this % less (Elemental Focus, Backdraft).</summary>
            public double CheaperPct; public int CheaperLeft;
            /// <summary>Next N actions deal this % more (Enrage).</summary>
            public double DamagePct; public int DamageLeft;
            /// <summary>Next finisher deals this % more (Seal Fate).</summary>
            public double NextFinisherPct; public List<string>? NextFinisherSpells;
            /// <summary>Next N actions: % chance to act first (Flurry).</summary>
            public double ActFirstPct; public int ActFirstLeft;
            /// <summary>Extra block chance for some rounds (Redoubt).</summary>
            public double BlockPct; public int BlockRounds;
            /// <summary>The last QTE press (None = QTEs off).</summary>
            public ReactionResult LastReaction = ReactionResult.None;
        }

        private TalentFightState _talent = new();

        /// <summary>Effects of a type the player has, with numbers at their rank (working effects only).</summary>
        private IEnumerable<(TalentEffect Effect, double Value, int Rank)> Talent(string type)
            => TalentEffects.Active(Player, type).Select(a => (a.Effect, a.Value, a.Rank));

        private IEnumerable<(TalentEffect Effect, double Value, int Rank)> Procs(string trigger)
            => Talent("Proc").Where(p => string.Equals(p.Effect.Trigger, trigger, StringComparison.OrdinalIgnoreCase));

        private double RuleTotal(string rule)
            => Talent("Rule").Where(r => string.Equals(r.Effect.Rule, rule, StringComparison.OrdinalIgnoreCase)).Sum(r => r.Value);

        private bool HasRule(string rule) => RuleTotal(rule) > 0;

        private bool Roll(double percent) => percent >= 100 || (percent > 0 && _rng.NextDouble() * 100 < percent);

        /// <summary>
        /// Did a quick-time talent go off? A Perfect press does it. With QTEs off, or when this hit showed
        /// no prompt (prompts only come up 72% of the time, see QtePacing), its fallback chance does.
        /// </summary>
        private bool QteTalentFires(TalentEffect e, int rank)
            => NoPromptThisHit ? Roll(e.FallbackAt(rank)) : _talent.LastReaction == ReactionResult.Perfect;

        /// <summary>Log label for a quick-time talent: a Perfect press, or its luck roll when no prompt showed.</summary>
        private string QteSource => NoPromptThisHit ? "Talent luck" : "Perfect timing";

        private bool NoPromptThisHit => Reactions == null || _talent.LastReaction == ReactionResult.None;

        private bool SpellMatches(TalentEffect e, Spell? spell)
        {
            if (e.Spells is { Count: > 0 })
                return spell != null && e.Spells.Any(n => string.Equals(n, spell.SpellName, StringComparison.OrdinalIgnoreCase));
            if (e.School != null)
                return spell != null && string.Equals(e.School, spell.School.ToString(), StringComparison.OrdinalIgnoreCase);
            if (e.MeleeOnly)
                return spell != null && string.Equals(spell.SpellRange, "Melee", StringComparison.OrdinalIgnoreCase) && !spell.IsSelfCast;
            return true;
        }

        private void GainResource(int amount, string source, List<LogEntry> log)
        {
            int before = Player.Mana;
            Player.Mana = Math.Min(Player.MaxMana, Player.Mana + amount);
            if (Player.Mana > before)
                log.Add(new LogEntry($"     ✦ {source}: +{Player.Mana - before} {Player.ResourceName.ToLower()}.", LogLevel.Resource));
        }

        private void HealPlayer(int amount, string source, List<LogEntry> log)
        {
            int before = Player.Hp;
            Player.Hp = Math.Min(Player.MaxHp, Player.Hp + Math.Max(0, amount));
            if (Player.Hp > before)
                log.Add(new LogEntry($"     ✦ {source}: you heal {Player.Hp - before} HP.", LogLevel.Heal));
        }

        private void TalentCcOnEnemy(string cc, int rounds, string source, List<LogEntry> log)
        {
            var fx = new ActiveEffect(cc, "cc", 0, Math.Max(1, rounds), false);
            var active = ApplyOrRefreshEffect(EnemyEffects, fx, log);
            if (active == fx && active.TurnsLeft > 0)
                log.Add(new LogEntry($"     ✦ {source}: {Enemy.Name} is {CrowdControl.Describe(CrowdControl.GetFamily(cc))} for {active.TurnsLeft} round{(active.TurnsLeft == 1 ? "" : "s")}!", LogLevel.CC));
        }

        private void TalentDotOnEnemy(string name, int total, int rounds, SpellSchool school, List<LogEntry> log)
        {
            rounds = Math.Max(1, rounds);
            int perRound = Math.Max(1, total / rounds);
            var fx = new ActiveEffect(name, "dot", perRound, rounds, false) { School = school, CanCrit = false };
            ApplyOrRefreshEffect(EnemyEffects, fx, log);
            log.Add(new LogEntry($"     ✦ {name}: {perRound}/round for {rounds} rounds.", LogLevel.DoT));
        }

        // ── Start of combat / round ───────────────────────────────────────

        private void TalentsStartCombat() => _talent = new TalentFightState();

        /// <summary>Start of each round: Anger Management, Spirit Bond, timed talent buffs run down.</summary>
        private void TalentsRoundStart(List<LogEntry> log)
        {
            if (Player.TalentRanks.Count == 0) return;
            int perRound = (int)Math.Round(RuleTotal("ResourcePerRound"));
            if (perRound > 0) GainResource(perRound, "Anger Management", log);
            double healPct = RuleTotal("HealPerRound");
            if (healPct > 0 && Player.Hp < Player.MaxHp)
                HealPlayer((int)Math.Round(Player.MaxHp * healPct / 100.0), "Spirit Bond", log);
            if (_talent.BlockRounds > 0 && --_talent.BlockRounds == 0) _talent.BlockPct = 0;
        }

        /// <summary>Talent bonus block chance right now (0-1).</summary>
        internal double TalentBlockBonus() => _talent.BlockRounds > 0 ? _talent.BlockPct / 100.0 : 0;

        /// <summary>Initiative / Flurry: does the player act first this round, beyond speed?</summary>
        private bool TalentActsFirst(out string reason)
        {
            reason = string.Empty;
            if (Player.TalentRanks.Count == 0) return false;
            if (_talent.PlayerActions == 0 && HasRule("FirstActionPriority"))
            {
                reason = "  ⚡ Initiative — you strike first!";
                return true;
            }
            if (_talent.ActFirstLeft > 0 && Roll(_talent.ActFirstPct))
            {
                reason = "  ⚡ Flurry — you strike first!";
                return true;
            }
            return false;
        }

        // ── Player casting ────────────────────────────────────────────────

        /// <summary>The cost of a spell right now, after Clearcasting and "next spells cost less" talents.</summary>
        internal int TalentCostNow(Spell spell)
        {
            if (_talent.Clearcasting) return 0;
            if (_talent.CheaperLeft > 0) return Math.Max(0, (int)Math.Round(spell.ResourceCost * (1.0 - _talent.CheaperPct / 100.0)));
            return spell.ResourceCost;
        }

        /// <summary>Uses up the one-time cost discounts once a spell is paid for.</summary>
        private void TalentsSpellPaid(List<LogEntry> log)
        {
            if (_talent.Clearcasting) { _talent.Clearcasting = false; log.Add(new LogEntry("     ✦ Clearcasting: this one is free!", LogLevel.Resource)); }
            else if (_talent.CheaperLeft > 0) _talent.CheaperLeft--;
        }

        /// <summary>Crit bonus from rules for this action (Initiative, Trueshot Aura: first action).</summary>
        private double TalentRuleCrit()
            => _talent.PlayerActions == 0 ? RuleTotal("FirstActionCrit") / 100.0 : 0;

        /// <summary>Damage multiplier from rules and short-lived talent buffs for this action.</summary>
        private double TalentRuleDamage(Spell spell, List<LogEntry> log)
        {
            double pct = 0;
            if (_talent.PlayerActions == 0) pct += RuleTotal("FirstActionDamage");
            if (_talent.DamageLeft > 0) pct += _talent.DamagePct;
            if (_talent.NextFinisherPct > 0 && _talent.NextFinisherSpells != null
                && _talent.NextFinisherSpells.Any(n => string.Equals(n, spell.SpellName, StringComparison.OrdinalIgnoreCase)))
            {
                pct += _talent.NextFinisherPct;
                log.Add(new LogEntry($"     ✦ Seal Fate: +{_talent.NextFinisherPct:0}% damage!", LogLevel.Damage));
                _talent.NextFinisherPct = 0;
            }
            // Hit Combo: a different move than last time adds a stack, the same move clears them.
            var combo = Talent("Rule").FirstOrDefault(r => r.Effect.Rule == "HitCombo");
            if (combo.Effect != null) pct += combo.Value * _talent.HitComboStacks;
            // Malediction: +X% for each of your DoTs on the target.
            var mal = Talent("Rule").FirstOrDefault(r => r.Effect.Rule == "DamagePerDot");
            if (mal.Effect != null)
            {
                int dots = Math.Min(mal.Effect.MaxStacks ?? 5, EnemyEffects.Count(e => e.Type == "dot" && e.TurnsLeft > 0));
                pct += mal.Value * dots;
            }
            return 1.0 + pct / 100.0;
        }

        /// <summary>After the player's action: counters for "first action", Hit Combo, short buffs.</summary>
        private void TalentsAfterPlayerAction(Spell? spell)
        {
            _talent.PlayerActions++;
            if (_talent.DamageLeft > 0) _talent.DamageLeft--;
            if (_talent.ActFirstLeft > 0) _talent.ActFirstLeft--;
            if (spell != null)
            {
                var combo = Talent("Rule").FirstOrDefault(r => r.Effect.Rule == "HitCombo");
                if (combo.Effect != null)
                    _talent.HitComboStacks = _talent.LastSpell != null && _talent.LastSpell != spell.SpellName
                        ? Math.Min(combo.Effect.MaxStacks ?? 5, _talent.HitComboStacks + 1) : 0;
                _talent.LastSpell = spell.SpellName;
            }
        }

        /// <summary>When the player casts (after paying): Ruthlessness, Arcane Concentration, Backdraft...</summary>
        private void TalentsOnCast(Spell spell, List<LogEntry> log)
        {
            if (Player.TalentRanks.Count == 0) return;
            foreach (var (e, v, rank) in Procs("OnCast"))
            {
                if (!SpellMatches(e, spell) || !Roll(e.ChanceAt(rank))) continue;
                switch (e.Action)
                {
                    case "GainResource": GainResource((int)Math.Round(v), "Talent", log); break;
                    case "Clearcasting": _talent.Clearcasting = true; log.Add(new LogEntry("     ✦ Clearcasting: your next spell is free.", LogLevel.Resource)); break;
                    case "NextSpellsCheaper": _talent.CheaperPct = v; _talent.CheaperLeft = e.Actions ?? 1; break;
                }
            }
        }

        /// <summary>After the player's damage lands: chance effects on hits and crits, and attack quick-time talents.</summary>
        private void TalentsAfterPlayerHit(Spell spell, int damage, bool crit, List<LogEntry> log)
        {
            if (Player.TalentRanks.Count == 0 || damage <= 0) return;
            foreach (var trigger in crit ? new[] { "OnHit", "OnCrit" } : new[] { "OnHit" })
                foreach (var (e, v, rank) in Procs(trigger))
                {
                    if (!SpellMatches(e, spell) || !Roll(e.ChanceAt(rank))) continue;
                    switch (e.Action)
                    {
                        case "GainResource": GainResource((int)Math.Round(v), "Talent", log); break;
                        case "Stun": TalentCcOnEnemy("Stun", e.Rounds ?? 1, "Talent", log); break;
                        case "Daze": TalentCcOnEnemy("Daze", e.Rounds ?? 1, "Talent", log); break;
                        case "Bleed": TalentDotOnEnemy("Deep Wounds", (int)(damage * v / 100.0), e.Rounds ?? 3, SpellSchool.Physical, log); break;
                        case "Burn": TalentDotOnEnemy("Ignite", (int)(damage * v / 100.0), e.Rounds ?? 2, SpellSchool.Fire, log); break;
                        case "HealPctOfDamage": HealPlayer((int)Math.Round(damage * v / 100.0), "Talent", log); break;
                        case "ActFirstBuff": _talent.ActFirstPct = v; _talent.ActFirstLeft = e.Actions ?? 3; break;
                        case "NextSpellDamage": _talent.NextFinisherPct = v; _talent.NextFinisherSpells = e.Spells; break;
                        case "NextSpellsCheaper": _talent.CheaperPct = v; _talent.CheaperLeft = e.Actions ?? 1; break;
                    }
                }

            // Quick-time talents on attacks (Perfect press, or the fallback chance with QTEs off).
            foreach (var (e, v, rank) in Talent("QteBonus"))
            {
                if (e.Defense || !SpellMatches(e, spell) || !QteTalentFires(e, rank)) continue;
                switch (e.Action)
                {
                    case "ExtraHit":
                        for (int i = 0; i < (e.Hits ?? 1); i++)
                        {
                            int extra = Math.Max(1, (int)Math.Round(damage * v / 100.0));
                            EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - extra);
                            log.Add(new LogEntry($"     ✦ {QteSource}: an extra hit for {extra} damage!", LogLevel.Damage));
                            OnDamaged(toPlayer: false, extra, log);
                        }
                        break;
                    case "ApplyCc": TalentCcOnEnemy(e.Cc?.ToString() ?? "Stun", (int)Math.Max(1, v), QteSource, log); break;
                    case "GainResource": GainResource((int)Math.Round(v), QteSource, log); break;
                    case "HealSameAmount": HealPlayer(damage, QteSource, log); break;
                    case "ResetCooldown":
                        for (int i = 0; i < PlayerLoadout.Count && i < SpellCooldowns.Length; i++)
                            if (string.Equals(PlayerLoadout[i].SpellName, spell.SpellName, StringComparison.OrdinalIgnoreCase))
                                _resetCooldownSlot = i;
                        log.Add(new LogEntry($"     ✦ {QteSource}: {spell.SpellName} is ready again!", LogLevel.Heal));
                        break;
                }
            }
        }

        /// <summary>Slot whose cooldown a quick-time talent reset this action (applied after the cooldown starts).</summary>
        private int _resetCooldownSlot = -1;

        /// <summary>After a heal: Celestial Fortune (double), Inspiration (armor), Illumination (mana back), heal quick-time talents.</summary>
        private void TalentsAfterHeal(Spell spell, int heal, bool crit, List<LogEntry> log)
        {
            if (Player.TalentRanks.Count == 0 || heal <= 0) return;
            foreach (var (e, v, rank) in Procs("OnHeal"))
                if (e.Action == "DoubleHeal" && Roll(e.ChanceAt(rank))) HealPlayer(heal, "Celestial Fortune", log);
            if (crit)
                foreach (var (e, v, rank) in Procs("OnHealCrit"))
                {
                    if (!Roll(e.ChanceAt(rank))) continue;
                    if (e.Action == "ArmorBuff")
                    {
                        var fx = new ActiveEffect("Inspiration", "buff", 0, e.Rounds ?? 3, true) { ArmorModPercent = (int)Math.Round(v) };
                        ApplyOrRefreshEffect(PlayerEffects, fx, log);
                        log.Add(new LogEntry($"     ✦ Your armor rises by {v:0}% for {e.Rounds ?? 3} rounds.", LogLevel.Heal));
                    }
                    else if (e.Action == "RefundCostPct")
                        GainResource((int)Math.Round(spell.ResourceCost * v / 100.0), "Illumination", log);
                }
            foreach (var (e, v, rank) in Talent("QteBonus"))
            {
                if (e.Defense || !SpellMatches(e, spell) || !QteTalentFires(e, rank)) continue;
                if (e.Action == "Cleanse")
                {
                    var debuff = PlayerEffects.FirstOrDefault(x => !x.IsBuff && x.TurnsLeft > 0 && x.Type is "dot" or "cc" or "debuff");
                    if (debuff != null) { PlayerEffects.Remove(debuff); log.Add(new LogEntry($"     ✦ {QteSource}: {debuff.Name} is cleansed!", LogLevel.Heal)); }
                }
                else if (e.Action == "ExtendHot")
                {
                    var hot = PlayerEffects.FirstOrDefault(x => x.Type == "hot" && x.Name.StartsWith(spell.SpellName, StringComparison.OrdinalIgnoreCase));
                    if (hot != null) { hot.TurnsLeft += (int)Math.Max(1, v); log.Add(new LogEntry($"     ✦ {QteSource}: {spell.SpellName} lasts longer!", LogLevel.Heal)); }
                }
            }
        }

        /// <summary>Your Fear doesn't break on damage (Dark Grip).</summary>
        private void TalentsCcApplied(ActiveEffect cc)
        {
            if (CrowdControl.GetFamily(cc.Name) == CcFamily.Fear && HasRule("FearNoBreak")) cc.UnbreakableByDamage = true;
        }

        // ── The enemy hitting the player ──────────────────────────────────

        /// <summary>
        /// An enemy hit is about to land (after the QTE press). Defence quick-time talents can stop it,
        /// Ardent Defender softens it, and being hit / crit / blocking sets off chance effects.
        /// Returns the damage that still lands.
        /// </summary>
        private int TalentsIncomingHit(int damage, bool crit, bool blocked, List<LogEntry> log)
        {
            if (Player.TalentRanks.Count == 0 || damage <= 0) return damage;

            foreach (var (e, v, rank) in Talent("QteBonus"))
            {
                if (!e.Defense || !QteTalentFires(e, rank)) continue;
                log.Add(new LogEntry(e.Action == "Dodge" ? "     ✦ Perfect sway: you dodge it!" : "     ✦ Perfect guard: you block it completely!", LogLevel.Dodge));
                if (e.Action == "FullBlock") TalentsOnBlock(damage, log);
                return 0;
            }

            var ardent = Talent("Rule").FirstOrDefault(r => r.Effect.Rule == "LowHpDamageTaken");
            if (ardent.Effect != null && Player.Hp * 100.0 / Math.Max(1, Player.MaxHp) < (ardent.Effect.BelowPct ?? 35))
                damage = Math.Max(1, (int)Math.Round(damage * (1.0 - ardent.Value / 100.0)));

            foreach (var (e, v, rank) in Procs("OnDamaged"))
                if (e.Action == "HealMaxHpPct" && Roll(e.ChanceAt(rank)))
                    HealPlayer((int)Math.Round(Player.MaxHp * v / 100.0), "Gift of the Ox", log);

            if (crit)
                foreach (var (e, v, rank) in Procs("OnCritTaken"))
                {
                    if (!Roll(e.ChanceAt(rank))) continue;
                    switch (e.Action)
                    {
                        case "DamageBuff": _talent.DamagePct = v; _talent.DamageLeft = e.Actions ?? 2; log.Add(new LogEntry($"     ✦ Enrage: +{v:0}% damage on your next {e.Actions ?? 2} actions.", LogLevel.Damage)); break;
                        case "HealOverTime":
                        {
                            int rounds = e.Rounds ?? 3;
                            var hot = new ActiveEffect("Blood Craze", "hot", Math.Max(1, (int)Math.Round(Player.MaxHp * v / 100.0 / rounds)), rounds, true);
                            ApplyOrRefreshEffect(PlayerEffects, hot, log);
                            break;
                        }
                        case "HealPctOfHitOverTime":
                        {
                            int rounds = e.Rounds ?? 3;
                            var hot = new ActiveEffect("Blessed Recovery", "hot", Math.Max(1, (int)Math.Round(damage * v / 100.0 / rounds)), rounds, true);
                            ApplyOrRefreshEffect(PlayerEffects, hot, log);
                            break;
                        }
                        case "BlockBuff": _talent.BlockPct = v; _talent.BlockRounds = e.Rounds ?? 3; log.Add(new LogEntry($"     ✦ Redoubt: +{v:0}% block.", LogLevel.Dodge)); break;
                        case "ReflectPctOfHit":
                        {
                            int back = Math.Max(1, (int)Math.Round(damage * v / 100.0));
                            EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - back);
                            log.Add(new LogEntry($"     ✦ Eye for an Eye: {Enemy.Name} takes {back} damage back!", LogLevel.Damage));
                            OnDamaged(toPlayer: false, back, log);
                            break;
                        }
                    }
                }

            if (blocked) TalentsOnBlock(damage, log);
            return damage;
        }

        private void TalentsOnBlock(int damage, List<LogEntry> log)
        {
            foreach (var (e, v, rank) in Procs("OnBlock"))
            {
                if (!Roll(e.ChanceAt(rank))) continue;
                switch (e.Action)
                {
                    case "GainResource": GainResource((int)Math.Round(v), "Block", log); break;
                    case "GainResourcePct": GainResource(Math.Max(1, (int)Math.Round(Player.MaxMana * v / 100.0)), "Block", log); break;
                    case "Thorns":
                    {
                        int back = Math.Max(1, (int)Math.Round(GetBlockValue(Player.Block, Player.Strength) * v / 100.0));
                        EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - back);
                        log.Add(new LogEntry($"     ✦ Spiked Shield: {Enemy.Name} takes {back} damage!", LogLevel.Damage));
                        OnDamaged(toPlayer: false, back, log);
                        break;
                    }
                }
            }
        }

        /// <summary>After you dodge or parry: Improved Revenge readies a stun on your next attack.</summary>
        private void TalentsOnAvoid(List<LogEntry> log)
        {
            foreach (var (e, v, rank) in Procs("OnAvoid"))
                if (e.Action == "StunNextAttack" && Roll(v))
                {
                    _talent.StunNextAttack = true;
                    log.Add(new LogEntry("     ✦ Revenge: your next attack will stun.", LogLevel.CC));
                }
        }

        /// <summary>A stun readied by Improved Revenge lands with your next hit.</summary>
        private void TalentsStunReady(List<LogEntry> log)
        {
            if (!_talent.StunNextAttack) return;
            _talent.StunNextAttack = false;
            TalentCcOnEnemy("Stun", 1, "Revenge", log);
        }

        /// <summary>Iron Will: crowd control on you is shorter.</summary>
        private int TalentShorterCc(string ccName, int rounds)
        {
            var family = CrowdControl.GetFamily(ccName);
            foreach (var (e, v, _) in Talent("Rule"))
                if (e.Rule == "ShorterCc" && e.CcNames().Any(n => CrowdControl.GetFamily(n) == family))
                    rounds = Math.Max(1, rounds - (int)Math.Round(v));
            return rounds;
        }

        /// <summary>Spirit of Redemption: once per fight, survive a killing blow and can't be hurt for a while.</summary>
        private bool TalentsCheatDeath(List<LogEntry> log)
        {
            if (Player.Hp > 0 || _talent.CheatDeathUsed || !HasRule("CheatDeath")) return false;
            _talent.CheatDeathUsed = true;
            var rule = Talent("Rule").First(r => r.Effect.Rule == "CheatDeath");
            Player.Hp = 1;
            var spirit = new ActiveEffect("Spirit of Redemption", "buff", 0, rule.Effect.Rounds ?? 2, true) { DamageTakenModPercent = -100 };
            ApplyOrRefreshEffect(PlayerEffects, spirit, log);
            log.Add(new LogEntry("  ✦ Spirit of Redemption: you refuse to fall! Damage can't touch you for a moment.", LogLevel.Heal));
            return true;
        }

        /// <summary>Improved Healthstone: potions heal more.</summary>
        private void TalentsPotionUsed(int healed, List<LogEntry> log)
        {
            double pct = RuleTotal("PotionHealing");
            if (pct > 0 && healed > 0) HealPlayer((int)Math.Round(healed * pct / 100.0), "Improved Healthstone", log);
        }

        /// <summary>Meditation-style talents: more mana regen.</summary>
        private int TalentRegen(int regen)
        {
            double pct = RuleTotal("CastingRegen");
            return pct > 0 && Player.ResourceType == ResourceType.Mana ? (int)Math.Round(regen * (1.0 + pct / 100.0)) : regen;
        }
    }
}

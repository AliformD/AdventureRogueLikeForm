using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Plain-words text for the combat screen: what an enemy can do, what an effect does,
    /// what a spell does, and who acts first. No UI code here, so it can be tested.
    /// </summary>
    public static class CombatInfo
    {
        // ── Difficulty ──────────────────────────────────────────────────

        /// <summary>Classic-style difficulty word from how many levels the enemy is above you.</summary>
        public static string DifficultyWord(int levelsAboveYou) => levelsAboveYou switch
        {
            <= -5 => "Trivial",
            <= -1 => "Easy",
            0     => "Even",
            <= 2  => "Hard",
            _     => "Very hard ☠",
        };

        // ── Enemy ───────────────────────────────────────────────────────

        /// <summary>A short one-line stat summary for the enemy card.</summary>
        public static string EnemyStatLine(Enemy enemy)
            => $"ATK {enemy.Atk}  ·  ARMOR {enemy.Def}  ·  SPD {enemy.Spd}  ·  CRIT {enemy.CritChance * 100:F0}%  ·  DODGE {enemy.DodgeChance * 100:F0}%";

        /// <summary>
        /// Everything the player should know about an enemy, one line per fact.
        /// Shown when you hover the enemy card.
        /// </summary>
        public static List<string> DescribeEnemy(Enemy enemy, int currentHp, int maxHp, int playerLevel)
        {
            int gap = enemy.Level - playerLevel;
            string tier = enemy.UsesScript ? "Boss" : enemy.IsElite ? "Elite" : "Normal";
            double armorCut = CombatStatScaler.Default.GetArmorMitigation(enemy.Level, enemy.Def);
            double yourMiss = 1.0 - CombatStatScaler.Default.GetHitChance(playerLevel, 0, enemy.Level);

            var lines = new List<string>
            {
                enemy.Name,
                $"Level {enemy.Level} {enemy.Type} {enemy.Class}  ·  {tier}  ·  {DifficultyWord(gap)} for you",
                $"HP {currentHp} / {maxHp}",
                $"Attack {enemy.Atk}  ·  Armor {enemy.Def} (blocks {armorCut * 100:F0}% of physical damage)",
                $"Speed {enemy.Spd}  ·  Crit {enemy.CritChance * 100:F0}%  ·  Dodge {enemy.DodgeChance * 100:F0}%",
                $"Attacks with: {StyleWord(enemy.Style)} ({enemy.AttackSchool})",
            };
            if (gap > 0)
                lines.Add($"It is {gap} level{(gap == 1 ? "" : "s")} above you: your miss chance is about {yourMiss * 100:F0}% without Hit gear.");

            var resist = enemy.Resistances.Where(r => r.Value != 0).ToList();
            if (resist.Count > 0)
                lines.Add("Resists: " + string.Join(", ", resist.Select(r =>
                    r.Value >= 100 ? $"{r.Key} (immune)" : r.Value > 0 ? $"{r.Key} {r.Value}%" : $"{r.Key} weak (+{-r.Value}% damage)")));

            if (enemy.CcImmunities.Count > 0)
                lines.Add("Can't be: " + string.Join(", ", enemy.CcImmunities.Select(CrowdControl.Describe)));

            if (enemy.RegenPercent > 0)
                lines.Add($"Regenerates {enemy.RegenPercent}% of its max HP each round.");

            foreach (var hit in enemy.OnHitEffects)
                lines.Add($"Its hits can apply {hit.Name} ({hit.Chance}% chance, {hit.Turns} rounds).");

            if (enemy.Spells.Count > 0)
            {
                lines.Add(enemy.UsesScript ? "Move script (in order):" : "Spells:");
                foreach (var spell in enemy.Spells)
                    lines.Add($"  • {spell.SpellName}" + (string.IsNullOrWhiteSpace(spell.Description) ? "" : $": {spell.Description}"));
            }
            else
            {
                lines.Add("No spells: basic attacks only.");
            }
            return lines;
        }

        private static string StyleWord(AttackStyle style) => style switch
        {
            AttackStyle.Caster => "spells (Silence stops it, Root doesn't)",
            AttackStyle.Ranged => "ranged attacks (Root doesn't stop it)",
            _                  => "melee (Root stops it)",
        };

        // ── Effects ─────────────────────────────────────────────────────

        /// <summary>True for internal bookkeeping effects that should never be shown (e.g. "__EchoDepth").</summary>
        public static bool IsHidden(ActiveEffect fx) => fx.Name.StartsWith("__", StringComparison.Ordinal) || fx.Type == "system";

        /// <summary>
        /// Explains an effect in plain words, built from what it actually does.
        /// Used for the hover tooltip on buff and debuff badges.
        /// </summary>
        public static string ExplainEffect(ActiveEffect fx)
        {
            var parts = new List<string>();

            if (fx.Type == "cc")
                parts.Add(ExplainCc(CrowdControl.GetFamily(fx.Name)));
            if (fx.Type == "dot" && fx.BurstDamage > 0)
                parts.Add($"Deals nothing while it ticks, then {fx.BurstDamage} {fx.School} damage when it ends.");
            else if (fx.Type == "dot")
                parts.Add($"Deals {fx.Magnitude}{(fx.RampsEachTick ? " × stacks" : "")} {fx.School} damage at the end of each round." +
                          (fx.RampsEachTick ? " Gains a stack every tick." : ""));
            if (fx.Type == "hot")
                parts.Add($"Heals {fx.Magnitude} HP at the end of each round.");
            if (fx.BonusPerOtherDotPercent > 0)
                parts.Add($"Deals {fx.BonusPerOtherDotPercent}% more for every other damage-over-time effect on the target.");

            if (fx.AbsorbRemaining > 0)
                parts.Add($"Absorbs the next {fx.AbsorbRemaining} damage.");
            if (fx.CritModPercent != 0)
                parts.Add($"{Signed(fx.CritModPercent)}% crit chance.");
            if (fx.DodgeModPercent != 0)
                parts.Add($"{Signed(fx.DodgeModPercent)}% dodge chance.");
            if (fx.ArmorModPercent != 0)
                parts.Add($"{Signed(fx.ArmorModPercent)}% armor.");
            if (fx.BlockModPercent != 0)
                parts.Add($"{Signed(fx.BlockModPercent)}% block.");
            if (fx.DamageTakenModPercent != 0)
                parts.Add($"Takes {Math.Abs(fx.DamageTakenModPercent)}% {(fx.DamageTakenModPercent > 0 ? "more" : "less")} damage.");
            if (fx.DamageDealtModPercent != 0)
                parts.Add($"Deals {Math.Abs(fx.DamageDealtModPercent)}% {(fx.DamageDealtModPercent > 0 ? "more" : "less")} damage.");
            if (fx.OnlySchool != null)
                parts.Add($"{fx.Magnitude}% more {fx.OnlySchool} damage taken.");
            else if (fx.Type == "debuff" && fx.Magnitude > 0 && fx.DamageTakenModPercent == 0)
                parts.Add($"Takes {fx.Magnitude}% more damage.");
            if (fx.Type == "buff" && fx.Magnitude > 0 && (fx.BuffAllDamage || fx.BuffSchool != null))
                parts.Add($"+{fx.Magnitude}% {(fx.BuffAllDamage ? "all" : fx.BuffSchool.ToString())} damage.");
            if (fx.LockedSchool != null)
                parts.Add($"Can't cast {fx.LockedSchool} spells.");
            if (fx.MaxStacks > 1)
                parts.Add($"Stacks: {fx.StackCount} of {fx.MaxStacks}.");

            var sb = new StringBuilder();
            sb.AppendLine(fx.Name);
            sb.AppendLine($"{TypeWord(fx)}  ·  {fx.TurnsLeft} round{(fx.TurnsLeft == 1 ? "" : "s")} left");
            sb.AppendLine("────────────────────────────");
            if (!string.IsNullOrWhiteSpace(fx.Description))
                sb.AppendLine(fx.Description);
            foreach (var p in parts.Distinct())
                sb.AppendLine(p);
            if (parts.Count == 0 && string.IsNullOrWhiteSpace(fx.Description))
                sb.AppendLine(fx.IsBuff ? "A helpful effect." : "A harmful effect.");
            return sb.ToString().TrimEnd();
        }

        private static string TypeWord(ActiveEffect fx) => fx.Type switch
        {
            "dot" => "Damage over time",
            "hot" => "Heal over time",
            "cc"  => "Crowd control",
            _     => fx.IsBuff ? "Buff" : "Debuff",
        };

        /// <summary>What a crowd-control family does, in plain words.</summary>
        public static string ExplainCc(CcFamily family) => family switch
        {
            CcFamily.Stun         => "Stunned: can't act. Damage does not break it.",
            CcFamily.Incapacitate => "Incapacitated: can't act. Any damage breaks it. Heals 10% HP each round while it lasts.",
            CcFamily.Fear         => "Feared: can't act. Breaks after taking enough damage (20% of max HP).",
            CcFamily.Freeze       => "Frozen: rooted in place (melee attacks can't reach). Counts as frozen for Shatter.",
            CcFamily.Slow         => "Slowed: can still act, but acts second.",
            CcFamily.Root         => "Rooted: melee attacks can't reach. Spells and ranged attacks still work.",
            CcFamily.Silence      => "Silenced: can't cast spells. Physical attacks (weapon strikes, punches, kicks) still work.",
            CcFamily.Disarm       => "Disarmed: weapon attacks deal half damage. Unarmed attacks (Monk) and spells are not affected.",
            CcFamily.Disorient    => "Disoriented: 25% extra chance to miss.",
            CcFamily.Charm        => "Charmed: attacks itself.",
            CcFamily.Interrupt    => "Interrupted: locked out of one school of magic.",
            _                     => "Crowd control.",
        };

        private static string Signed(int value) => value > 0 ? $"+{value}" : value.ToString();

        // ── Spells ──────────────────────────────────────────────────────

        /// <summary>
        /// The resource a spell is paid with. Druid spells name their own (Bear spells cost Anger, Cat spells
        /// Energy, the rest Mana); every other class pays with its one resource.
        /// </summary>
        public static string CostResource(Spell spell, string playerResource)
            => !string.IsNullOrEmpty(spell.RequiredForm) || !string.IsNullOrEmpty(spell.ShiftsToForm)
                ? (string.IsNullOrEmpty(spell.ResourceType) ? "Mana" : spell.ResourceType)
                : playerResource;

        /// <summary>Druid: which form the spell needs, and combo point rules. Null for everything else.</summary>
        public static string? FormLine(Spell spell)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(spell.ShiftsToForm)) parts.Add($"Changes you into {spell.ShiftsToForm} Form");
            else if (!string.IsNullOrEmpty(spell.RequiredForm) && !string.Equals(spell.RequiredForm, "Any", StringComparison.OrdinalIgnoreCase))
                parts.Add(spell.RequiredForm == "Caster" ? "Caster form (shifts you back if needed)" : $"{spell.RequiredForm} Form (shifts you in if needed)");
            else if (!string.IsNullOrEmpty(spell.RequiredForm)) parts.Add("Works in any form");
            if ((spell.ComboPointsGenerated ?? 0) > 0) parts.Add($"+{spell.ComboPointsGenerated} combo point");
            if (spell.SpendsComboPoints) parts.Add("Finisher: spends all combo points");
            if (spell.OpenerOnly) parts.Add("Opener: first round only");
            return parts.Count == 0 ? null : string.Join("  ·  ", parts);
        }

        /// <summary>Hover text for a spell button: numbers first, then the spell's own description.</summary>
        public static string DescribeSpell(Spell spell, string resourceName)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{spell.SpellName}  ({spell.SpellRange})");
            sb.AppendLine(spell.TagLine);

            var numbers = new List<string>();
            if (spell.ResourceCost > 0) numbers.Add($"Cost {spell.ResourceCost} {CostResource(spell, resourceName)}");
            numbers.Add(spell.Cooldown > 0 ? $"Cooldown {spell.Cooldown} round{(spell.Cooldown == 1 ? "" : "s")}" : "No cooldown");
            if (spell.StrikesFirst) numbers.Add("Priority: always goes first");
            if (spell.ActsLast) numbers.Add("Slow cast: always goes last");
            if (!spell.CanSpellMiss) numbers.Add("Can't miss");
            sb.AppendLine(string.Join("  ·  ", numbers));

            string? form = FormLine(spell);
            if (form != null) sb.AppendLine(form);
            if ((spell.Damage ?? 0) > 0) sb.AppendLine($"Base damage {spell.Damage}{DirectScaling(spell)}");
            if ((spell.DotDamage ?? 0) > 0 && (spell.DotDamageDuration ?? 0) > 0)
                sb.AppendLine($"Damage over time: {spell.DotDamage}{DotScaling(spell)} per round for {spell.DotDamageDuration} rounds");
            if ((spell.HealAmount ?? 0) > 0) sb.AppendLine($"Heals {spell.HealAmount}");
            if (!string.IsNullOrEmpty(spell.CrowdControlEffect))
                sb.AppendLine($"Control: {spell.CrowdControlEffect}" + (spell.CrowdControlDuration > 0 ? $" for {spell.CrowdControlDuration} rounds" : ""));

            if (!string.IsNullOrWhiteSpace(spell.Description))
            {
                sb.AppendLine("────────────────────────────");
                sb.AppendLine(spell.Description);
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// How much of your Attack Power or Spell Power a hit adds (its coefficient),
        /// e.g. " + 90% of Spell Power". Same rules as the combat engine.
        /// </summary>
        public static string DirectScaling(Spell spell)
        {
            bool physical = spell.SpellRange == "Melee" || spell.School == SpellSchool.Physical;
            var parts = new List<string>();
            float ap = spell.AttackPowerModifier ?? (physical ? spell.ScalingModifier : 0f);
            float sp = spell.SpellPowerModifier ?? (!physical ? spell.ScalingModifier : 0f);
            if (ap > 0) parts.Add($"{ap * 100:0}% of Attack Power");
            if (sp > 0) parts.Add($"{sp * 100:0}% of Spell Power");
            return parts.Count == 0 ? "" : " + " + string.Join(" + ", parts);
        }

        /// <summary>The coefficient each damage-over-time tick gets, e.g. " + 10% of Spell Power".</summary>
        public static string DotScaling(Spell spell)
        {
            var parts = new List<string>();
            if ((spell.DotDamageAPModifier ?? 0) > 0) parts.Add($"{spell.DotDamageAPModifier * 100:0}% of Attack Power");
            if ((spell.DotDamageSPModifier ?? 0) > 0) parts.Add($"{spell.DotDamageSPModifier * 100:0}% of Spell Power");
            return parts.Count == 0 ? "" : " + " + string.Join(" + ", parts);
        }

        // ── Turn order ──────────────────────────────────────────────────

        /// <summary>Who will act first this round if you use a normal move, and why.</summary>
        public static string DescribeTurnOrder(CombatEngine engine)
        {
            bool youFirst = engine.PlayerIsFasterThisRoundPreview(out float yourSpeed, out float theirSpeed);
            string speeds = $"speed {yourSpeed:F0} vs {theirSpeed:F0}";
            string order = youFirst
                ? $"▶ YOU ACT FIRST  ({speeds})"
                : $"▶ {engine.Enemy.Name.ToUpper()} ACTS FIRST  ({speeds})\nPriority moves and items still go first.";
            string form = DescribeForm(engine);
            return form.Length == 0 ? order : form + "\n" + order;
        }

        /// <summary>Druid only: "🐾 Cat Form · Combo points 3/5 · Mana 90/140 kept aside". Empty for other classes.</summary>
        public static string DescribeForm(CombatEngine engine)
        {
            if (engine.PlayerForm == null) return "";
            var parts = new List<string> { $"🐾 {DruidForms.DisplayName(engine.PlayerForm)}" };
            if (engine.PlayerForm == DruidForms.Cat)
                parts.Add($"Combo points {engine.ComboPoints}/{DruidForms.MaxComboPoints}");
            if (!DruidForms.UsesManaBar(engine.PlayerForm))
                parts.Add($"Mana {engine.StoredMana}/{engine.DruidMaxMana} kept aside");
            return string.Join("  ·  ", parts);
        }
    }
}

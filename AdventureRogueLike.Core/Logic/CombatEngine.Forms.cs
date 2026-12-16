using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Druid shapeshift forms (design/spells/druid.md, "Form system").
    ///
    /// How it plays:
    /// - A Druid starts every fight in Caster form (Mana).
    /// - Picking a spell that needs another form shifts you first, then casts it, in the same round
    ///   ("shift and act"). Shifting into an animal form costs a little Mana; going back to Caster is free.
    /// - Bear uses Anger (starts at <see cref="BearStartAnger"/>), Cat uses Energy (starts at
    ///   <see cref="CatStartEnergy"/>) and combo points. Your Mana is kept aside while you are an animal
    ///   and keeps regenerating, so Mana spells (Thorns, Barkskin...) still work in every form.
    /// - While in Bear or Cat, the player's normal resource bar shows Anger or Energy, so every existing
    ///   rule for those resources (Anger from hits, Energy regen, Wait) works without special cases.
    /// - Everything goes back to normal when the fight ends.
    /// </summary>
    public static class DruidForms
    {
        public const string Caster = "Caster";
        public const string Bear = "Bear";
        public const string Cat = "Cat";
        public const string Moonkin = "Moonkin";
        public const string Travel = "Travel";
        public const string AnyForm = "Any";

        /// <summary>Shifting into an animal form costs this share of your max Mana (Classic "powershifting" limit).</summary>
        public const double ShiftManaPercent = 0.08;
        public const int BearStartAnger = 20;
        public const int CatStartEnergy = 100;   // tuning: a full bar, like a Rogue starts a fight with (design said 40)
        public const int FormResourceMax = 100;
        public const int MaxComboPoints = 5;

        // Form bonuses (druid.md)
        public const int BearArmorPercent = 80;
        public const int BearMaxHpPercent = 15;
        public const int CatCritPercent = 5;
        /// <summary>Tuning (2026-12-16 simulator): cats had no defense at all and lost too often past level 30.</summary>
        public const int CatDodgePercent = 5;
        public const int CatPhysicalDamagePercent = 10;
        public const float CatSpeedMultiplier = 1.15f;
        public const int MoonkinArmorPercent = 100;
        public const int MoonkinCritPercent = 5;
        public const int MoonkinDamagePercent = 10;

        public static bool IsDruid(Character? player)
            => player != null && string.Equals(player.ClassType, "Druid", StringComparison.OrdinalIgnoreCase);

        /// <summary>Bear and Cat use their own bar; Caster, Moonkin and Travel use Mana.</summary>
        public static bool UsesManaBar(string form) => form is not (Bear or Cat);

        public static string DisplayName(string form) => form == Caster ? "Caster Form" : $"{form} Form";

        /// <summary>True for heals, which Moonkin form can't cast.</summary>
        public static bool IsHeal(Spell spell)
            => (spell.HealAmount ?? 0) > 0 || spell.HealPercentMaxHp.HasValue || spell.IsHealOverTime;
    }

    public partial class CombatEngine
    {
        /// <summary>The Druid's current form ("Caster", "Bear", "Cat"...). Null for every other class.</summary>
        public string? PlayerForm { get; private set; }

        /// <summary>Druid in Bear or Cat: the Mana kept aside until you go back to a Mana form.</summary>
        public int StoredMana { get; private set; }

        /// <summary>Cat Form combo points (0-5). Builders add them, finishers spend them all.</summary>
        public int ComboPoints { get; private set; }

        /// <summary>The Druid's real Mana bar (max), even while an animal form shows Anger or Energy.</summary>
        public int DruidMaxMana => _druidMaxMana;

        private int _druidMaxMana;
        private ResourceType _druidBaseResource = ResourceType.Mana;
        private int _bearHpBonus;
        private bool _shiftedThisRound;

        /// <summary>The Druid's Mana right now, wherever it is kept.</summary>
        public int DruidMana => PlayerForm == null || DruidForms.UsesManaBar(PlayerForm) ? Player.Mana : StoredMana;

        private void StartForms()
        {
            PlayerForm = null;
            StoredMana = 0;
            ComboPoints = 0;
            _bearHpBonus = 0;
            _shiftedThisRound = false;
            if (!DruidForms.IsDruid(Player)) return;

            PlayerForm = DruidForms.Caster;
            _druidBaseResource = Player.ResourceType;
            _druidMaxMana = Player.MaxMana;
        }

        /// <summary>
        /// The form a spell needs you to change into first, or null when you can cast it as you are.
        /// </summary>
        public string? FormNeededFor(Spell spell)
        {
            if (PlayerForm == null) return null;
            if (!string.IsNullOrEmpty(spell.ShiftsToForm)) return null;   // a form spell is its own shift
            string req = (spell.RequiredForm ?? "").Trim();
            if (req.Length == 0 || string.Equals(req, DruidForms.AnyForm, StringComparison.OrdinalIgnoreCase))
                return null;

            if (string.Equals(req, DruidForms.Caster, StringComparison.OrdinalIgnoreCase))
            {
                if (PlayerForm == DruidForms.Caster) return null;
                if (PlayerForm == DruidForms.Moonkin && !DruidForms.IsHeal(spell)) return null;   // Moonkin casts caster spells, not heals
                return DruidForms.Caster;
            }

            var options = req.Split(" or ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (options.Any(o => string.Equals(o, PlayerForm, StringComparison.OrdinalIgnoreCase))) return null;
            return Normalize(options[0]);
        }

        private static string Normalize(string form)
            => new[] { DruidForms.Caster, DruidForms.Bear, DruidForms.Cat, DruidForms.Moonkin, DruidForms.Travel }
                   .FirstOrDefault(f => string.Equals(f, form, StringComparison.OrdinalIgnoreCase)) ?? form;

        /// <summary>Mana it costs to change into a form. Going back to Caster is free.</summary>
        public int ShiftCost(string toForm)
            => toForm == DruidForms.Caster ? 0 : Math.Max(1, (int)Math.Round(_druidMaxMana * DruidForms.ShiftManaPercent));

        /// <summary>True when the spell's cost is paid from Mana (wherever it is kept), not Anger or Energy.</summary>
        private bool PaidWithMana(Spell spell)
        {
            if (!string.IsNullOrEmpty(spell.ShiftsToForm)) return true;
            if (string.IsNullOrEmpty(spell.ResourceType)) return true;
            return Enum.TryParse<ResourceType>(spell.ResourceType, true, out var t) ? t == ResourceType.Mana : true;
        }

        /// <summary>
        /// What casting this spell costs a Druid, counting the form change it needs.
        /// Returns false with a reason when you can't pay for it.
        /// </summary>
        private bool DruidCanAfford(Spell spell, out string reason)
        {
            reason = "";
            if (!string.IsNullOrEmpty(spell.ShiftsToForm))
            {
                string to = Normalize(spell.ShiftsToForm!);
                if (to == PlayerForm) { reason = $"You are already in {DruidForms.DisplayName(to)}."; return false; }
                int cost = ShiftCost(to);
                if (DruidMana < cost) { reason = $"Not enough mana to change form ({DruidMana}/{cost})."; return false; }
                return true;
            }

            string? target = FormNeededFor(spell);
            string formAfter = target ?? PlayerForm!;
            int mana = DruidMana;
            if (target != null)
            {
                int shift = ShiftCost(target);
                if (mana < shift) { reason = $"Not enough mana to change into {DruidForms.DisplayName(target)} ({mana}/{shift})."; return false; }
                mana -= shift;
            }

            if (spell.SpendsComboPoints)
            {
                int cp = formAfter == PlayerForm ? ComboPoints : 0;
                if (cp < 1) { reason = $"{spell.SpellName} needs at least 1 combo point."; return false; }
            }

            if (PaidWithMana(spell))
            {
                if (mana < TalentCostNow(spell)) { reason = $"Not enough mana to cast {spell.SpellName}! ({mana}/{TalentCostNow(spell)} mana needed)"; return false; }
                return true;
            }

            int bar = target switch
            {
                DruidForms.Bear => DruidForms.BearStartAnger,
                DruidForms.Cat => DruidForms.CatStartEnergy,
                null => Player.Mana,
                _ => 0,
            };
            if (bar < TalentCostNow(spell))
            {
                string res = formAfter == DruidForms.Bear ? "anger" : "energy";
                reason = $"Not enough {res} to cast {spell.SpellName}! ({bar}/{TalentCostNow(spell)} {res} needed)";
                return false;
            }
            return true;
        }

        /// <summary>For the combat screen: can you use this spell right now (resource, form change, combo points)?</summary>
        public bool CanAffordSpell(Spell spell) => CanAffordSpell(spell, out _);

        public bool CanAffordSpell(Spell spell, out string reason)
        {
            if (spell.OpenerOnly && TurnCount > 0)
            {
                reason = $"{spell.SpellName} only works as your first move of a fight.";
                return false;
            }
            if (PlayerForm != null) return DruidCanAfford(spell, out reason);
            reason = Player.Mana >= TalentCostNow(spell) ? ""
                : $"Not enough {Player.ResourceName.ToLower()} to cast {spell.SpellName}! ({Player.Mana}/{TalentCostNow(spell)} {Player.ResourceName.ToLower()} needed)";
            return Player.Mana >= TalentCostNow(spell);
        }

        /// <summary>For the combat screen: "15 Anger", "Bear · 15 Anger", "11 Mana", "free".</summary>
        public string SpellCostText(Spell spell)
        {
            if (PlayerForm == null)
                return TalentCostNow(spell) > 0 ? $"{TalentCostNow(spell)} {Player.ResourceName}" : "free";

            if (!string.IsNullOrEmpty(spell.ShiftsToForm))
            {
                int c = ShiftCost(Normalize(spell.ShiftsToForm!));
                return c > 0 ? $"{c} Mana" : "free";
            }
            string res = PaidWithMana(spell) ? "Mana" : (spell.ResourceType ?? "Mana");
            string cost = TalentCostNow(spell) > 0 ? $"{TalentCostNow(spell)} {res}" : "free";
            string? target = FormNeededFor(spell);
            return target == null ? cost : $"{target} · {cost}";
        }

        /// <summary>Changes the Druid into a form: pays the Mana, swaps the resource bar and the form bonus.</summary>
        private void ShiftInto(string to, List<LogEntry> log)
        {
            if (PlayerForm == null || to == PlayerForm) return;
            int cost = ShiftCost(to);
            string from = PlayerForm;

            // 1. Pay from Mana, wherever it is.
            if (DruidForms.UsesManaBar(from)) Player.Mana -= cost;
            else StoredMana -= cost;

            // 2. Leave the old form.
            LeaveForm(from);

            // 3. Enter the new one.
            PlayerForm = to;
            switch (to)
            {
                case DruidForms.Bear:
                    StoredMana = Player.Mana;
                    Player.ResourceType = ResourceType.Anger;
                    Player.MaxMana = DruidForms.FormResourceMax;
                    Player.Mana = DruidForms.BearStartAnger;
                    _bearHpBonus = Math.Max(1, _druidBaseMaxHp * DruidForms.BearMaxHpPercent / 100);
                    Player.MaxHp += _bearHpBonus;
                    Player.Hp += _bearHpBonus;
                    AddFormEffect(new ActiveEffect("Bear Form", "buff", 0, 99, true) { ArmorModPercent = DruidForms.BearArmorPercent,
                        Description = $"Bear Form: +{DruidForms.BearArmorPercent}% armor, +{DruidForms.BearMaxHpPercent}% max HP. Uses Anger." });
                    break;
                case DruidForms.Cat:
                    StoredMana = Player.Mana;
                    Player.ResourceType = ResourceType.Energy;
                    Player.MaxMana = DruidForms.FormResourceMax;
                    Player.Mana = DruidForms.CatStartEnergy;
                    AddFormEffect(new ActiveEffect("Cat Form", "buff", DruidForms.CatPhysicalDamagePercent, 99, true)
                    {
                        CritModPercent = DruidForms.CatCritPercent, DodgeModPercent = DruidForms.CatDodgePercent,
                        Description = $"Cat Form: +{DruidForms.CatCritPercent}% crit, +{DruidForms.CatDodgePercent}% dodge, +{DruidForms.CatPhysicalDamagePercent}% physical damage, faster. Uses Energy and combo points.",
                    });
                    break;
                case DruidForms.Moonkin:
                    AddFormEffect(new ActiveEffect("Moonkin Form", "buff", DruidForms.MoonkinDamagePercent, 99, true)
                    {
                        ArmorModPercent = DruidForms.MoonkinArmorPercent, CritModPercent = DruidForms.MoonkinCritPercent, BuffAllDamage = true,
                        Description = $"Moonkin Form: +{DruidForms.MoonkinArmorPercent}% armor, +{DruidForms.MoonkinCritPercent}% crit, +{DruidForms.MoonkinDamagePercent}% spell damage. No heals.",
                    });
                    break;
                case DruidForms.Travel:
                    AddFormEffect(new ActiveEffect("Travel Form", "buff", 0, 99, true) { Description = "Travel Form: you act first and can always run from a normal fight." });
                    break;
            }

            string costText = cost > 0 ? $"  [-{cost} mana]" : "";
            log.Add(new LogEntry($"  🐾 You shift into {DruidForms.DisplayName(to)}!{costText}", LogLevel.System));
        }

        private int _druidBaseMaxHp => Player.MaxHp - _bearHpBonus;

        private void AddFormEffect(ActiveEffect effect)
        {
            effect.SkipNextTick = true;
            PlayerEffects.Add(effect);
        }

        /// <summary>Takes off a form's bonus and gives the Mana bar back.</summary>
        private void LeaveForm(string from)
        {
            PlayerEffects.RemoveAll(e => e.Type == "buff" &&
                e.Name is "Bear Form" or "Cat Form" or "Moonkin Form" or "Travel Form");

            if (from == DruidForms.Bear && _bearHpBonus > 0)
            {
                Player.MaxHp -= _bearHpBonus;
                if (Player.Hp > 0) Player.Hp = Math.Clamp(Player.Hp, 1, Player.MaxHp);
                _bearHpBonus = 0;
            }
            if (from == DruidForms.Cat) ComboPoints = 0;
            if (!DruidForms.UsesManaBar(from))
            {
                Player.ResourceType = _druidBaseResource;
                Player.MaxMana = _druidMaxMana;
                Player.Mana = Math.Clamp(StoredMana, 0, _druidMaxMana);
                StoredMana = 0;
            }
        }

        /// <summary>Before a Druid's spell: change form if the spell needs it. Returns the form after.</summary>
        private void ShiftForSpell(Spell spell, List<LogEntry> log)
        {
            if (PlayerForm == null) return;
            string? to = !string.IsNullOrEmpty(spell.ShiftsToForm) ? Normalize(spell.ShiftsToForm!) : FormNeededFor(spell);
            if (to == null || to == PlayerForm) return;
            ShiftInto(to, log);
            _shiftedThisRound = true;
        }

        /// <summary>Pays a spell's cost from the right pool: Mana (even when kept aside) or the form bar.</summary>
        private void PayForSpell(Spell spell)
        {
            if (!string.IsNullOrEmpty(spell.ShiftsToForm)) return;   // the shift itself was the cost
            if (PlayerForm != null && PaidWithMana(spell) && !DruidForms.UsesManaBar(PlayerForm))
                StoredMana = Math.Max(0, StoredMana - TalentCostNow(spell));
            else
                Player.Mana -= TalentCostNow(spell);
        }

        /// <summary>Text for the cast line, e.g. "-15 anger".</summary>
        private string CostLogText(Spell spell)
        {
            if (!string.IsNullOrEmpty(spell.ShiftsToForm)) return "form change";
            if (TalentCostNow(spell) <= 0) return "free";
            string res = PlayerForm != null && PaidWithMana(spell) ? "mana" : Player.ResourceName.ToLower();
            return $"-{TalentCostNow(spell)} {res}";
        }

        /// <summary>Builders add combo points; finishers spend them. Called after a hit lands.</summary>
        private void HandleComboPoints(Spell spell, ActionContext ctx, List<LogEntry> log)
        {
            if (!ctx.IsHit) return;
            if (spell.SpendsComboPoints && ctx.ComboPointsSpent > 0)
            {
                ComboPoints = 0;
                log.Add(new LogEntry($"     → {ctx.ComboPointsSpent} combo point{(ctx.ComboPointsSpent == 1 ? "" : "s")} spent.", LogLevel.Resource));
            }
            int gain = spell.ComboPointsGenerated ?? 0;
            if (gain > 0)
            {
                int before = ComboPoints;
                ComboPoints = Math.Min(DruidForms.MaxComboPoints, ComboPoints + gain);
                if (ComboPoints > before)
                    log.Add(new LogEntry($"     → Combo points: {ComboPoints}/{DruidForms.MaxComboPoints}.", LogLevel.Resource));
            }
        }

        /// <summary>Finisher bonus damage from the combo points about to be spent.</summary>
        private int ComboPointBonusDamage(Spell spell, ActionContext ctx)
        {
            if (!spell.SpendsComboPoints) return 0;
            ctx.ComboPointsSpent = ComboPoints;
            if ((spell.Damage ?? 0) <= 0) return 0;
            return ComboPoints * ((spell.DamagePerComboPoint ?? 0) + (int)((spell.AttackPowerPerComboPoint ?? 0f) * Player.AttackPower));
        }

        /// <summary>Rip: extra damage per round from the combo points spent.</summary>
        internal static int ComboPointBonusDot(Spell spell, ActionContext ctx)
            => ctx.ComboPointsSpent * ((spell.DotDamagePerComboPoint ?? 0) + (int)((spell.DotAttackPowerPerComboPoint ?? 0f) * ctx.Engine.Player.AttackPower));

        /// <summary>Druid Mana keeps coming back while an animal form shows Anger or Energy.</summary>
        private void RegenStoredMana(int spiritBonus, List<LogEntry> log)
        {
            if (PlayerForm == null || DruidForms.UsesManaBar(PlayerForm) || StoredMana >= _druidMaxMana) return;
            int gain = Math.Max(1, (int)Math.Round(_druidMaxMana * ManaRegenPercentPerTurn)) + spiritBonus;
            StoredMana = Math.Min(_druidMaxMana, StoredMana + gain);
            log.Add(new LogEntry($"  ✦ Stored mana: +{gain}. ({StoredMana}/{_druidMaxMana})", LogLevel.Resource));
        }

        /// <summary>Cat Form is quicker on its feet.</summary>
        private float FormSpeedMultiplier() => PlayerForm == DruidForms.Cat ? DruidForms.CatSpeedMultiplier : 1f;

        /// <summary>When the fight ends the Druid turns back, so the hero's stats are saved unchanged.</summary>
        public void EndForms()
        {
            if (PlayerForm == null || Player == null) return;
            if (PlayerForm != DruidForms.Caster) LeaveForm(PlayerForm);
            PlayerForm = DruidForms.Caster;
            ComboPoints = 0;
        }

        /// <summary>Thorns: an enemy that hits you in melee takes Nature damage back.</summary>
        private void ApplyThorns(List<LogEntry> log)
        {
            if (Enemy.Style != AttackStyle.Melee) return;
            int thorns = PlayerEffects.Where(e => e.TurnsLeft > 0).Sum(e => e.ThornsDamage);
            if (thorns <= 0 || EnemyCurrentHP <= 0) return;
            thorns = ApplyEnemyResistance(thorns, SpellSchool.Nature, log, "Thorns");
            if (thorns <= 0) return;
            EnemyCurrentHP = Math.Max(0, EnemyCurrentHP - thorns);
            log.Add(new LogEntry($"     → Thorns prick {Enemy.Name} for {thorns} damage.", LogLevel.Damage));
            OnDamaged(toPlayer: false, thorns, log);
        }

        /// <summary>Abolish Poison and friends: strip damage over time of one kind from yourself.</summary>
        private void CleanseOwnDots(Spell spell, List<LogEntry> log)
        {
            if (string.IsNullOrEmpty(spell.CleansesDotKind)) return;
            if (!Enum.TryParse<DotKind>(spell.CleansesDotKind, true, out var kind)) return;
            var removed = PlayerEffects.Where(e => e.Type == "dot" && e.DotKind == kind).ToList();
            foreach (var fx in removed) PlayerEffects.Remove(fx);
            log.Add(removed.Count > 0
                ? new LogEntry($"     → You are cleansed of {string.Join(", ", removed.Select(r => r.Name))}.", LogLevel.Heal)
                : new LogEntry($"     → No {kind.ToString().ToLower()} effects to remove.", LogLevel.Dim));
        }
    }
}

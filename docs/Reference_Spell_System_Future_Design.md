# Spell System Future Design (Data-Driven)

This note captures planned architecture for advanced spell variety without implementing all edge cases yet.

## Goals
- Support many unique spell effects without hardcoding each spell in combat logic.
- Allow conditional spell usage (example: Execute only when target HP < 35%).
- Track buffs/debuffs with explicit stat targets and stacking rules.
- Keep current gameplay stable while introducing future-safe data structures.

## Proposed Data Model
Each spell can include:
- `effects[]`: one or more effect descriptors.
- `conditions[]`: one or more cast requirements.

### Effect descriptor
- `effectType` (e.g., `StatBuff`, `StatDebuff`, `ResourceRestore`, `ExecuteBonus`)
- `target` (`Caster` or `Target`)
- `stat` (`AttackPower`, `SpellPower`, `Speed`, `Armor`, `Mana`, `HpMax`, etc.)
- `magnitude`
- `magnitudeType` (`Flat` or `Percent`)
- `durationTurns`
- `stackingRule` (`Refresh`, `Additive`, `NonStacking`)

### Condition descriptor
- `conditionType` (e.g., `TargetHpBelowPercent`, `CasterManaAtLeast`, `HasStatus`, `NotOnCooldown`)
- `value`
- optional `description`

## Runtime Pipeline (future)
1. Build candidate action list.
2. Evaluate `conditions[]` for each spell.
3. Disable/gray-out spells that fail conditions, with tooltip reason.
4. On cast, enqueue/apply `effects[]` through a centralized effect engine.
5. Tick active effects at turn boundaries and remove on expiration.

## Why this approach
- Keeps spell authoring in JSON (content-friendly).
- Avoids exploding `if/else` logic in combat code.
- Makes balancing easier by editing numbers rather than changing code.

## Immediate partial alignment already added
- `Spell` now has optional `Effects` and `Conditions` fields.
- Sample data:
  - `Battle Shout` includes an `AttackPower +20% for 3 turns` effect.
  - `Execute` includes `TargetHpBelowPercent = 35` condition.

> Note: current combat still uses legacy fields; these new data-driven fields are present for planned integration.

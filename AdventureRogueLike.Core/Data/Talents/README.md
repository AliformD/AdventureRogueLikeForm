# Talent trees

One file per class. Each has 3 trees, each tree has 7 rows (design/talents.md in the project files).

- Row N opens when 5 x (N - 1) points are spent in that same tree. Row 7 (the capstone) needs 30.
- `requires`: another talent in the tree that must be at max rank first.
- `relic: true`: locked until the run has beaten a world boss.
- `effects`: what the talent does. `value` can be a number, `"r*N"` (N per rank) or a list (one number per rank).
  `minRank` makes an effect start at that rank.
- Effect types: `Stat`, `Chance`, `Damage`, `Healing`, `CritDamage`, `Cost`, `SpellMod`, `Proc`, `Rule`,
  `QteBonus`, `GrantSpell`, and `Custom` (needs one-off code). The game shows a talent as
  "Not in the game yet" until every one of its effects works (see `TalentEffects.SupportedTypes`).

Saves keep only `{ talent id: rank }`. Old saves (before the trees) get their points refunded;
`talents_legacy.json` is only used to take the old talents' stat bonuses back out.

# Save/Load Architecture Plan (Modular + Future-Proof)

## 1) Findings from current codebase

### Existing state objects
- `GameRun` already centralizes run-level progress (`Player`, biomes, kill counters, boss progress), so it should be the root of save-state capture for an active run.
- `Character` contains most progression + combat stats + inventory references and is currently the single largest state holder.
- `CombatEngine` owns transient mid-combat state (turn count, cooldowns, active effects, enemy current HP/resource).

### Existing data-driven systems that help us
- Spells are loaded from `Data/spells.json` into `Spell` objects.
- Gear is data-driven and includes deterministic `ItemId` encoding/decoding via `LootGenerator.BuildItemId(...)` and `LootGenerator.DecodeItemId(...)`.
- Biomes and run progression are already represented as explicit fields in `GameRun`.

### Current gaps for a robust save system
- No dedicated save service exists yet (no unified serializer/deserializer for run/profile state).
- Inventory is `List<object>` and currently bag UI filters mostly to `GearItem`, which makes polymorphic save/load fragile unless normalized DTOs are introduced.
- Spell unlock is level-gated (`UnlockLevel`) but there is no persisted purchase ownership flag yet for the upcoming “unlock by price” model.
- No explicit model yet for item stacks (quantity, max stack, stackability metadata).
- No schema versioning/migration pipeline yet.

---

## 2) Recommended save format

## Use JSON files with explicit schema versioning
- Format: JSON (`.arlsave.json`) for readability, tooling, debugability.
- Root metadata:
  - `saveVersion` (int)
  - `createdUtc`, `updatedUtc`
  - `gameBuild` (optional string)
  - `contentVersion` (optional for balancing/data updates)

Why JSON now:
- Your project already uses JSON loading patterns.
- Fast to iterate while systems are evolving.
- Easy migration support by version number.

(If file size/perf later becomes a concern, keep the same DTOs and switch storage backend to compressed JSON or binary while preserving schema semantics.)

---

## 3) Separate profile-state from run-state

To stay modular, split saves into two roots that can be combined in one file:

- `ProfileStateDto` (persistent account progress)
  - unlocked classes
  - spell purchase ownership
  - currencies if meta-level exists
  - settings (future)

- `RunStateDto` (current run snapshot)
  - current `GameRun`
  - player stats
  - biome progress
  - inventory/equipment
  - optional `CombatSnapshotDto` if saving mid-combat

This split prevents future features from forcing invasive save rewrites.

---

## 4) Proposed DTO schema (high-level)

```json
{
  "saveVersion": 1,
  "profile": {
    "unlockedClasses": ["Monk", "Warrior", "Mage"],
    "spellOwnership": {
      "Monk:Holy Smite": { "purchased": true, "purchasedUtc": "..." },
      "Monk:Rising Sun Kick": { "purchased": false }
    }
  },
  "run": {
    "runActive": true,
    "currentBiomeIndex": 1,
    "activeBiomeIds": ["Forest", "Tundra", "Cavern"],
    "killCounter": 2,
    "totalKills": 18,
    "worldBossesDefeated": 1,
    "finalBossDefeated": false,
    "player": { ... },
    "inventory": { ... },
    "equipment": { ... },
    "combat": { ...optional... }
  }
}
```

### Player snapshot should include
- identity/class/level/xp/xpToNext
- gold/silver/copper
- all core combat stats currently stored on `Character`
- status flags where meaningful
- currently equipped spell references (stable IDs, not object pointers)

### Spell ownership model (upcoming requirement)
For each spell use stable key (prefer `SpellId`; temporary fallback `"Class:SpellName"`):
- `isAvailableByLevel` can remain computed from `UnlockLevel`
- new persisted field: `isPurchased`
- optional future fields: `purchaseCostPaid`, `purchasedUtc`

Load rule:
- Spell appears in usable/unlocked set only when:
  - `player.Level >= spell.UnlockLevel` AND
  - `spellOwnership[spellKey].isPurchased == true`

### Inventory + stack model
Represent each slot as an `ItemStackDto`:
- `slotIndex`
- `itemId` (deterministic ID)
- `itemType` (`Gear`, `Consumable`, etc.)
- `quantity`
- `maxStack`
- `isStackable`
- `instanceData` (optional for durability/roll variance in future)

For gear/equipment:
- Save equipped slot map (`Head`, `Chest`, `Weapon`, etc.) -> `itemId`.
- Rehydrate using decoders/loaders from ID rather than hardcoded constructors.

### Mid-combat snapshot (optional block)
If save happens in combat, include:
- enemy identity + current HP/resource
- turn count
- `PlayerGoesFirst`
- spell cooldown array
- active effects on player/enemy

If not in combat, set `combat: null`.

---

## 5) Implementation architecture (modular)

Create a save module with clear boundaries:

- `ISaveRepository`
  - `Task SaveAsync(SaveFileDto dto, string path)`
  - `Task<SaveFileDto> LoadAsync(string path)`

- `IGameStateSerializer` (if you want serializer backend abstraction)
  - JSON implementation first

- `ISaveMigrator`
  - `SaveFileDto MigrateToLatest(JObject raw)`

- `IStateAdapter<TDomain, TDto>` pattern
  - `Character <-> CharacterDto`
  - `GameRun <-> RunStateDto`
  - `CombatEngine <-> CombatSnapshotDto`

- `ItemRegistry` / `SpellRegistry`
  - Resolve runtime objects from stable IDs
  - Avoid hardcoded switch blocks in load code

This keeps future content additions mostly confined to new adapters/DTO fields.

---

## 6) Backward compatibility strategy

- Every save has `saveVersion`.
- Introduce migration steps:
  - `v1 -> v2`, `v2 -> v3`, etc.
- Never delete old readers abruptly; migrate into latest in-memory DTO then hydrate domain objects.
- New optional fields should have safe defaults.

---

## 7) Determinism and seeded systems

Your seeded RNG reference doc already calls out save/load requirements for deterministic replay:
- run seed
- step index
- player state by stable item IDs
- combat turn/entity state if saving mid-combat

Include these fields from day one if deterministic replay/forking matters for your roadmap.

---

## 8) Concrete next-step plan (phased)

1. **Add stable IDs where missing**
   - Add `SpellId` to `Spell` data (or enforce canonical key generation).
   - Introduce `ItemStack` domain model for inventory slots.

2. **Introduce DTO layer (no gameplay behavior)**
   - `SaveFileDto`, `ProfileStateDto`, `RunStateDto`, `CharacterDto`, `ItemStackDto`, `CombatSnapshotDto`.

3. **Build adapters**
   - Domain -> DTO and DTO -> Domain for player/run/inventory/combat.

4. **Implement JSON repository + versioning**
   - Save to disk; load and migrate.

5. **Wire spell purchase logic**
   - Add `SpellOwnership` map to profile state.
   - Update spellbook/combat loadout filters to require purchased + level-eligible.

6. **Add validation tests**
   - Round-trip save/load retains critical values.
   - Stack quantities preserved (e.g., potion 17/20).
   - Equipped gear + item IDs survive reload.
   - Mid-combat save restores cooldowns/effects/turn state.

---

## 9) Minimal field checklist (do not miss)

- Run metadata: version, timestamps, optional build/content version
- Player progression: level, xp, xpToNext, class
- Currencies: gold/silver/copper
- Combat stats: HP/mana + primary/secondary combat attributes
- World progression: active biome IDs, current biome index, kill counters, bosses defeated
- Spell state:
  - known spell IDs by class
  - equipped spell IDs
  - purchase flags
- Inventory/equipment:
  - slot index
  - itemId
  - stack quantity/max stack/stackable
  - equipped slot mapping
- Mid-combat (when applicable): enemy snapshot, turn, cooldowns, effects
- Determinism (if used): run seed + step index


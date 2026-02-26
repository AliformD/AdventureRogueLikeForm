Absolutely 👍
Below is **one single, clean, copy-pasteable Markdown block**. You can paste this directly into a new file and commit it as-is.

I recommend the filename:

```
docs/REFERENCE_Seeded_Event_Key_RNG.md
```

---

```md
# REFERENCE: Seeded, Replayable Randomness (Event-Key RNG)
> **AUTHORITATIVE DESIGN REFERENCE — DO NOT MODIFY**
>
> This document defines the required design and constraints for all seeded,
> deterministic randomness in the project.
>
> Other design documents and implementations MUST conform to this document.
> If changes are needed, create a new versioned reference document instead
> of editing this one.

---

## Purpose

Define a **stable, replayable, seed-driven randomness system** so that:

- Same **RunSeed** + same player decisions ⇒ identical outcomes
- Two players can attempt the same run fairly
- Runs can be replayed or forked deterministically
- Adding new features later does **not** break or reshuffle existing randomness

This system is required for:
- Combat
- Encounters
- Enemy generation
- Loot
- Status effects
- Biomes / world flow
- Save / Load determinism

The game uses **turn-based, Pokémon-style combat**.

---

## Core Principle (Non-Negotiable)

❌ **Do NOT use sequential RNG calls** (e.g., `Random.Next()`).

✅ **ALL randomness must be derived from an EventKey.**

Randomness must be:
- Deterministic
- Order-independent
- Stable across versions

---

## RunSeed

Each run has exactly **one master seed**.

- `RunSeed` may be an `int` or `string`
- String seeds must be normalized (trimmed, lower-cased)
- Seeds must be hashed to a stable 64-bit value internally

**RunSeed MUST be saved** and exposed for run sharing.

---

## EventKey

An **EventKey** is a string that uniquely identifies **one random decision**.

### Examples

- `Adventure:Step:17:EncounterRoll`
- `Encounter:Step:17:Enemy:TypePick`
- `Combat:T12:APlayer:TEnemy1:Act0:HitRoll`

### EventKey Rules

- Must be deterministic from game state + player decisions
- Must include enough context to avoid collisions
- Must NOT include memory addresses or runtime object references
- Must be human-readable for debugging

---

## RNG API (Required)

A single centralized RNG helper/service must exist.

### Required Methods

```

Roll01(eventKey) -> double        // [0, 1)
RollInt(eventKey, min, max) -> int
RollPick(eventKey, weightedList) -> T

```

### Optional (Strongly Recommended)

```

RollBool(eventKey, probability01) -> bool
RollGuid(eventKey) -> ulong or string
RollShuffle(eventKey, list) -> list

```

---

## Deterministic Hashing Strategy

### Required Approach

- Combine: `RunSeed + "|" + EventKey`
- Hash using a cryptographic hash (e.g., SHA-256)
- Convert hash output to deterministic numeric values

### Output Rules

- First 8 bytes → `ulong`
- `ulong / 2^64` → `[0,1)` double
- Int ranges derived safely (modulo acceptable for gameplay use)

Performance is sufficient for turn-based gameplay.

---

## Standard EventKey Format

```

<System>:<Scope>:<PrimaryIndex>:<SecondaryIndex>:...:<RollName>

```

### Guidelines

- System first: `Adventure`, `Encounter`, `Combat`, `Loot`, `Status`, `World`
- Use stable indexes:
  - AdventureStepIndex
  - CombatTurnNumber
  - ActionIndex
- Use stable IDs:
  - EnemyTypeId
  - EnemyInstanceId
  - ItemId
  - SpellId
- Roll name always last

---

## Adventure & Encounter Flow

### AdventureStepIndex

A monotonically increasing index that advances when the player progresses
the adventure state (travel, node, room, etc.).

**Must be saved.**

---

### Encounter Check

```

Adventure:Step:{stepIndex}:EncounterRoll

```

Logic:

```

Roll01(key) < EncounterChance(stepParams)

```

---

## Enemy Generation

### Enemy Type Selection

```

Encounter:Step:{stepIndex}:Enemy:TypePick

```

Weighted by:
- Biome
- Difficulty
- Player progression

---

### Enemy Stat Variance

```

Encounter:Step:{stepIndex}:Enemy:{enemyTypeId}:StatRoll:{statName}

```

Examples:
- HPVariance
- DamageVariance

---

### Enemy Instance ID

```

Encounter:Step:{stepIndex}:EnemyInstanceId

```

Used for:
- Loot
- Status tracking
- Multi-enemy encounters

---

## Combat Randomness (Turn-Based)

### Required Context for Every Combat Roll

- CombatTurnNumber
- AttackerId
- TargetId
- ActionIndex
- Optional: SpellId / EffectId

---

### Hit / Miss

```

Combat:T:A:T:Act:HitRoll

```

---

### Crit

```

Combat:T:A:T:Act:CritRoll

```

---

### Damage Variance

```

Combat:T:A:T:Act:DmgRoll

```

---

## Status Effects (Variable Duration)

### Example: Stun Duration

```

Status:T:Src:Tgt:Act:StunDurationRoll

```

Mapping:

```

duration = minTurns + Roll01(key) * (maxTurns - minTurns)

```

For integer turns:

```

RollInt(key, minTurns, maxTurns)

```

If stacking:

```

...:Stack:StunDurationRoll

```

---

## Loot System

### Loot from Enemy Death

```

Loot:EnemyDeath:Step:EnemyInst:Drop:ItemPick

```

Additional rolls:
- RarityRoll
- AffixRolls

---

### Loot from Chests / Nodes

```

Loot:Chest:Step:Chest:Drop:ItemPick

```

---

## Biomes / World Flow

### Start Biome

```

World:Start:SpawnBiomePick

```

### Step-Based Biome

```

World:Step:{stepIndex}:BiomePick

```

### Region-Based

```

World:Region:{regionId}:BiomePick

```

---

## Save / Load Requirements

Minimum required for deterministic replay:

- RunSeed
- AdventureStepIndex
- Player state (stats, inventory by ItemId)
- Combat state if mid-combat:
  - CombatTurnNumber
  - Entities + statuses

Optional (for exact replay & forking):
- Player decision log

---

## Forking Runs

### Pattern A — Decision Fork

- Same RunSeed
- Change a decision at turn N
- Randomness remains identical, outcomes diverge

### Pattern B — Seed Fork

```

ForkSeed = Hash(RunSeed + "|Fork|Turn12|ChoiceB")

```

Creates a new run derived from the original.

---

## Hard Rules Summary

- ❌ Never use `new Random()` in gameplay logic
- ❌ Never depend on RNG call order
- ✅ Every random decision must have an EventKey
- ✅ Stable IDs only (no object references)
- ✅ This document is the source of truth

---

## Versioning

If this system must change:
- Create a **new reference document**
- Version it explicitly
- Do NOT modify this file in place

Example:

```

REFERENCE_Seeded_Event_Key_RNG_v2.md

```

---
```

---



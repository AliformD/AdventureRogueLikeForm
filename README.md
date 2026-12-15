# Project Overview

This is a turn-based, Pokémon-style game prototype focused on:
- deterministic systems
- replayability
- seeded runs
- clean save/load architecture
- long-term maintainability
- Rogue-Like Gameplay

The project is actively evolving and uses AI-assisted development.
Because of this, certain design constraints are **explicitly enforced**
to prevent scope drift and architectural breakage.

---

## Core Design Philosophy

- Turn-based systems over real-time systems
- Deterministic randomness over ad-hoc RNG
- Data-driven design (IDs, tables, configs)
- Replayable and shareable seeded runs
- Save files store data, not live objects

If a feature conflicts with these goals, the feature should be redesigned
instead of weakening the core systems.

---

## Important: Reference Documents

This repository contains **authoritative reference documents** that define
non-negotiable rules for the project.

Before making changes or adding systems, read them. 

---

## How the code is split (Godot move, Dec 2026)

| Folder | What it is |
|---|---|
| `AdventureRogueLike.Core/` | The rules code (`Logic/`) and game data (`Data/`: JSON files and audio). Draws nothing, uses nothing Windows-only. Both games use it. |
| `AdventureRogueLikeForm/` | The old WinForms game (screens in `User interface/`, Windows-only bits like NAudio in `Platform/`). Kept working until the Godot game has every feature. |
| `AdventureRogueLikeForm.Tests/` | xUnit tests and the fight simulator. They only use Core, so `dotnet test` runs on any computer. |
| `godot/` | The new Godot 4 (C#) game (from Phase 2 on). |

Settings and save files go through `GamePaths` (Core). The WinForms game keeps them next to the .exe like before.

Check a change did not move any numbers: run the seeded simulator before and after and compare the tables.

```
RUN_SIMULATOR=1 SIM_SEED=qa1 SIM_FIGHTS=300 SIM_LEVELS=1,3,5,10,20,40 dotnet test AdventureRogueLikeForm.Tests --filter "FullyQualifiedName~Simulator_FullRun"
```

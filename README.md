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

# Spell effects

Right now every spell shows the effect of its kind of damage, drawn in code (`scripts/Combat/SpellFx.cs`):
fire, frost, water, nature, poison, lightning, shadow, curse, holy, arcane, and for physical hits slashes,
claws, blunt shock rings, arrows and bleeds, plus a heal glow.

## Swapping in real effects (no code needed)

Make a Godot scene whose root is a `Node2D` (particles, an AnimatedSprite2D, anything) that plays once and then
frees itself (`QueueFree`). Save it here:

- `<spell-name>.tscn` for one spell, lower case with dashes: `fireball.tscn`, `shadow-bolt.tscn`.
- `school-<kind>.tscn` for every spell of a kind: `school-fire.tscn`, `school-holy.tscn`, `school-heal.tscn`
  (kinds: fire, frost, water, nature, poison, lightning, shadow, curse, holy, arcane, sword, dagger, blunt,
  axe, arrow, unarmed, claw, bleed, generic, heal).

The fight screen places the scene on the target. A spell's own scene wins over its kind's, and either wins
over the drawn effect.

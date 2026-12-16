# Item icons

One picture per **icon name**. `AdventureRogueLike.Core/Data/items.json` says which icon each potion, material,
gear slot + armor type and weapon type uses (for example `chest-leather`, `weapon-bow`, `potion-health`, `mat-scrap`).

These are **white silhouettes**. The game colours them (armor type: Cloth violet, Leather brown, Mail steel,
Plate silver; potions red or blue) and draws the rarity frame and the C/L/M/P armor badge around them,
so one picture works for every rarity.

## How to swap in real art

Put a finished, coloured picture in `Art/` with the same name (`Art/chest-leather.png`). The game uses it as it is
(no tint) instead of the silhouette, still with the rarity frame. Square, at least 128 x 128, transparent background.
Nothing else needs to change.

## New items

1. Add the item to `items.json` with a new `icon` name.
2. Add a line for it in `PICKS` in `tools/make_item_icons.py` (or draw `Art/<name>.png` yourself).
3. Run the script (instructions at its top). Missing pictures show a plain bag icon, and a test lists them.

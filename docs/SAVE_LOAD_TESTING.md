# Save/Load Manual Test Checklist

Use this checklist to verify the in-game save/load flow is working.

## Save File Location
- Save file path: `AdventureRogueLikeForm/bin/.../Saves/savegame.arlsave.json`
- Exact path is also shown in the UI after saving.

## 1) Basic Save + Load Loop
1. Start the game and begin a new run.
2. Play at least one encounter so values change (HP, gold, kills, inventory, etc.).
3. From Main Menu click **💾 Save Run**.
4. Close the game completely.
5. Reopen the game.
6. Click **📂 Load Run** (or let auto-load resume the run if available).

Expected:
- You return to the same run.
- Main menu shows prior biome/progression values.

## 2) Player Progression Persistence
1. Gain XP/level.
2. Save.
3. Reload.

Expected:
- Level, XP, HP, mana, and gold values match pre-save values.

## 3) Gear/Inventory Persistence
1. Acquire one or more gear items.
2. Equip at least one piece.
3. Save and reload.

Expected:
- Bag gear and equipped gear are restored.
- Item identity remains stable by `ItemId`.

## 4) Spell Loadout Persistence
1. Configure a custom spell loadout.
2. Save and reload.

Expected:
- Equipped spell list/order restores.

## 5) Negative/Edge Checks
- Try **📂 Load Run** before any save exists.
  - Expected: app shows an informational message (no crash).
- Corrupt the save JSON manually and attempt load.
  - Expected: app shows a load error dialog (no crash).

## Notes
- Current implementation persists gear entries via `ItemId` and spell loadout via stable spell key.
- Consumable stack persistence can be added by extending `ItemStackDto` handling for non-gear inventory entries.

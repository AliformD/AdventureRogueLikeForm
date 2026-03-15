# Save/Load Manual Test Checklist

Use this checklist to verify the in-game save/load flow is working.

## New launch flow (Title Menu)
On startup you should now see a title menu with:
- **Play**
- **Load Save**
- **Settings**
- **Exit**

## Save Slots
- The game supports **3 save slots**.
- Save files are stored under:
  - `.../Saves/save_slot_1.arlsave.json`
  - `.../Saves/save_slot_2.arlsave.json`
  - `.../Saves/save_slot_3.arlsave.json`

## 1) First launch / no saves
1. Ensure `Saves/` is empty.
2. Launch game.
3. Click **Load Save**.

Expected:
- App informs you there are no save files and prompts to start with Play.

## 2) Create a new run and save it
1. Click **Play**.
2. Choose class and start run.
3. Play at least one encounter so values change.
4. On run main menu click **💾 Save Run**.

Expected:
- Save confirmation indicates the active slot.
- Corresponding slot file is created in `Saves/`.

## 3) Load specific slot
1. Return to title menu (relaunch app or finish run and return).
2. Click **Load Save**.
3. Verify each slot button shows occupied timestamp vs empty.
4. Click an occupied slot.

Expected:
- Run loads from the selected slot.
- Biome/progression/player values match saved state.

## 4) Character variable persistence sweep
After save + load, verify at minimum:
- Level, XP, XPToNextLevel
- Gold/Silver/Copper
- HP/Mana/current combat stats
- Inventory/equipped gear
- Equipped spell loadout
- **Talent points (`TalenPoints`)**

## 5) Edge cases
- Click an empty slot in load screen:
  - Expected: informational message; no crash.
- Corrupt one save JSON and load that slot:
  - Expected: load error dialog; app continues running.

## Notes
- Current item persistence remains gear-first via deterministic `ItemId` decode.
- Stackable consumables can be added by extending `ItemStackDto` handling for non-gear item types.

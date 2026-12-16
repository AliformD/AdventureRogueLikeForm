# Adventure Rogue-Like: Godot edition

This folder is the new version of the game, made with the **Godot 4.8** game engine and **C#**.
All the game rules (combat, spells, enemies, loot, the map, saves) come from the shared
`AdventureRogueLike.Core` project next to this folder, so both versions of the game play the same.

## What you need (one time)

1. **Godot 4.8, ".NET" edition.** Download it from https://godotengine.org/download/windows/
   Pick the one that says **.NET** (the plain one can't run C#). It is a zip: unzip it anywhere, no installer.
2. **The .NET 10 SDK.** You probably have it already from Visual Studio. To check, open a terminal and type
   `dotnet --list-sdks`. If no line starts with `10.`, get it from https://dotnet.microsoft.com/download

## Play it

1. Open Godot (the `.exe` you unzipped, the one *without* "console" in the name).
2. Click **Import**, go to this `godot` folder, pick `project.godot`, then **Import & Edit**.
3. The first time, Godot spends a minute setting up. Then press **F5** (or the ▶ button, top right) to play.

## Keys

| Where | Keys |
|---|---|
| Anywhere | F11: full screen / window |
| Fight | 1-6 cast spells, W wait, I use an item, F flee, S round speed, Q quick-time setting, hold Space to play a round faster, click to skip a step |
| Quick-time prompts | 18 kinds turn up at random (never one you just saw), and each one says what to do on screen. **Keys:** Ring, Hold, Combo, Dodge, Quick Key, Mash, Sweep, Dial, Memory, Rhythm, Balance, Type It. **Mouse:** Weak Spot, Whack, Drag, Draw Rune, Slash, Crank. Perfect: a lot more damage or healing, or a lot less damage taken; big prompts (combo, rune, mash...) pay more than quick ones. Missing never hurts. Assist only uses one-button prompts with more time. Test one kind with `-- --test-qte=Rune` (names from `QtePrompt`, comma-separated for several). |
| After a fight | Space: continue |
| Map (Dev Mode on) | F8: walk to the boss |
| Outside fights (Dev Mode on) | F1 town, F2 camp (heals), F3 spell book, F4 or F5 character & bag |

**Check the bag and item icons:** start Godot with `-- --test-hero=Rogue` to open Character & Bag with sample gear of
every rarity and armor type.

**Test a fight quickly:** start Godot with `-- --test-fight=Mage:Yeti` (class, then creature) to jump straight into
a fight against that creature. It uses no save slot.

## What's in this build (Phase 5)

New game in a save slot, Create Hero (with seed box), Town, the branching map, fights (fast rounds, speed setting,
quick-time ring), the victory sheet, camp, bosses, the run end screen, saving and loading, and every town screen:
Shop, Spell Book, Talents, Craft, Character & Bag (one screen: stats, gear on your hero, backpack icons) and Settings. Dev Mode F-keys work outside fights.
Old WinForms saves: on Load Game, press **Import old save...** on a slot and pick the old game's
`Saves\saveslot1.arlsave.json` (in the old game's folder). Errors the game doesn't handle are written to
`crash_log.txt` in the user folder below.

## Make a Windows .exe

Run `tools/export_godot_windows.sh` (needs Godot 4.8 .NET and its export templates). It makes
`build/windows/`. Zip that whole folder to share it: the .exe needs the .pck and the `data_...` folder next to it.

Saves for this version live in Godot's user folder
(`%APPDATA%\Godot\app_userdata\Adventure Rogue-Like\Saves` on Windows), separate from the old game's saves.

## How the code is laid out

| Path | What it is |
|---|---|
| `Main.tscn`, `scripts/Main.cs` | The root node: finds the data files, holds the game session, swaps screens. |
| `scripts/Screens/` | One file per screen (start, save slots, create hero, town, map, fight, victory, camp, boss, run end). |
| `scripts/Combat/Qte/` | The quick-time prompts: `QteHost` (the layer they draw on), `QteGame` (the base class) and one small file per kind. To add a kind: add its name to `QtePrompt` and a line to `QteCatalog.All` (Core, `Logic/QteCatalog.cs`), write a class here (copy `QuickKeyGame.cs`), and add one line to `QteGames.Create`. |
| `scripts/Ui/` | The look (colours, fonts, beveled buttons), the animated health bars. |
| `assets/` | Fonts, icons and the stone texture, copied from the WinForms game. |
| `../AdventureRogueLike.Core/Logic/Session/GameSession.cs` | The game flow (slots, map, fights, rewards) that the screens call. |

Screens are built in C# code rather than in the Godot editor, so they are easy to read and change in one place.

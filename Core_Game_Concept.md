# Core Game Concept

> This Markdown version mirrors `Core_Game_Concept.txt` to preserve all original goals and notes.

## Core Game Concept


- The game combines:

- Pokémon-style turn-based combat

- Each turn has two phases (first actor, second actor)

- World of Warcraft–style systems

- Classes

- Spells

- Crowd control

- Leveling and talent trees

- The overall structure is roguelike:

- Runs are temporary

- Progression unlocks permanent content (classes, items, talents)

- Death is permanent for the run

## Game Start & Class Selection


- On first load, the player selects a class

- Classes are locked for the entire run

- Some classes are locked and unlock over time

- Class selection rules

- There is a base pool of classes (example: 4)

- At the start of a run:

- The game randomly presents 2 classes from the unlocked pool

- The player chooses 1

- Once selected:

- You cannot change classes until the run ends (death or victory)

- This adds replayability and roguelike randomness.

## Core Gameplay Loop


- After selecting a class, the player repeatedly returns to a main menu until the run ends.

- The main loop looks like:

- Choose an option from the main menu

- Resolve the outcome (combat, loot, NPC, etc.)

- Return to the main menu

- Repeat until death or final boss victory
- Game generates three random biomes. Biomes will affect the weight of the enemy generation and biome based world boss. Player defeats three world bosses and then the final boss of the run.

## Main Menu Options (Initial)

### 1) Rest (Always Available)


- Rest is the management and progression hub.

- While resting, the player can:

- Spend talent points earned from leveling

- View the talent tree

- Adjust spell loadout

- Read spells (acts like a spellbook)
- View inventory
- Craft gear/items based on items in inventory
- View the "Shop"
- The shop Will have random items From a table of items available for purchase using gold. Players can also sell items. To the shop. To clear up inventory.
- The option to rest is not available unless the player has defeated three enemies. After defeating three enemies, the counter resets. Allowing the player to rest again. Players will also heal. 10% of their maximum HP when they rest.

### Spell System


- Each class has many spells

- You may only equip 6 spells for combat

- Spells can only be changed while resting

- Players start with 4 spells

- Additional spells are unlocked as the character levels up, similar to pokemon. SPells need to have an attribute that tells the game when they get "unlocked"




### 2) Adventure (Primary Gameplay Option)


- Choosing Adventure triggers a random outcome, similar to Pokémon grass encounters.

- Possible outcomes (weighted):

- High chance: Combat encounter

- Low chance:

- Loot

- Gear

- Experience

- Random NPC interaction

- Combat encounters

- A random enemy is generated(The level and strength of the enemy is randomized within parameters And there is a small chance to spawn an elite Or a legendary mob That is extra difficult and has a separate, more lucrative loot table)

- Enemy generation already exists in code( not complete yet):

- Enemy level generated Within parameters based on the player level.

- Prefixes/modifiers that change behavior or stats

- Combat plays out using the Pokémon-style turn + phase system

- Outcomes

- If the player dies:

- The run ends permanently

- If the player wins:

- Enemy drops loot/experience

- Player returns to the main menu
- All Adventure outcomes eventually return the player to the main menu.

### 3) Boss Battle

- After selecting Boss Battle from the menu. The player will be prompted a screen which will show them. What level they should be before the next boss battle starts. If the player does not meet their requirement. Then the game will send the player back to the main menu to grind more in adventure.
- If the player does meet the level requirement to fight the boss. The boss encounter will be triggered. The bosses will be based on the Biome they are. In. These have not been implemented yet, but there's going to be a forest Biome, a tundra Biome. An island by. A volcano. Desert. Mountain. Underwater cave. Etcetera. There's going to be many. And each Biome will have like. Somewhere between two to four bosses. And only one of them will show up to. Keep it random. These bosses will be scripted. And predetermined with their move set and stats. If the player defeats. The Biome World boss. The player is now transported to another. Biome. Randomly. And will again repeat the same journey. Until they are strong enough to beat. The second boss. All of these bosses will have different stats and difficulty. Based on whether they are the first, second or third world boss. Their order could be. Either one. So like let's say we have in the snow Biome. Yeti boss. That Yeti boss could appear first. Or it could be the second Biome or the third Biome. And so its strength will vary. But we will have pre created three versions of that boss. With different loot tables also. According to Strength. After the 3rd. Biome World boss. The boss battle selection from the main menu will show the level requirement needed. For the final end game, boss. There will always be one end game boss. With a dedicated loot table. Defeating that boss with a character will unlock a different class. Most likely achievements and other things.

## Gear and Crafting

- This will be simplified. And justice require that the. Materials are present in the player's inventory. But players will be able to craft gear. Or items as long as they meet the recipe requirement. There will be various items in the game such as like consumables like potions or food. There will be items that are just one time. Use and. Boost a  stat. For. A predetermined amount of battles. The gear in the game will be more like World of Warcraft, where. Each player has. A helm, a chest? Pants. A back gloves. Boots. A belt. ETC. The gear will have. A. Primary stat and a secondary stat. And sometimes a bonus if it's a part of a set. Gear will also have level requirements. And will have a quality  and material. For example, some gear will be made out of cloth, some leather, some mail. Plate. And then for the quality you'll have either. Common, uncommon. Rare. Epic. Or legendary. (Long term. Goal for the game would be to make it so that once you've defeated the game with a specific class, we'll just say Hunter. The next time you clear the final boss with the Hunter. You will unlock. One piece of legendary gear. And there will be a. Tier set of gear That can only be acquired from the final boss. And it drops. After a random percent chance. Of beating the boss. So this adds to replayability and let's players that like a particular class chase a particular end Game Gear set. To wear on their character And unlock an endless combat mode. Where they try to get a high score, But for now we wont worry about this part)

## Weapons

- Weapons will be specific to each class. Hunters will use bows. Rogues will use daggers. Mages use stabs. Warriors use. swords, shamans maces, etc Just like gear items will have. A quality from uncommon to legendary. Players can find. Weapons that don't match their class from random drops and loot tables, but they will not be able to equip them. They are simply just going to be sold for gold. (Long term goal would be to implement a shared chest similar to a lot of top down action RPGS like Diablo And you can store gear and weapons for other characters if you find them in your run But this will be a very limited slot)

- (Possibly in the distant future I might implement professions. That can do unique things with different types of Items in the game . Which can help you make money or craft certain types of. Items that will help you in the progressively. Never ending run. To boost your high score. Just putting my thoughts on paper we're not focusing on this for a LONG time)

## Progression & Meta Progression


- Winning fights grants:

- Experience

- Levels

- Talent points

- Talent points are spent during Rest

- Completing runs or defeating the final boss:

- Unlocks new classes

- Unlocks items or rewards

- Expands future run options

## High-Level Intent


- Combat feels tactical and readable like Pokémon

- Systems feel deep and RPG-like like WoW

- Runs are short, replayable, and meaningful

- Permanent unlocks encourage long-term progression




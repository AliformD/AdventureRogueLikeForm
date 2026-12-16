# Enemy pictures

One picture per creature type: every Yeti shows the yeti, whatever its class (the class emblem stays on the
enemy's card). These white silhouettes are **placeholders** until the Art department's real pictures are ready.
The game tints them with the creature family's colour.

## How to swap in real art

Put a finished, coloured picture in `Art/`, named after the creature type in lower case with dashes for spaces
(`Art/yeti.png`, `Art/komodo-dragon.png`). The fight screen uses it as it is (no tint) instead of the placeholder.
Nothing else needs to change. Square, at least 512 x 512, transparent background.

Look-up order: `Art/<type>.png`, `<type>.png`, `Art/family-<family>.png`, `family-<family>.png`, then the old icon.
Bosses use `boss.png` and the final boss `finalboss.png`.

## Credits

Placeholder icons from [game-icons.net](https://game-icons.net), licensed [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/).
Changed: background removed, rendered to PNG. The `family-*.png` files are copies of the type pictures. By author:

- **Carl Olsen**: tarantula (spider-alt)
- **Caro Asercion**: boar, goblin, honey-badger (badger), hyena (hyena-head)
- **Cathelineau**: naga (medusa-head)
- **DarkZaitzev**: wraith (hooded-figure)
- **Delapouite**: basilisk (horned-reptile), bear (bear-head), boss (overlord-helm), cobra, cougar (saber-toothed-cat-head), djinn, dragon (spiked-dragon-head), eagle (eagle-head), fairy, family-humanoid (barbarian), frostfang (ice-golem), ghost (floating-ghost), golem (rock-golem), griffin (griffin-symbol), jaguar (saber-toothed-cat-head), leopard (saber-toothed-cat-head), moray-eel (eel), murloc (fish-monster), ogre, orca (dolphin), piranha, slime, tiger, unicorn, vampire (vampire-dracula), wolverine (wolverine-claws), yeti (gorilla), zombie (shambling-zombie)
- **Lorc**: alligator (croc-jaws), baboon (monkey), banshee (witch-flight), bull, chimera (hydra), construct (robot-golem), crocodile (croc-jaws), cyclops, demon (daemon-skull), dustling (tornado), emberling (flaming-claw), falcon (vulture), finalboss (dread-skull), harpy, hawk (raven), imp (imp-laugh), komodo-dragon (lizard-tongue), kraken (octopus), lich (crowned-skull), lion, minotaur, phoenix (fire-silhouette), puppet, ram, rattlesnake (snake), scarecrow, scorpion, serpent (sea-serpent), shadowbeast (evil-minion), shark (shark-jaws), shroomkin (spotted-mushroom), specter (spectre), werewolf, wolf (direwolf), wyvern
- **Skoll**: skeleton, tasmanian-devil (fangs), troll

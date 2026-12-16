"""Makes the item icon pictures in godot/assets/Items/ from game-icons.net silhouettes.

Each icon is a white shape on a clear background (128 x 128). The game tints it
(armor type colour, potion colour) and draws the rarity frame around it, so one
picture works for every rarity.

Run:  python3 tools/make_item_icons.py <path to icons.json> godot/assets/Items
Get icons.json from the npm package @iconify-json/game-icons
(npm pack @iconify-json/game-icons, then unzip; it is package/icons.json).
Needs rsvg-convert (apt-get install librsvg2-bin).

To change a picture: change its line in PICKS and run the script again.
To use real painted art instead: put godot/assets/Items/Art/<key>.png there (see README.md).
Icons: game-icons.net, CC BY 3.0 (see godot/CREDITS.md).
"""
import json, os, subprocess, sys

# icon key (used in Data/items.json) -> game-icons.net icon name
PICKS = {
    # Armor: one shape per slot and armor type, so cloth, leather, mail and plate look different.
    "helm-cloth": "pointy-hat", "helm-leather": "hood", "helm-mail": "light-helm", "helm-plate": "closed-barbute",
    "chest-cloth": "robe", "chest-leather": "leather-vest", "chest-mail": "mail-shirt", "chest-plate": "breastplate",
    "pants-cloth": "trousers", "pants-leather": "armor-cuisses", "pants-mail": "armored-pants", "pants-plate": "leg-armor",
    "gloves-cloth": "winter-gloves", "gloves-leather": "gloves", "gloves-mail": "mailed-fist", "gloves-plate": "gauntlet",
    "boots-cloth": "tabi-boot", "boots-leather": "leather-boot", "boots-mail": "steeltoe-boots", "boots-plate": "metal-boot",
    # Jewelry (no armor type)
    "ring": "ring", "neck": "gem-pendant",
    # Weapons, one per weapon type
    "weapon-staff": "wizard-staff", "weapon-bow": "bow-arrow", "weapon-gun": "musket",
    "weapon-dagger": "plain-dagger", "weapon-mace": "flanged-mace", "weapon-axe": "battle-axe",
    "weapon-sword-shield": "checked-shield", "weapon-greatsword": "broadsword", "weapon-polearm": "halberd",
    "weapon-sword": "pointy-sword",
    # Potions
    "potion-health": "health-potion", "potion-mana": "round-bottom-flask", "potion": "standing-potion",
    # Crafting materials (some are for crafting that is coming later)
    "mat-scrap": "cog", "mat-essence": "crystal-shine", "mat-ore": "ore", "mat-bar": "metal-bar",
    "mat-hide": "animal-hide", "mat-herb": "herbs-bundle", "mat-cloth": "rolled-cloth", "mat-bone": "crossed-bones",
    "mat-fang": "fangs", "mat-feather": "feather", "mat-gem": "gems", "mat-wood": "wood-pile",
    # Screen pieces
    "doll": "person", "unknown": "swap-bag", "trash": "trash-can",
}

def main():
    icons = json.load(open(sys.argv[1]))["icons"]
    out = sys.argv[2]
    os.makedirs(out, exist_ok=True)
    for key, name in PICKS.items():
        body = icons[name]["body"].replace('fill="currentColor"', "")
        svg = f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512"><g fill="#fff">{body}</g></svg>'
        svg_path = os.path.join(out, key + ".svg")
        open(svg_path, "w").write(svg)
        size = "256" if key == "doll" else "128"
        subprocess.run(["rsvg-convert", "-w", size, "-h", size, svg_path, "-o", os.path.join(out, key + ".png")], check=True)
        os.remove(svg_path)
    print(f"Made {len(PICKS)} icons in {out}")

if __name__ == "__main__":
    main()

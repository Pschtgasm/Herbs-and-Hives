# Changelog

## 1.0.5
- The website link on Thunderstore now leads to our Discord.

## 1.0.4
- Removed the developer console commands (hh_dump, hh_fx, hh_book, hh_wax, hh_bees, hh_nests, hh_split, hh_plants), the DumpOnSpawn config option and some developer log lines.

## 1.0.3
- Mod icon with a transparent background instead of white.

## 1.0.2
- Discord link at the top of the description.

## 1.0.1
- New logo and mod icon.
- README: download link to Thunderstore.

## 1.0.0
First public release.
- 9 wild herbs, one per biome, plantable with the cultivator.
- Spice mill next to the cauldron: 3 herbs make 1 spice. 9 spices, each with its own effect.
- Seasoning: drag spices onto vanilla dishes, up to 2 per portion. 36 blends to discover, recorded in the spice book in the compendium.
- Honey glaze: 8 honey types give a small extra effect to a dish.
- 7 bee species with their own hives, honey and queens. Queens from wild nests at ruins, from Haldor after the biome boss, or by splitting a colony (Shift + E).
- Pollen, beeswax for weapon, shield and tool care, and pollination that makes nearby crops grow faster.
- English and German.

## 0.11.1
- Pollination text uses the plural ("Pollinated by Heath bees").

## 0.11.0
- Pollination: planted herbs and crops within 10 m of a hive grow faster. Honey bees +20 %, bumblebees +40 %, wild bees +60 %. Only the strongest hive counts, trees are not affected.
- The vanilla beehive pollinates like honey bees (if VanillaHiveExtras is on).
- Looking at a plant shows which bees pollinate it.
- Config: PollinationEnabled, PollinationRadius, Pollination_HoneyBee, Pollination_Bumblebee, Pollination_WildBee.
- Console command for testing: hh_plants lists growing plants with their growth time. hh_bees shows how many plants a hive pollinates.

## 0.10.0
- Split colonies: Shift + E at one of the new hives raises a new queen of the same species. 10 pollen and 5 honey of the species, 4 in-game days. With royal jelly in the inventory: 5 pollen, 3 honey, 1 royal jelly, 2 days.
- No new honey until the queen hatches. Then take her with E. Straw skeps have a 10 % chance for a second queen.
- Tearing down the hive returns the ingredients, or the queen if she has hatched.
- Config: SplitEnabled, SplitSimpleEnabled, ingredients and days for both ways, SplitTwinChance_Skep.
- Console command for testing: hh_split finishes the nearest split in 5 seconds.

## 0.9.0
- Pollen: every hive gives pollen when you harvest honey. 1 pollen per 4 honey, wild bees (nesting wall, charred log) 1 per honey. The count carries over between harvests.
- Wild nests also drop 1-3 pollen.
- Pollen has no use yet, it will be needed to split colonies.
- Config: HoneyPerPollen, HoneyPerPollen_WildBee, WildNestPollen. VanillaHiveExtras now covers beeswax and pollen.
- hh_bees also shows how much honey is left until the next pollen.

## 0.8.3
- Wild nests show their name when you look at them, from up to 12 m away.
- Wild nests are easier to find: more, bigger and golden bees around them, and the buzzing can be heard from at least 25 m.

## 0.8.2
- Wild bumblebees and wild bees no longer poison you when you hit their nest. Only honey bees (log hive, straw skep) sting.
- WildQueenChance is now 25 % by default (before: like the wild vanilla beehive, which always drops the queen). -1 still means like vanilla.
- Wild nests are a little brighter, so they are easier to see in the shade.

## 0.8.1
- hh_nests shows the direction and height of each nest and turns you towards the nearest one. New: hh_nests tp puts you right in front of it.

## 0.8.0
- Wild bee nests at abandoned buildings in every biome from the Black Forest to the Deep North: smash or shoot them for 1-3 honey of the species, 1 beeswax (honey bees only) and a chance for the queen.
- A nest looks for a free spot at a wall of the building, at most one per building. Works in new areas and at buildings that were already explored, but not near player-built pieces (30 m).
- Wild honey bees (log hive, straw skep) sting like the wild vanilla beehive. Bumblebees and wild bees do not.
- Config: WildNestChance (50 %), WildQueenChance (-1 = same as the wild vanilla beehive), WildHoneyBeesAttack.
- Console command for testing: hh_nests lists nests nearby, hh_nests go <species> travels to a building with a nest, hh_nests here places one at the nearest building.

## 0.7.5
- The new hives no longer block each other: other hives nearby do not count as obstacles, so you can place them side by side. Roofs, walls and trees still count.
- Console command for testing: hh_bees lists nearby hives with honey, free space and what is in the way.

## 0.7.4
- The new hives store 5 honey instead of 4, so a full log hive or straw skep gives 2 beeswax. The vanilla beehive keeps its 4.

## 0.7.3
- Beeswax now depends on the single harvest: 1 beeswax from 3 honey, 2 beeswax from 5 honey (before: 1 per 5 honey, so the first full hive gave none).
- Config: BeeswaxFromHoney and SecondBeeswaxFromHoney replace HoneyPerWax.

## 0.7.2
- The spice mill can be used directly (E): it opens a window with only the grinding recipes. Grinding at the cauldron still works.
- Looking at the mill now shows its name, and a hint if no cauldron is nearby.

## 0.7.1
- The spice mill has its own model and build icon: a small hand mill with carved millstones, a wooden handle and a bundle of herbs.

## 0.7.0
- Beeswax: honey bees (log hive, straw skep and the vanilla beehive) give 1 beeswax for every 5 harvested honey.
- Weapon care: drag beeswax onto a weapon, shield or tool in the inventory. Bows draw 15% faster and cheaper with 50% less wear (150 shots), crossbows reload 10% faster with 50% less wear (100 shots), melee weapons and shields wear 30% less (200 hits or blocks), tools wear 25% less (300 uses).
- The tooltip shows how long the care lasts. It can be refreshed at any time and is kept when the item is upgraded.
- Config: 6 - Bees: WeaponCare, HoneyPerWax, VanillaHiveExtras. Console command for testing: hh_wax 3 sets the care of the weapon in hand.

## 0.6.0
- Honey glaze: drag honey onto food in the inventory for a small bonus on top of the spices. One honey per portion, one glaze per food. Works with normal honey and the 7 honeys of this mod.
- 8 glaze effects, one per honey. They last as long as the meal and are shown in the tooltip, on the food icon and in the status bar.
- The honey page of the spice book shows the glaze effects.
- Config: 4 - Spices: HoneyGlaze. Console command for testing: hh_fx G1 to G8.

## 0.5.0
- Spice book in the compendium, there from the start without an item: three pages for spices (x/9), blends (x/36) and honey (x/8).
- Unknown entries show "???" with a hint (biome, or the spices you already know). Known herbs, honeys and blends from earlier versions are included.
- Message when a new herb or honey is added to the spice book.
- Config: 4 - Spices: SpiceBook. Console command for testing: hh_book shows all entries (not saved).

## 0.4.1
- Spice markers on seasoned food moved to the top left, the fork symbol of the game covered them.

## 0.4.0
- Seasoning: drag a spice onto food in the inventory (or in an open chest). One spice is used per portion, a stack is split if you do not have enough spices. Up to 2 different spices per portion.
- All 9 single effects and all 36 blends work. The effect lasts as long as the meal is in your stomach and is restored after loading. The same effect from two meals counts once.
- Unknown blends show "???" until you eat them for the first time.
- Seasoned food has small spice markers on its icon, a line in the tooltip, and never stacks with food that is seasoned differently. Active effects appear in the status bar with the remaining time.
- Works with the sort and favorites features of All in One QoL.
- Config: 4 - Spices: Seasoning, ShowSpicesOnIcon. Console command for testing: hh_fx K13 (any of E1-E9, K1-K36), hh_fx off.

## 0.3.7
- Angelica: the pale flower heads are toned down so they no longer glare in sunlight.

## 0.3.6
- All 9 herbs can be planted with the cultivator. There are no seeds: planting costs 1 herb and gives 2 to 3 herbs. They grow in every land biome, need cultivated soil and open sky, and take about as long as barley.
- New config in `3 - Herbs`: Cultivation, PlantOnlyInOwnBiome, HarvestAmount, HarvestExtraChance, GrowTime.

## 0.3.5
- Dropped herbs now show their own plant model instead of a tinted vanilla dandelion.

## 0.3.4
- Peat mound, straw skep, nesting wall and stone mound: bright areas (snow, straw, clay) are toned down so they no longer glare in sunlight.

## 0.3.3
- Fixed: wild garlic, bog myrtle, angelica and fireweed had the blue glow of the vanilla thistle, and it stayed behind after picking.

## 0.3.2
- Fixed: herb plants placed with `spawn` stayed floating 1 m above the ground. Plants now settle on the ground, rock or floor below them, including ones already floating in a world.

## 0.3.1
- Fixed: the wild herb plants were registered too late for the first world loaded after starting the game. `spawn HH_Pickable_...` did not find them and wild herbs could get lost.
- If another mod sets its own honey speed for all beehives (e.g. All in One QoL), that speed is now the base value and bumblebees and wild bees stay slower than honey bees.
- The log shows how many wild herbs are registered when a world loads.

## 0.3.0
- All 9 wild herbs have their own 3D models. The whole plant disappears when picked and grows back.
- Own icons for all herbs, spices, honey types and queens. Dropped items on the ground still use tinted vanilla models.
- Fixed: hive material would have looked like shiny metal and could have used the snow layer of the vanilla beehive as its base.
- Fixed: hive textures were exported too dark.

## 0.2.1
- Fixed: 0.2.0 crashed while loading (the bee data read the config before it existed), so the whole mod was inactive.
- Without the herbs part, the peat mound no longer needs Iceland moss.

## 0.2.0
- 7 bee hives with their own 3D models, one per biome: log hive (Black Forest), moss nest (Swamp), stone mound (Mountains), straw skep (Plains), nesting wall (Mistlands), charred log (Ashlands), peat mound (Deep North). Built with the hammer near a workbench, each needs the queen of its species. They work like the vanilla beehive (no honey under a roof).
- 7 honey types (fir, bog, mountain blossom, heather, mistbloom, fireweed, arctic willow), edible raw, slightly better the later the biome. Placeholder look: tinted vanilla honey.
- 7 queens. For now sold by Haldor once the boss of their biome is defeated (wild nests will follow). Placeholder look: tinted vanilla queen.
- Honey bees, bumblebees and wild bees make honey at different speeds. Bee swarm tinted per species.
- Config `6 - Bees`: Enabled, HoneyOnlyInOwnBiome, MaxHoney, SecondsPerHoney per bee group, QueenAtTrader, QueenPriceMultiplier.
- Models are loaded from the DLL without an asset bundle (converted with `tools/export_hives.py` in Blender).

## 0.1.1
- 9 wild herbs, one per biome: wild garlic (Meadows), juniper (Black Forest), bog myrtle (Swamp), samphire (coast), angelica (Mountains), mustard (Plains), Iceland moss (Mistlands), fireweed (Ashlands), scurvy grass (Deep North). They spawn in newly generated areas.
- 9 spices, ground from 3 herbs each at the cauldron.
- Spice mill: placed next to a cauldron, it unlocks the grinding recipes there. It does not raise the cauldron level.
- Placeholder looks: tinted vanilla plants, items and icons (own models will follow).
- Config: `3 - Herbs` (Enabled, SpawnMultiplier), `4 - Spices` (HerbsPerSpice, MillRange), `1 - General` (Language). `DumpOnSpawn` is now off by default.

## 0.1.0
- Project setup.
- Developer dump: writes all vanilla food, food recipes, cooking station conversions, station extensions, beehives, materials, trader items and game class fields to `BepInEx/HerbsAndHives_dump.txt` on first spawn (config `DumpOnSpawn`) or with the console command `hh_dump`.

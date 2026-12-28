Farm Plus (Mad Island MOD) v0.10.2
=====================================================

Quality-of-life improvements and new facilities for farming and livestock.
- Choose per planter whether companions harvest the crop or the seed of that crop
- The Pig Farm turns new Pigs / Pork into meat and puts it in the Harvest Box
- Animals caught in Bear Traps / Cage Traps are butchered one trap at a time by your breeder companions
- 9 new farms (Cow Barn, Shark Farm, Spider Cage, Cave, Chaos Cave, Mountain, Sandworm, Titanium, Native)
- Red / Blue / Yellow Flower Planters and a Glowing Fruit Planter
- Upgraded fish traps "Fish Trap+" and "Fish Trap EX"
- Artificial Breast / Artificial Tube substitutes, Coconut from beach lumber yards, Chaos Vine from chaos-ground gathering

* This is an unofficial MOD. It is not affiliated with the developers of Mad Island.
* This is a MOD for an adult game and contains content in the same vein as the game (e.g. the Native Farm).


■ Requirements
- Mad Island (Steam)
- BepInEx 5.4.x (Mono) ... install it separately (not included in this MOD)

Tested with: Mad Island (as of December 2026) / BepInEx 5.4.23


■ Installation
Copy the included "BepInEx" folder into the Mad Island game folder (where Mad Island.exe is).

  Mad Island\BepInEx\plugins\FarmPlus\ ... the MOD itself

The MOD follows the game's language setting (Japanese / English). Chinese uses English text.


■ Features

[1. Planter harvest: crop or seed]
  Open a planter and a "Harvest: Crop" button appears above the "All in" button.
  Each press switches Crop -> Seed -> Both -> Crop ... (saved per planter).
  Used when a farming companion moves items from planters to the Harvest Box.

[2. Pig Farm: pigs straight to meat]
  When a breeder companion produces a Pig / Pork at the Pig Farm, it is turned into the same meat
  you get from butchering and put into a nearby Harvest Box.
  With no Harvest Box nearby, or when it is full, the pig goes into the Pig Farm as usual.

[3. New farms]
  They work like the Pig Farm: a companion on breeding duty raises the animals, and each time they grow
  the items below go into a nearby Harvest Box (or into the facility when the box is full).
  Every recipe is "Wood x20 + the material below + Rope x2 + Corn x4" (except the Native Farm).

    Facility             Workbench        Material              Products (sometimes)
    Cow Barn             Wood Workbench   Milky x2              High-grade beef, hide
    Shark Farm           Wood Workbench   Red fish x10          White fish, red fish
    Cave Farm            Wood Workbench   Purple ore x10        Purple ore, bone (snake skin)
    Spider Cage          Spider Workbench Spider x2             Cobweb (spider skin)
    Chaos Cave Farm      Chaos Workbench  Mole claw x5          Purple ore, mole claw (gorilla fur)
    Mountain Farm        Wing Workbench   Turtle x2             Turtle shell, raw meat (white tiger fur)
    Sandworm Ranch       Sand Workbench   Mystery liquid x5     Mystery liquid
    Titanium Extractor   Cathy            Titanium x10          Titanium
    Native Farm          Meat Workbench   Blood meat x10 (+ wood x20, rope x2, corn x4)
                                                                Native arm / leg / head (stackable), blood meat

  The animals move around inside, and the floor and decorations match their habitat.
  Icons are also built from the animals inside (they switch a few seconds after start-up).
  Only adult natives are raised.

[4. Trap butchering: one trap per job]
  When an animal is caught in a Bear Trap / Cage Trap, that trap becomes a breeding workplace.
  A breeder companion walks to it, butchers one trap per job and puts the result in a nearby Harvest Box.

[5. Artificial Breast / Artificial Tube, native parts]
  The Meat Workbench can make "Artificial Breast" and "Artificial Tube" (each: Blood meat x2 + Fish oil x1, stackable).
  Any recipe that uses a breast or tube can also be made with them (listed at the same workbench).
  Recipes that use an arm / leg / head can also be made with the native parts from the Native Farm.
  * No substitute recipes are added for recipes that use child parts.

[6. Flower and Glowing Fruit planters]
  Made at the Plant Workbench (Soil x8 + that flower / fruit x5 + Dung x3).
    Red / Blue / Yellow Flower Planter ... grows indoors and outdoors
    Glowing Fruit Planter ............... like the mushroom log, grows only inside a house or a stage such as a cave
  Like the game's herb planter, each slot has a 1/3 chance to grow at 6:00 every morning, adding 1-2 items.
  Grown slots show the flower (or the glowing bush of the Chaos Cave) on top of the pot.
  Place them near a gathering workplace and companions carry the crops to the Harvest Box.

[7. Fish Trap+ / Fish Trap EX]
  Fish Trap+ ... Plant Workbench (Fish trap x1 / Herb x2 / Red herb x2). Catches up to rank 1 fish. Bait: Worm
  Fish Trap EX ... Chaos Workbench (Fish Trap+ x1 / Chaos ore x2 / Leech x1). Catches up to rank 2 fish. Bait: Worm, Tasty Worm
  3 slots inside: slot 1 = caught fish, slots 2-3 = bait (one lasts 1 in-game day).
  Catch weights for fish rank 0 / 1 / 2 (same as the fishing rod)
    No bait      70 / 25 /  5
    Worm         50 / 40 / 10
    Tasty Worm   35 / 40 / 25

[8. Workplace extras]
  Beach lumber yards also give Coconut, and gathering on chaos ground also gives Chaos Vine
  (same odds as the game's desert cactus at lumber yards: about 15%).
  * With the other MOD "Enhanced Island" 1.0.1, its Better Workplaces feature stops lumber yards / mines from working
    in the current game (a problem on that MOD's side). Update Enhanced Island to 1.3.0 or later,
    or set [BetterWorkplaces] Enabled = false in EnhancedIsland.cfg.

  "Nearby Harvest Box" = a Harvest Box within distance 20 of the facility / trap, in the same house (or both outdoors).


■ Settings
After the first start, Mad Island\BepInEx\config\daihyo.madisland.farmplus.cfg is created.

  [Planter]
  HarvestDefault = Crop     ... default for planters not yet set with the button (Crop / Seed / Both)

  [Livestock]
  PigFarmToMeat = true      ... turn Pig Farm pigs into meat
  BearTrapButcher = true    ... breeders butcher Bear Traps
  CageTrap = true           ... breeders butcher Cage Traps
  HarvestBoxRange = 20      ... distance to look for a Harvest Box
  TrapRange = 30            ... how far breeders go to reach a trap
  TrapCheckSeconds = 10     ... how often to look for newly placed traps (real seconds)
  FarmBenchCraftID = -1     ... craft screen for farms with no fixed workbench (-1 = same as the Pig Farm)
  AnimalScaleMax = 1.5      ... max size of animals inside farms (times a pig)
  SharkPoolScale = 1.0      ... size of the Shark Farm's stone pool
  KeepFences = false        ... keep the wooden fences on the Spider / cave / Titanium farms
  FarmOutputRate = 1.0      ... output multiplier for this MOD's farms (Cow Barn ... Native; 1.5 = 1.5x on average; the Pig Farm is unchanged)

  [Crafting]
  SyntheticParts = true     ... add Artificial Breast / Tube and the substitute recipes

  [Workplace]
  BiomeRewards = true       ... beach Coconut / chaos Chaos Vine

  [FishTrap]
  Enabled = true            ... add Fish Trap+ / EX
  PlantBenchCraftID = 8     ... craft screen for Fish Trap+ (8 = Plant Workbench)
  ChaosBenchCraftID = 26    ... craft screen for Fish Trap EX (26 = Chaos Workbench)
  BaitMinutes = 1440        ... how long one bait lasts (in-game minutes)
  RatesNone / RatesWorm / RatesTasty ... catch weights for fish rank 0,1,2 per bait

  [Debug]
  DumpArt = false / DumpStage = false ... for investigation; leave them false


■ Record file
  Mad Island\BepInEx\config\FarmPlus_fishtrap_bait.txt ... active bait and its end time for each fish trap


■ Uninstall
Delete the following.
  Mad Island\BepInEx\plugins\FarmPlus\
  Mad Island\BepInEx\config\daihyo.madisland.farmplus.cfg
  Mad Island\BepInEx\config\FarmPlus_fishtrap_bait.txt
* The farms, planters and Fish Trap+ / EX are added by this MOD. Dismantle / collect them before removing it.
  If left placed, they are not loaded and disappear (the rest of the save is not affected).
* MOD items such as Artificial Breast and native parts also disappear.


■ Changelog
v0.10.2 Fixed an error on empty slots after companions harvest a flower / glowing fruit planter, which could leave the plants shown
v0.10.1 Added the farm output multiplier (FarmOutputRate) setting
v0.10.0 Added Fish Trap+ / Fish Trap EX. Changed the workbenches of the Spider / Chaos Cave / Mountain / Sandworm / Titanium farms
v0.9.x  Added Red / Blue / Yellow Flower Planters and the Glowing Fruit Planter
v0.8.x  Added the Native Farm, Artificial Breast / Tube, substitute recipes, beach Coconut and chaos Chaos Vine
v0.5-   Added the Spider Cage, Cave, Chaos Cave, Mountain, Sandworm and Titanium farms (looks and icons)
v0.4.0  Added the Cow Barn and Shark Farm. Trap butchering changed to "one trap per breeder job"
v0.1.0  First release


Author: Orpheus_f009
License: MIT (see the included LICENSE.txt)

# Asset credits

Every picture and sound in Peguwire that was not made for it, where it came from and on what terms.
Only assets **explicitly distributed for free** are used: no name-your-own-price or pay-what-you-want
pages, no paid packs or paid tiers, nothing non-commercial or unclear. An optional donation offered
beside a free download is fine, and so is a name-your-own-price page that accepts €0, as long as the
asset itself is free for commercial use (owner, 2026-11-29). Peguwire is all rights reserved,
so copyleft art (GPL, CC BY-SA) is not used either. Total cost: €0.

Every third-party file under `src/Fili.Peguwire.GUI/Assets/Pasture` is listed here (a unit test checks it),
and its catalogue entry is `PastureSprites` (design 23, ADR-0024).

## In use

### Free 16x16 Mini World Sprites

| | |
|---|---|
| Author | Kurt Gabriel Sotelo (octoshrimpy) |
| Source | https://merchant-shade.itch.io/16x16-mini-world-sprites |
| Pricing | Free: plain *Download* buttons, no price, no name-your-own-price, no paid tier (checked 2026-11-29) |
| Licence | Creative Commons Zero v1.0 Universal (the page's *Asset license*: https://creativecommons.org/publicdomain/zero/1.0/) |
| Commercial use | Yes. Author: "Feel free to use this for your game (commercially or not)." |
| Modification | Yes. Author: "Feel free to creatively modify these sprites however you like." |
| Redistribution | Yes (CC0), so the files are kept in this repository |
| Attribution | Not required. Author: "No need to give me credit but I would appreciate it", so credited here and in *About* (`THIRD-PARTY-NOTICES.md`, written by `build/notices.cs`, with Kenney's packs and monogram) |
| AI | The page states "No generative AI was used"; no AI restriction |
| Download | `MiniWorldSprites.zip`, 2,084,074 bytes, SHA-256 `79eb000cfd3f64fee8ac8307f02bb867dc8b4fd7ce5a150119c51dedfa563f1f`, 2026-11-29 |
| Integration | Embedded (Avalonia resources) and catalogued in `PastureSprites`; **drawn by the Pasture** in every theme but High Contrast (`PastureScene`): sheep, ground, the house and the barn's hut, a tree |

Files taken from the archive (renamed folder: `User Interface` → `UserInterface`), unmodified:

| File | Used for |
|---|---|
| `MiniWorld/Animals/Sheep.png` | Sheep: walk in four directions; also drawn brown or black, black-faced or curly by swapping some of its colours when the app runs (CC0 allows modification) |
| `MiniWorld/Animals/HornedSheep.png` | Ram (a breed look); catalogued, not drawn yet |
| `MiniWorld/Characters/Workers/FarmerTemplate.png` | The shepherd; its undyed shirt is given the colour picked in the house by swapping its greys when the app runs |
| `MiniWorld/Ground/Grass.png` | Pasture ground |
| `MiniWorld/Ground/TexturedGrass.png` | Pasture ground, variety |
| `MiniWorld/Ground/DeadGrass.png` | Autumn look (seasons) |
| `MiniWorld/Ground/Winter.png` | Winter look (seasons) |
| `MiniWorld/Ground/Shore.png` | Ponds and streams; catalogued, not drawn yet |
| `MiniWorld/Ground/Cliff-Water.png` | Pond and river edges; catalogued, not drawn yet |
| `MiniWorld/Nature/Trees.png` | Trees |
| `MiniWorld/Nature/PineTrees.png` | Trees; catalogued, not drawn yet |
| `MiniWorld/Nature/WinterTrees.png` | Winter look; catalogued, not drawn yet |
| `MiniWorld/Nature/Rocks.png` | Rocks; catalogued, not drawn yet |
| `MiniWorld/Buildings/Wood/Huts.png` | The Barn |
| `MiniWorld/Buildings/Wood/Houses.png` | The Shepherd's house |
| `MiniWorld/Miscellaneous/Well.png` | Decoration; catalogued, not drawn yet |
| `MiniWorld/Miscellaneous/Bridge.png` | Original bridge sheet |
| `MiniWorld/Miscellaneous/BridgeAcross.png` | Cropped and rotated bridge for a live Valley connection |
| `MiniWorld/Miscellaneous/BridgeBroken.png` | Edited bridge for a lost Valley connection |
| `MiniWorld/Miscellaneous/Signs.png` | Paddock signs |
| `MiniWorld/Miscellaneous/QuestBoard.png` | The quest board (local quests, G16) |
| `MiniWorld/UserInterface/BoxSelector.png` | Keyboard focus on a sheep; catalogued, not drawn yet |

### Tiny Farm and Tiny Town (Kenney)

| | |
|---|---|
| Author | Kenney (Kenney Vleugels), www.kenney.nl |
| Source | https://kenney.nl/assets/tiny-farm, https://kenney.nl/assets/tiny-town |
| Pricing | Free: *Download* with an optional donation dialog ("Continue without donating"); accepted by the owner on 2026-11-29, as the asset is free for commercial use |
| Licence | Creative Commons Zero v1.0 Universal (each archive's `License.txt`: "Creative Commons Zero, CC0") |
| Commercial use | Yes. `License.txt`: "This content is free to use in personal, educational and commercial projects." |
| Modification | Yes (CC0) |
| Redistribution | Yes (CC0), so the files are kept in this repository |
| Attribution | Not required ("Support us by crediting Kenney or www.kenney.nl (this is not mandatory)"), so credited here |
| Download | Downloaded by the owner by hand (kenney.nl refuses automated downloads), 2026-11-29. `kenney_tiny-farm.zip` (v1.0), 191,128 bytes, SHA-256 `a06f75f312c27eff15a2288475612e6f6699411be7259d408323cd15a790decc`; `kenney_tiny-town.zip` (v1.1), 182,243 bytes, SHA-256 `9768692dccff1d706408a5aedd6ca4f6cd1409506cbc84cb2f862919764be977` |
| Integration | Embedded and catalogued in `PastureSprites` (named cells: sheep, cow, chicken, hay, barn door, fence, sign, beehive); not drawn by the Pasture yet |

Files taken from the archives (each `Tilemap/tilemap_packed.png`: 12×11 cells of 16 px, no spacing),
renamed, otherwise unmodified:

| File | Used for |
|---|---|
| `Kenney/TinyFarm.png` | Farm animals, troughs, hay, crops, the red barn's walls, doors and roof, farmers |
| `Kenney/TinyTown.png` | Grass and dirt paths, trees, wooden fences, signs, beehive, stone buildings |

Their outline is thicker and darker than Mini World's: a scene keeps to one look rather than mixing
the two in one paddock.

### monogram (font)

| | |
|---|---|
| Author | Vinícius Menézio (datagoblin) |
| Source | https://datagoblin.itch.io/monogram |
| Pricing | Name your own price with €0 accepted; downloaded free by the owner, who accepted it on 2026-11-29 (an optional payment, like a donation) |
| Licence | Creative Commons Zero (archive's `credits.txt`: "Monogram is a free and Creative Commons Zero pixel font") |
| Commercial use, modification, redistribution | Yes (CC0) |
| Attribution | Not required; credited here |
| Download | `monogram.zip`, 51,933 bytes, SHA-256 `81d0540290f73d6317dc86e34978af80babf8e24129941cdf087b0fdfb75c287`, 2026-11-29 |
| Integration | `Fonts/monogram.ttf` embedded (family `monogram`, `PastureSprites.FontFamily`); not used by a view yet |

### Sounds: Interface Sounds and RPG Audio (Kenney)

| | |
|---|---|
| Author, pricing, terms | As Tiny Farm above: Kenney, optional donation, CC0 (each archive's `License.txt`) |
| Download | `kenney_interface-sounds.zip`, 834,536 bytes, SHA-256 `f2193d072726d6758a5f7871b2dcc54dcce0d5c35c6f0a62f92549b327c81232` (100 OGG); `kenney_rpg-audio.zip`, 964,837 bytes, SHA-256 `6dbeaf8544da958d8f2adcb4a4a4b76c1ade34a05f8ab9edccd327da7375f38b` (52 OGG; footsteps, doors, cloth, creaks), 2026-11-29 |
| Integration | **Verified, not embedded**. The Pasture's one sound, the bleat, is made in code (`PastureBleat`) and played by the desktop through the system (`DesktopPastureSound`); these files are added, with their entries here, if the Pasture plays recorded sound |

## Drawn for Peguwire

Where no eligible free asset had the picture, it was drawn for Peguwire in the Mini World style
(its outline, cell size and palette), from scratch, not traced from any pack. All rights reserved,
like the app. Under `src/Fili.Peguwire.GUI/Assets/Pasture/Peguwire/`:

| File | What |
|---|---|
| `Sheepdog.png` | Border collie: walk in four directions; sitting (2 frames) |
| `FencesGatesTrough.png` | Fence across, fence down, post, gate shut (braced, so it reads as a gate), gate open, trough full, trough dry |
| `StoneWalls.png` | Drystone wall across, down, end; not drawn yet |
| `SheepPoses.png` | The sheep's fact poses Mini World has no frames for: grazing right and left (head down, jaw working), lying right and left, calling (mouth shut, open), and a lamb facing right and left (drawn small in the sheep's own palette and outline). **Made from Mini World's own sheep** (`MiniWorld/Animals/Sheep.png`, CC0 1.0, which allows modification), not drawn from scratch: its pixels moved and recoloured |

## Gaps (no eligible free asset found yet)

| Need | State |
|---|---|
| Sound effects, ambience | Kenney's packs are verified (above) but wait for audio playback; no ambience (wind, birds, sheep) yet |
## Checked and rejected

| Asset | Reason |
|---|---|
| Fellwatch (Whitecoat Pixels) | Name your own price; no redistribution; no AI training or evaluation |
| Woolly Meadows (qinling-p) | Name your own price; no redistribution |
| Free Pixel Top-down Farm Tileset (reodesuxz) | Name your own price; no redistribution of the pack |
| Cozy Farm (shubibubi) | Name your own price; free tier non-commercial |
| Tiny Farm Pack (Vryell) | No redistribution; modification not stated in the licence |
| Tiny Ranch (Gustavo Vituri) | 8x8, not 16x16; no redistribution |
| Tiny, Tiny Heroes – Animals (Kacper Wozniak) | Name your own price (rejected under the first rule; licence to be checked against the 2026-11-29 one) |
| Pixel Farm House, Tileset and Farm Animals (JellyBeam) | Name your own price (rejected under the first rule; licence to be checked against the 2026-11-29 one) |
| Tiny Wonder Farm (Butter Milk) | Name your own price; free tier non-commercial |
| Gentle Forest (Seliel the Shaper), Pixel Plains (SnowHex), ELV Games retro sprites | Name your own price (rejected under the first rule; licence to be checked against the 2026-11-29 one) |
| Pixel Crawler (Anokolisa) | Licence only behind an external link; no animals |
| BoldPixels (font) | CC BY-SA (copyleft) |
| OpenGameArt | Not searched: the site refuses automated access |

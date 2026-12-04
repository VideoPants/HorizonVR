# HorizonVR asset credits

Existing CC0 models and textures already recorded in `Assets/Art/CC0/CREDITS.txt` are reused in `CookingGuidance` and `PCAssembly`. That file is unchanged. Rows below are only for material made in this pass, or for stand-ins that still need a real mesh.

## Pending import

No Fab or Unity Asset Store package was downloaded. Store login is Syed’s, and this pass did not block the rooms on it. Every row below is a primitive stand-in already in the scene. Replace a row only with a listing whose price is 0 and whose license allows a student project.

| Stand-in | Scene | Slot | Suggested search | Store | URL | License |
| --- | --- | --- | --- | --- | --- | --- |
| Placeholder_Pot, Placeholder_PotLid, Placeholder_Pan | CookingGuidance | On the cooktop, right of the sink | free low-poly cooking pot and frying pan, URP | Fab or Unity Asset Store | Not verified this session | Must be price 0 and allow student use |
| Placeholder_HDD | PCAssembly | Workbench, right of the SSD | free low-poly 3.5 inch hard drive | Fab or Unity Asset Store | Not verified this session | Must be price 0 and allow student use |
| Placeholder_Bracket_B1, Placeholder_Bracket_B2 | PCAssembly | Workbench, right end of the part row | free CPU cooler bracket | Fab or Unity Asset Store | Not verified this session | Must be price 0 and allow student use |
| Placeholder_Bracket_B1_Station, Placeholder_Bracket_B2_Station, Placeholder_Backplate, Placeholder_Screws | PCAssembly | Parts station on the left | free motherboard backplate and PC screws | Fab or Unity Asset Store | Not verified this session | Must be price 0 and allow student use |
| Placeholder_Amb_Kitchen | CookingGuidance | Scene audio, silent | quiet fridge hum or kitchen room tone | Any source with a clear free license | Not imported | Loop, no paid library |
| Placeholder_Amb_Workshop | PCAssembly | Scene audio, silent | quiet workshop room tone | Any source with a clear free license | Not imported | Loop, no paid library |

`ref-kitchen.jpg` and `ref-pc-workshop.jpg` were not in the repo. Wall, floor, and window treatment follow the written wireframe notes.

## Created in this project

These textures and materials were generated in the Editor for the room shells. They are original to HorizonVR, not copied from a store.

| Name | Source | License | Used in |
| --- | --- | --- | --- |
| KitchenFloor.png | Generated tile texture, `Assets/Textures/Rooms/` | Project original | CookingGuidance floor |
| WorkshopFloor.png | Generated slab texture, `Assets/Textures/Rooms/` | Project original | PCAssembly floor |
| Backsplash.png | Generated subway-tile texture, `Assets/Textures/Rooms/` | Project original | CookingGuidance backsplash |
| PlayAreaDashed.png | Generated dashed-rectangle texture, `Assets/Textures/Rooms/` | Project original | Play-area decal in both scenes |
| Pegboard.png | Generated hole texture, `Assets/Textures/Rooms/` | Project original | PCAssembly pegboard |
| Kitchen floor planks | Regenerated plank texture in `KitchenFloor.png` | Project original | CookingGuidance floor |
| Primitive island, parts station, lamp, shelf, tree, hedge, pegboard tools, upper-cabinet doors | Built in `EnvironmentRoomBuilder` from Unity primitives | Project original | Both rooms |
| Materials in `Assets/Materials/Rooms/` | URP Lit, transparent, and procedural skybox materials | Project original | Both scenes: walls, floors, cabinets, trim, glass, sky, lamp bulb, decal, pegboard, bins |

Procedural skyboxes (`KitchenSky`, `WorkshopSky`) use Unity’s built-in `Skybox/Procedural` shader. No third-party skybox texture was imported. The kitchen tree and workshop hedge are primitive stand-ins, not store meshes. No paid asset was imported.

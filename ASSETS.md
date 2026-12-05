# Asset manifest - BLACKOUT / STATION ZERO

Every asset used in the game is listed here with its source, licence and whether it must be
replaced before any public release. Development builds may use the best-looking option first;
the "Replace before release" column is what has to be cleared before publishing.

| Asset | Used for | Source | Licence | Replace before release |
|---|---|---|---|---|
| Universal Base Characters | fallback soldier body | quaternius.com | CC0 | no |
| Universal Animation Library (UAL1) | all character animation | quaternius.com | CC0 | no |
| Ultimate Gun Pack | rifle / pistol / SMG / shotgun models | quaternius.com | CC0 | no |
| Realistic Car Pack | street cars | quaternius.com | CC0 | no |
| Downtown City MegaKit | building facades, doors, AC units, bollards, manholes | quaternius.com | CC0 | no |
| ambientCG texture sets (Concrete034, Concrete047A, Bricks105, Asphalt031, Tiles138, Tiles074, PaintedPlaster017, Plaster003, DiamondPlate009, Concrete031) | PBR colour + normal on buildings, street, station | ambientcg.com | CC0 | no |
| SWAT Operator soldier model | the soldier the player fights alongside and against | CGTrader, author jeandiz | free licence, commercial use with attribution; assembled from CC-BY parts (bobeer, VassKacsoHunor, Simon Coenen, Bzovius, Albin, Shedmon, h1ggs) | no, attribution required |
| Free Firearm Sound Library + reload packs | gunshots, reload mechanics | opengameart.org | CC0 | no |
| Explosion, pain, death and shout recordings | combat audio | opengameart.org | CC0 | no |
| Night sky HDR | skybox | Poly Haven | CC0 | no |
| Menu music and sprint recording | audio | recorded by the user | owned by the user | no |
| Voice callouts | squad callouts | generated TTS for this project | generated for the user | no |
| Camo uniform, helmet and gear materials | soldier look | generated in the game's own code | original work | no |
| Grab3D "Knife" (static FBX + 2K basecolour / normal / metallic / roughness) | the melee weapon model, replacing the code-built primitives | grab3d.com/models/weapons/knife | CC0 1.0, AI-assisted per the publisher note | no |
| 3dmodelscc0 "Free CC0 Guns & Explosives Pack" (M4A1, Makarov, Suomi KP, Shotgun, Sniper, Grease Gun; 2K basecolour / normal / metallic / roughness per weapon) | the player's weapon models, one distinct model per slot | 3dmodelscc0.itch.io/free-cc0-guns-explosives-pack | CC0 | no |
| Grab3D "Soldier" (800k-tri rigged FBX + 4K basecolor / normal / metallic / roughness maps) | the modern infantry soldier the player fights alongside and against; replaces the SWAT model | grab3d.com/models/characters/soldier | CC0 1.0, no attribution. Publisher's own note: AI-assisted, base mesh and textures generated with Meshy and cleaned in Blender, so a store that requires AI-content disclosure must be told | no |

## Open risks

- The soldier mesh is 800k triangles. Eight of them on screen is a lot for a Mali-G615 phone.
  If the measured frame rate drops, the answer is a lighter PBR character, not a return to flat shapes.
- The weapon pack has no machine gun, so the LMG slot uses the Grease Gun mesh. A real MG model is
  still needed.
- Every weapon material is built at build time by `Assets/Editor/GunsMat.cs`, and the soldier material
  by `Assets/Editor/SoldierMat.cs`. If a build shows grey models, check those two scripts in the log.

## Rules
- Nothing goes into the build without a row in this table.
- Any asset that is not licensed for commercial use is marked "temporary" in the table and must be
  removed or replaced before release.
- Attribution text for CC-BY assets ships in the in-game credits screen.

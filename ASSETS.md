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
| Warfork free soundpacks, `cc0` folder (grenade throw/bounce/boom, ricochet, impact, jump, land, gibs, distant fire) | grenade and impact audio, movement | github.com/TeamForbiddenLLC/warfork-free-soundpacks | CC0 1.0 | no |
| "War Theme" (Spring Spring), "The Final Battle" (skrjablin), "Epic March Loop" (Eldritch Grim) | the music rotation, alongside the owner's own track | opengameart.org | CC0 1.0 | no |
| Night sky HDR | skybox | Poly Haven | CC0 | no |
| CC0 smoke textures, `Assets/Resources/Vfx/smoke_white1..4.png` (Fupi, "Smoke Vapor Particles") | explosion and grenade smoke, impact dust, muzzle smoke, grenade trail | opengameart.org/content/smoke-vapor-particles | CC0 1.0 | no |
| Abu Selim character mesh with the modelled balaclava, a 1024 body atlas, a 1024 knit mask map and 21 animation clips (`Models/Char/abu_selim_balaclava`, `Ch42_1001_Diffuse`, `Ch42_1002_Diffuse`, `Abu_Mask_Diffuse`, `Models/Anim/AbuSelim/`) | a playable character | made for this project on a Mixamo humanoid rig | project-owned mesh and textures; clips authored on the Mixamo rig | no, but the Mixamo terms apply to the rig and must be checked before a public release |
| The mask map ships under two names on purpose (`Ch42_1002_Diffuse.png` and `Abu_Mask_Diffuse.png`): the fbx names the external file it was authored against, and the importer binds a loose texture by that name, so both spellings are present and the 139 KB is worth the certainty. | | | | |
| The atlas is named `Ch42_1001_Diffuse.png` on purpose: that is the file name the fbx was authored against, and it is how Unity binds a loose texture to a Mixamo import. Renaming it leaves the character untextured. | | | | |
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

## Sound: the firearm re-cut (2026-12-06)

Source: The Free Firearm Sound Library, https://opengameart.org/content/the-free-firearm-sound-library
Licence as stated on that page: "Our team holds CC0 NO RIGHTS RESERVED for this library. It may be used
without royalty or credit, for any application, personal or professional." Recorded by Ben Jaszczak,
Brian Nelson, Kevin Heras and Matthew Nanney (2013, Kickstarter-funded). The pack ships a metadata
sheet naming the firearm, the ammunition, the distance and the mic position of every take.

Each clip below is the first shot of the named take, 1.05 s including the tail, 44.1 kHz stereo ogg.
The near take is for the player's own weapon, the mid take for everyone else's, so a shot carries a
distance cue instead of one sample played at two volumes.

| File | Take | Firearm | Distance | Licence |
|---|---|---|---|---|
| gun_rifle_near | D_32P | AR-15 / M4, 5.56 | near, left/right of shooter | CC0 |
| gun_rifle_far | D_24P | AR-15 / M4, 5.56 | mid, front of shooter | CC0 |
| gun_shotgun_near | O_21P | Benelli Nova, 12 gauge pump | near, left/right | CC0 |
| gun_shotgun_far | O_17P | Benelli Nova, 12 gauge pump | mid, front | CC0 |
| gun_pistol_near | X_39P | Walther PPQ, 9 mm | near, left/right | CC0 |
| gun_pistol_far | X_31P | Walther PPQ, 9 mm | mid, front | CC0 |
| gun_smg_near | G_31P | Carl Gustav M45, 9 mm | near, left/right | CC0 |
| gun_smg_far | G_20P | Carl Gustav M45, 9 mm | mid, front | CC0 |

The mid takes were peak-limited the same as the near ones, which flattened the natural level
difference between them. Play the mid takes about 7 dB down when they are wired in, or the distance
layer is lost.

Still to source, and deliberately not filled with placeholders: footsteps on hard ground and on dirt
with variation, a distant-battle ambience bed, impact and ricochet, and reload foley per weapon.

## Sound: footsteps (2026-12-06)

Source: Fantozzi's Footsteps (Grass/Sand & Stone), https://opengameart.org/content/fantozzis-footsteps-grasssand-stone
Licence as stated on that page: CC0, and the page records that the steps were themselves taken from
a CC0 freesound pack by the same author. No attribution required.

Twelve single steps, six per surface, alternating left and right feet, 0.42 s, mono, 44.1 kHz ogg,
loudness matched to the same RMS so a random pick does not jump in volume.

| Files | Surface | Use |
|---|---|---|
| step_hard1..6 | stone | concrete, asphalt, the yard and the street |
| step_dirt1..6 | sand | dirt and grass |

The game currently loads three per surface (`stepTile` and `stepMetal` in Sfx.cs). Wiring these means
six per surface and a rename; that is a small change in Sfx.cs, not a redesign.

Still to source: a distant-battle ambience bed, impact and ricochet, and reload foley per weapon.

## Weapons

| Asset | Used for | Source | Licence | Credit required |
|---|---|---|---|---|
| TT-33 pistol with first-person arms, textures, 8 animations and 5 sounds (`Resources/Hands/TT33/TT33_mobile.glb`, `Resources/Audio/Sfx/tt33_*.wav`) | the pistol in the player's hands | LiminalProps, "Free - TT-33 Pistol - PBR Animated Gun with Arms", https://liminalprops.itch.io/free-animated-tt-33-pistol-hd-pbr-fps-weapon-with-arms | LiminalProps free licence (full text in `Assets/ThirdParty/TT33/LICENSE.txt`): commercial use, modification and shipping inside a compiled project are allowed; reselling the raw files on their own is not | not required, credited anyway |

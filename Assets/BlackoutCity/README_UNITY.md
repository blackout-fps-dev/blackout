# BLACKOUT — Egyptian street block, Unity 6 (Built-in RP)

- `BlackoutEgyptBlockBuilder.cs` — Editor script. Menu **BLACKOUT > Build Egyptian Street Block**.
- `fetch_assets.py` — builds the asset tree the script expects, straight from Poly Haven (CC0).

## 1. Get the assets
```
python3 fetch_assets.py "C:/path/to/YourProject/Assets/BlackoutCity"
```
Creates `Models/PH/<asset id>/<asset id>.fbx` (+1k textures) and `Textures/concrete|asphalt_04|concrete_pavement_02/`.
Then copy the sign + awning PNGs from the earlier package (`sign_01..10_*.png`, `awning_red/green/blue.png`)
into `Assets/BlackoutCity/Textures/Signs/`. The builder reads them from there.

## 2. Install
Put `BlackoutEgyptBlockBuilder.cs` in `Assets/BlackoutCity/Editor/`.

## 3. Check the assets first
Menu **BLACKOUT > Verify Block Assets** logs every missing model, module, texture or sign and shows a count.
Run it before the build; it is the fastest way to see that the asset tree is right.

## 4. Build
Menu **BLACKOUT > Build Egyptian Street Block**. It builds:
- 9 m road + 3 m sidewalks with kerbs;
- 12-16 buildings both sides, 3-4 bays wide (9-12 m), 4-6 storeys (12-18 m), on the Poly Haven
  modular facade kit (real window openings, sills, cornices, crowns, plinths);
- per-building tints (white plaster, cream, ochre, red brick, grey cement);
- ground floor shutters, Arabic shop signs with warm point lights, awnings;
- AC units, dark or lit glass behind windows, roof water tanks and dishes;
- concrete poles with catenary wires and street lamps on the north kerb;
- street props: monobloc chairs, trash cans and bags, generator, chalkboard, planters, tyres, barriers, covered car;
- night lighting + linear fog;
- saves `Assets/BlackoutCity/Prefabs/BlackoutEgyptBlock.prefab` and `Scenes/BlackoutEgyptBlock.unity`.

Knobs at the top of the class: `StreetMinX/StreetMaxX`, `RoadWidth`, `SidewalkW`, `PoleSpacing`, `Tints`, `ArabicSigns`, `WallBays`, `GroundBays`.

## Licences
Poly Haven models and textures: **CC0**, no attribution required. Signs/awnings generated for this project.

## Known gaps
- Cars: only the `covered_car` prop. The Mercedes 560 SEL (56,757 tris, Unity package with materials)
  sits at `/downloads/blackout_free_assets/realistic/cars/` and needs one prop entry once imported.
- Intersection corners still use the flat grid; the kit has real corner pieces
  (`wall_standard_corner_*`, `wall_window_angled_*`) that are not wired up yet.

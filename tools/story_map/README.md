# Story maps — THE NORTHERN FRONTIER

The story maps are authored as geometry data and built by the game from that data, so the preview, the
capture pass and the map the player walks are the same map.

    tools/story_map/kit.py            the geometry kit: boxes, rooms, stairs, doors, kit pieces
    tools/story_map/build_ostervik.py the map itself: OSTERVIK UNDERGROUND, chapter one
    tools/story_map/check_map.py      refuses a map whose walk goes through a wall
    tools/story_map/plan_png.py      2D plan sheets straight from the JSON, for showing a level on paper
    tools/story_map/preview/          three.js preview renderer, for looking before a build

    Assets/Resources/Story/<id>.json  the built data (generated, committed)
    Assets/Scripts/Story/StoryMapBuilder.cs  turns that data into a level through MapKit
    Assets/Scripts/Story/StoryMapBuilder.cs  also holds OstervikMap and the StoryMaps registry

## Ostervik underground (chapter one)

Map name `OSTERVIK`, index **14** in `Maps.All`, underground. Three levels under the station:

| level | y | what |
|---|---|---|
| street | 0 | the plaza, the entrance pavilion, a second head house, the stairs down |
| ticket hall | -6.5 | 120 x 52 m, barriers with three ways through, kiosks, shops, the escalator |
| platform hall | -13 | 160 m of platform each side, two tracks, the tunnels running on past both ends, one flooded platform |
| service level | -19.5 | a 104 m corridor, transformer, pump and relay rooms, the signal room at the end |

The map's box is 221 x 174 m (38,500 m2) and its own route is 430 m, 307 s at walking pace. That is
the floor, not a target: `check_map.py` fails a story map whose route is under 90 s or whose footprint
is under 20,000 m2.

Story anchors the campaign can put an objective on, in build order:

    A1_ENTRANCE        the station door, on the plaza
    A2_TICKET_HALL     the barrier line
    A3_PLATFORM        the platform, south side
    A4_FLOOD           the flooded platform, east end
    A5_SIGNAL_ROOM     inside the signal room
    A6_SERVICE_TUNNEL  the service corridor

## Wadi al-Ramad (chapter two)

Map name `WADI`, index **15**. The ambush site: 1 km of road, the ridge standing over it, a wadi cut
through the rock as the way up, the gun pit and its shelter on top, a culvert under the road, a burned
truck, poles every 300 m. Anchors: A1_ROAD_WEST (the convoy comes from here), A2_CULVERT,
A3_RIDGE_GUN, A4_WADI_PATH, A5_OVERWATCH (the ridge lip over the road).

    python3 tools/story_map/build_wadi.py
    python3 tools/story_map/check_map.py wadi_al_ramad

## Rebuild and check

    python3 tools/story_map/build_ostervik.py           # writes Assets/Resources/Story/ostervik_underground.json
    python3 tools/story_map/check_map.py ostervik_underground

`check_map.py` walks the capture route at 20 cm steps with a body radius and fails if a point, a
segment, a spawn or an anchor ends up inside solid geometry. Run it before every capture: the camera in
the capture pass follows the same points, and nothing else catches a camera inside a wall until the
frames come back.

## Preview (not the deliverable)

    cd tools/story_map/preview && npm i three puppeteer-core
    node render.mjs plan ostervik_underground     # one top-down plan per level -> out/plan_*.png
    node render.mjs spot ostervik_underground 8   # eight frames along the walk -> out/spot_*.jpg
    node render.mjs walk ostervik_underground 90  # every frame -> out/frames/*.jpg

It draws the same JSON with three.js in headless Chrome. It is a look, not a capture: the video the
user sees comes from the CI capture pass, which renders the real engine.

## Light budget

A story map authors its lights as data (the `points` array) and the game builds only a small pool of
them, walked onto the nearest authored lights around the camera. Ostervik authors 76 and builds 12.
The count is `StoryMapLights.Budget` in `Assets/Scripts/Story/StoryMapLights.cs`; set
`StoryMapLights.Pooled = false` to build every authored light the old way.

## Props (street dressing)

A map can place prefabs by name, with no code and no box geometry:

    m.prop("barricade_a", x, y, z, yaw=35.0, scale=1.0)

The data carries `props`: name, position, yaw, uniform scale. `StoryMapBuilder` loads
`Resources/Story/Props/<name>` and instantiates it under the map root; a missing prefab is a warning in
the log and nothing else, so a map can ship before its props exist. This is the hook for the post-
apocalypse dressing kit — somebody with Unity makes one prefab per prop under that path and the maps
place them like any other element.

## Chunk seed (nothing reads it yet)

Every box carries `cx`/`cz`, the 16 m cell it sits in, and the file carries `cells`, an index of
`"cx,cz"` to box indices, plus `chunk: 16.0`. A 16 m cell is the unit MapKit already batches draw
calls by, so it is the natural unit for loading a map in pieces later. The builder ignores these
fields today, so the map is unchanged.

## Plan sheets

    python3 tools/story_map/plan_png.py ostervik_underground     # one PNG per level -> tools/story_map/plans
    python3 tools/story_map/plan_png.py wadi_al_ramad tools/story_map/plans 26.4   # plus a section at y=26.4

Top-down drawings read from the same JSON: floors filled, walls drawn, anchors called out, the capture
route dashed, a scale bar and a title block with the real numbers.

## Capture pass

The capture pass films a map along a route. Story maps use route `walk`, which reads the route out of
the map data (`StoryMaps.CaptureRoute()`), so the filmed walk is the one `check_map.py` validated.

    BLACKOUT_CAPTURE_PASSES="OSTERVIK:walk:90"      map:route:seconds

The pass tag becomes `ostervik_walk` and the clip lands in `Builds/ostervik_walk`.

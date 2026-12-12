# Story maps — THE NORTHERN FRONTIER

The story maps are authored as geometry data and built by the game from that data, so the preview, the
capture pass and the map the player walks are the same map.

    tools/story_map/kit.py            the geometry kit: boxes, rooms, stairs, doors, kit pieces
    tools/story_map/build_ostervik.py the map itself: OSTERVIK UNDERGROUND, chapter one
    tools/story_map/check_map.py      refuses a map whose walk goes through a wall
    tools/story_map/preview/          three.js preview renderer, for looking before a build

    Assets/Resources/Story/<id>.json  the built data (generated, committed)
    Assets/Scripts/Story/StoryMapBuilder.cs  turns that data into a level through MapKit
    Assets/Scripts/Story/StoryMapBuilder.cs  also holds OstervikMap and the StoryMaps registry

## Ostervik underground (chapter one)

Map name `OSTERVIK`, index **14** in `Maps.All`, underground. Three levels under the station:

| level | y | what |
|---|---|---|
| street | 0 | the plaza, the entrance pavilion, the stairs down |
| ticket hall | -6.5 | barriers, kiosk, ticket machines, the escalator |
| platform hall | -13 | two platforms, two tracks, one flooded platform with a dry catwalk |
| service level | -19.5 | the corridor, the transformer room, the signal room at the end |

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

## Capture pass

The capture pass films a map along a route. Story maps use route `walk`, which reads the route out of
the map data (`StoryMaps.CaptureRoute()`), so the filmed walk is the one `check_map.py` validated.

    BLACKOUT_CAPTURE_PASSES="OSTERVIK:walk:90"      map:route:seconds

The pass tag becomes `ostervik_walk` and the clip lands in `Builds/ostervik_walk`.

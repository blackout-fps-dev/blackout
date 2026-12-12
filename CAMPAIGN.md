# THE NORTHERN FRONTIER - campaign structure

Two fictional countries over one dam. A squad of four, a betrayal inside it, and a night that is
told twice: once by the man who lived it and once by the man on the other side.

The story is the Dec 11 document (six missions, flashback order, English throughout, soldiers and
enemies only). This file is only the structure it hangs on.

## The six missions

Played in this order. Rami's four, then Marwan's two, with the last night of the war opening the game
and the interrogation pulling the rest out of Rami between missions.

| # | Chapter | Where | What the player does |
|---|---|---|---|
| 1 | Last Night, Ostervik | a European metro, the train | boards the last car, clears the carriages, stops the train |
| 2 | Wadi al-Ramad | a desert road at dawn | the ambush: the barrier, the eastern building, the breach |
| 3 | Fajr Base | a base at the desert edge | breaks the line, disarms the charges, breaches the gate |
| 4 | Sarmad | an intelligence building | reaches the server floor, downloads the file, gets off the roof |
| 5 | Marwan, the Dam | a city neighbourhood | the water point, the queue, the bridge - the same war, other side |
| 6 | Marwan, the Tunnel | under the same city | the convoy yard, the tunnel mouth, the withdrawal |

Each mission is three sub-stages. A sub-stage is its own objective with its own checkpoint, so a death
costs the sub-stage and not the mission.

## The numbers

- Stage id is the chapter's OWN number times ten plus the sub-stage: `chapter_01` sub-stage 2 is 12,
  `chapter_06` sub-stage 3 is 63. The number comes from the chapter's id, not its position in the
  list, so reordering the campaign never re-keys the stage data. `FpsGame.StoryStageIdFor` is the
  only place that rule lives.
- The objective shapes are the four the game already has: `Assault` (clear a number), `Hold` (stand on
  a point for a time), `Defend` (survive waves), `Extract` (reach the far side). The document says what
  happens; the number of men it takes is one edit in `Campaign.All`.
- The weapon per sub-stage is an index into FpsGame's pack (0 rifle, 1 pistol, 2 SMG, 3 shotgun,
  4 knife, 5 sniper, 6 grease gun). In the campaign the player carries what the story hands him.
- `map` is a placeholder until the story maps land: each chapter plays on the closest map that exists
  today (metro, street, depot, building, district, garage) so the structure can be walked end to end.
  The story map branch changes that number and nothing else.

## The story data

`Assets/Resources/Story/stages.json` holds the beats, keyed on the stage id. Each beat is a second, a
speaker, an English line, and optionally an actor, an animator trigger and an object to switch on.
Chapter one is written in full; the other five carry their opening beats. Voice, actors and objects
are empty strings on purpose - a beat with no actor still says its line, which is what lets the
mission be walked before the assets exist.

## Who starts a stage

`FpsGame.StorySyncCampaign` polls the campaign position and starts the matching stage when it changes,
and cancels the running stage when the campaign stops. Nothing else in the game calls the director, so
a scene reload cannot restart a stage and a checkpoint restore is not overwritten by the boot after it.

## Save and checkpoint

Two saves, and they do different jobs:

- `bl_campaign_ch` - which chapter the story reached. Written on a chapter transition, read on the boot
  that follows the reload onto the next chapter's map.
- `bl_story_stage` / `bl_story_beat` / `bl_story_sec` - where inside the running stage the player was,
  written every 5 s and cleared when a stage ends. A death restores the beat, not the start of the
  mission.

## What is missing

1. The story maps. Every chapter is on a placeholder today.
2. The actors. Every beat's `actorId` is empty until the soldiers are placed, so nothing animates yet.
3. The voice. Every `voiceKey` is empty; the subtitles carry the scene on their own until the lines
   are recorded.
4. The cutscenes between missions. The chapters name `chapter_01`..`chapter_06`, which is the folder
   the cutscene player looks in.

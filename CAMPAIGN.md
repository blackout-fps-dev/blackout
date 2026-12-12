# BLACKOUT: the campaign

A former soldier, his family, and one companion. The deal is simple and it is made in the
first minute of play: he helps find the source of the outbreak, and his family keeps a berth
on the last ship out. He is not a hero and he is not an investigator. He is a man with a
rifle, a radio, and a reason.

Six chapters. Each is three sub-stages with their own checkpoints. The player is a soldier:
he shoots, he moves, he holds ground. The horror is a catastrophe that grows in the
background and is never something he can fight.

## The cold open

Chapter one has no prologue, no title card and no explanation. The game opens with him
already running. His family is not on screen. He learns what he is doing and what he is
paying for from the radio, mid-run, from ANCHOR, not from an officer at a checkpoint and
not on a dock. He does not see his family until the story is over.

## The six chapters

| # | Chapter | Where | What he is after |
|---|---|---|---|
| 1 | The Run | a city street at night | a way out of the city, and the terms of the deal |
| 2 | The Road to Fajr Base | a road checkpoint and a depot | the relay, and the first proof that the source is real |
| 3 | Wadi al-Ramad | a district the army wrote off | a woman who was bitten weeks ago and did not turn |
| 4 | Sarmad | a town that went silent on purpose | why she did not turn |
| 5 | The Dam | the pump station under the dam | the working sample, out of a garrison nobody relieved |
| 6 | The Ship | the lower decks of the last ship | a berth for his family, and a box for everybody else |

The companion is **Muzn**, and there is exactly one of her. She is not a squad and she is
not a second gun the player can spend. She argues, she is usually right about the danger and
wrong about the people, and she is alive at the end: in chapter six she carries the sample
up to the cold room while he goes for his family.

## The radio call

The relief team is four people and a drone, and they are never on screen. They are reached
on the radio, and the call is a real mechanic with a real cost:

- **The delay.** From the call to the first effect is 40–60 seconds of game time. It is not
  a rescue. It is something the player has to survive until.
- **The effect.** One of two things, decided by the mission: covering fire on the ground he
  is standing on, or a route that was blocked opening for ninety seconds.
- **The cost.** The call is loud. Everything within earshot starts moving toward the noise,
  and the wave it brings is bigger than the one it answers. A player who calls early spends
  the chapter's hardest fight on the easiest minute.
- **The limit.** One call per sub-stage, two per chapter. The counter is on the HUD, next to
  the objective, so the player can see what he is spending.

ANCHOR answers every call, and ANCHOR is also the voice in every frame scene. The frame and
the mechanic are the same asset: one voice, one radio, one audio system.

## The numbers

- Stage id is the chapter's OWN number times ten plus the sub-stage: `chapter_01` sub-stage 2
  is 12, `chapter_06` sub-stage 3 is 63. The number comes from the chapter's id, not its
  position in the list, so reordering the campaign never re-keys the stage data.
  `FpsGame.StoryStageIdFor` is the only place that rule lives.
- The objective shapes are the four the game already has: `Assault` (clear a number), `Hold`
  (stand on a point for a time), `Defend` (survive waves), `Extract` (reach the far side).
  The document says what happens; the number of men it takes is one edit in `Campaign.All`.
- The weapon per sub-stage is an index into FpsGame's pack (0 rifle, 1 pistol, 2 SMG,
  3 shotgun, 4 knife, 5 sniper, 6 grease gun). In the campaign the player carries what the
  story hands him. Two sub-stages hand him a pistol because his hands are full: carrying the
  woman in 33, and the last walk on the ship in 63.
- `map` is a placeholder until the story maps land: each chapter plays on the closest map
  that exists today so the structure can be walked end to end. The story map branch changes
  that number and nothing else in this file.

| Stage | Chapter | Map today | Shape | Weapon |
|---|---|---|---|---|
| 11 | 1 The Run | the street (1) | Extract | rifle |
| 12 | 1 The Run | the street (1) | Hold | rifle |
| 13 | 1 The Run | the street (1) | Extract | rifle |
| 21 | 2 The Road to Fajr Base | the depot (10) | Extract | rifle |
| 22 | 2 The Road to Fajr Base | the depot (10) | Hold | shotgun |
| 23 | 2 The Road to Fajr Base | the depot (10) | Extract | rifle |
| 31 | 3 Wadi al-Ramad | the district (13) | Extract | rifle |
| 32 | 3 Wadi al-Ramad | the district (13) | Hold | rifle |
| 33 | 3 Wadi al-Ramad | the district (13) | Extract | pistol |
| 41 | 4 Sarmad | the building (11) | Extract | rifle |
| 42 | 4 Sarmad | the building (11) | Defend | shotgun |
| 43 | 4 Sarmad | the building (11) | Extract | rifle |
| 51 | 5 The Dam | the garage (8) | Extract | rifle |
| 52 | 5 The Dam | the garage (8) | Hold | rifle |
| 53 | 5 The Dam | the garage (8) | Extract | rifle |
| 61 | 6 The Ship | the metro (4) | Extract | rifle |
| 62 | 6 The Ship | the metro (4) | Defend | SMG |
| 63 | 6 The Ship | the metro (4) | Extract | pistol |

## The story data

`Assets/Resources/Story/stages.json` holds the beats, keyed on the stage id. Each beat is a
second, a speaker, an English line, and optionally an actor, an animator trigger and an object
to switch on. All six chapters are written to the same depth here: 18 stages, 136 beats.
Voice, actors and objects are empty strings on purpose: a beat with no actor still says its
line, which is what lets the missions be walked before the assets exist.

Speakers: `RAMI` (the player), `MUZN` (the companion), `ANCHOR` (the relief team on the
radio), `GARRISON` (the sergeant holding the dam, radio only). Nobody else speaks in the
campaign. The woman from the wadi never says a word, the doctor in Sarmad is already dead
when the player arrives, and the dead do not talk.

## Who starts a stage

`FpsGame.StorySyncCampaign` polls the campaign position and starts the matching stage when it
changes, and cancels the running stage when the campaign stops. Nothing else in the game calls
the director, so a scene reload cannot restart a stage and a checkpoint restore is not
overwritten by the boot after it.

## Save and checkpoint

Two saves, and they do different jobs:

- `bl_campaign_ch`: which chapter the story reached. Written on a chapter transition, read
  on the boot that follows the reload onto the next chapter's map.
- `bl_story_stage` / `bl_story_beat` / `bl_story_sec`: where inside the running stage the
  player was, written every 5 s and cleared when a stage ends. A death restores the beat, not
  the start of the mission.

## The dialogue

Every line below is in `stages.json` with its second, so this section is a reading copy, not
a second source. The rule for all of it: a line has to tell you who is speaking, not what is
happening. The squad argues and gets things wrong. Rami answers less than he should.

### Chapter 1: The Run

**Stage 11: Get off the boulevard** (extract; rifle)

- **MUZN**: Left. Left, Rami.
- **RAMI**: I see it.
- **MUZN**: You don't see it. You're looking at your feet.
- **ANCHOR**: Rami. Answer the radio.
- **RAMI**: Busy.
- **ANCHOR**: Then run and listen.
- **MUZN**: Who is that?
- **RAMI**: Later.

**Stage 12: Hold the underpass** (hold, 40s, 8m; rifle)

- **MUZN**: Underpass. Concrete both sides.
- **RAMI**: It's a corridor. Corridors fill.
- **MUZN**: So does the street.
- **ANCHOR**: The street's gone. The underpass is what's left.
- **MUZN**: Forty seconds in a box.
- **RAMI**: Then make them count.
- **MUZN**: I always do. You're the one who counts.

**Stage 13: Reach the pick-up** (extract; rifle)

- **ANCHOR**: Straight on. Two hundred metres. The truck with no lights.
- **MUZN**: And if it isn't there?
- **ANCHOR**: Then you have a decision and no truck.
- **RAMI**: Where's my family?
- **ANCHOR**: Aboard. Nine days of water, and no berth for a man who asks questions.
- **MUZN**: That's the deal?
- **ANCHOR**: That's the deal. Find where it started and the berth is his.
- **RAMI**: Then say the word and stop talking around it.

### Chapter 2: The Road to Fajr Base

**Stage 21: Open the checkpoint gate** (extract; rifle)

- **MUZN**: Checkpoint's empty. Barrier's down.
- **RAMI**: Barrier down means somebody left in a hurry.
- **MUZN**: Or somebody's still here.
- **ANCHOR**: The gate opens from the booth. Nine men came through it two nights ago. None of them came back.
- **MUZN**: Nine.
- **RAMI**: Then nine is what's inside.
- **MUZN**: You say that like it's good news.

**Stage 22: Hold the gate** (hold, 40s, 9m; shotgun)

- **ANCHOR**: Truck's turning. Hold the gate forty seconds.
- **MUZN**: Forty seconds is a long time in a gate.
- **ANCHOR**: It's the time the truck needs.
- **MUZN**: Does she ever answer a question with a plan?
- **RAMI**: I've got a rifle.
- **MUZN**: You've got a shotgun and half a plan.
- **RAMI**: Then stand behind the half.

**Stage 23: Get to the relay** (extract; rifle)

- **ANCHOR**: Relay's on the roof. Twelve metres of aerial and a battery that's dying.
- **RAMI**: How long have I got?
- **ANCHOR**: Long enough to say one thing. Make it the right thing.
- **MUZN**: And after the relay?
- **ANCHOR**: Then you call me, and I bring noise.
- **MUZN**: Noise brings them.
- **ANCHOR**: Yes. That's the price of me. Nobody rides for free.

### Chapter 3: Wadi al-Ramad

**Stage 31: Find the locked house** (extract; rifle)

- **MUZN**: Every door on this street is open. Every one.
- **RAMI**: Except that one.
- **MUZN**: Which means somebody locked it from the inside and stayed.
- **ANCHOR**: The report says this valley was cleared in April.
- **MUZN**: The report's a liar, then.
- **RAMI**: Reports are the last thing to die.
- **MUZN**: You'd know.

**Stage 32: Hold the stairwell** (hold, 45s, 8m; rifle)

- **MUZN**: She's not coming out.
- **RAMI**: She will.
- **MUZN**: Rami. Her arm.
- **RAMI**: I'm looking at it.
- **MUZN**: That's a bite. That's a bite from weeks ago.
- **RAMI**: And she's still standing.
- **MUZN**: That's not possible.
- **RAMI**: Then we're both looking at the same impossible thing. Ask her to walk.

**Stage 33: Carry her to the ridge** (extract; pistol)

- **ANCHOR**: Rami. The orders are the sample, not the woman.
- **RAMI**: She is the sample.
- **ANCHOR**: She's a person with a bite. What's in her arm travels in a cold box. She does not.
- **MUZN**: He's not leaving her.
- **ANCHOR**: I know. That's why I'm telling you now, so it's a choice and not an accident.
- **RAMI**: Noted.
- **ANCHOR**: Say it back to me.
- **RAMI**: You said it. I heard it.

### Chapter 4: Sarmad

**Stage 41: Get into the clinic** (extract; rifle)

- **MUZN**: No lights. No generator. No glass broken.
- **RAMI**: A town that went quiet on purpose.
- **MUZN**: How does a whole town agree to that?
- **RAMI**: They don't. One man decides, and the rest watch him do it.
- **ANCHOR**: Clinic's on the second floor. Whatever they did, they did it there.
- **MUZN**: And if they're still doing it?
- **RAMI**: Then we knock.

**Stage 42: Hold the clinic** (defend, 2 waves; shotgun)

- **MUZN**: Doctor's dead. Two weeks, maybe three.
- **RAMI**: Read what he wrote.
- **MUZN**: 'Subject stopped breathing on the fourth day. Kept him cold. Eleven days and he has not turned.'
- **RAMI**: Cold.
- **MUZN**: There's a page after it. It's just a number. Nine. Over and over.
- **ANCHOR**: Nine is the pump station at the dam. It runs the cold line for half the province.
- **MUZN**: So the answer was in a freezer.
- **RAMI**: The answer's always somewhere stupid.

**Stage 43: Get out before the town wakes** (extract; rifle)

- **MUZN**: They're in the street. Standing. Not moving.
- **RAMI**: Don't shoot.
- **MUZN**: They're not coming at us.
- **RAMI**: Because we're quiet. Walk. Slow.
- **MUZN**: And if one of them makes a sound?
- **RAMI**: Then we run, and we don't stop to shoot.
- **MUZN**: That's the first thing you've said today that I believe.

### Chapter 5: The Dam

**Stage 51: Reach the pump room** (extract; rifle)

- **GARRISON**: This is the dam. Whoever's on this frequency, the line is closed.
- **ANCHOR**: Relief command. Open your gate.
- **GARRISON**: Relief command is nine days late and forty men short. The gate stays shut.
- **MUZN**: They think we're deserters.
- **RAMI**: They're right.
- **MUZN**: That's not funny.
- **RAMI**: I wasn't being funny.

**Stage 52: Hold the pump room** (hold, 50s, 9m; rifle)

- **GARRISON**: You're in my pump room.
- **RAMI**: Yes.
- **GARRISON**: Do you know what happens if I open the spillway?
- **RAMI**: The valley floods.
- **GARRISON**: The valley is full of them. Flooding it buys your ship a week.
- **MUZN**: And the cold line dies with it.
- **GARRISON**: So choose, and choose out loud, because I'm old and I'm tired and I've been choosing alone for nine days.
- **RAMI**: Then we choose together.

**Stage 53: Get to the bridge** (extract; rifle)

- **MUZN**: Box is sealed. She's on her feet.
- **ANCHOR**: Bridge in four minutes or the ship sails without the box.
- **RAMI**: And my family?
- **ANCHOR**: The family's berth is the box. I've said it once and I won't say it again.
- **MUZN**: He knows.
- **ANCHOR**: Good. Then run.
- **MUZN**: She says it like it costs her nothing.
- **RAMI**: Maybe it does.

### Chapter 6: The Ship

**Stage 61: Get below to the cold room** (extract; rifle)

- **MUZN**: They're not letting us below.
- **RAMI**: They will.
- **MUZN**: Rami. Your side.
- **RAMI**: I know what's on my side.
- **MUZN**: Then give me the box.
- **RAMI**: Not yet.
- **MUZN**: Why not?
- **RAMI**: Because if I hand it to you now, they'll let you through and they'll stop looking at me.

**Stage 62: Hold the corridor** (defend, 2 waves; SMG)

- **ANCHOR**: The captain wants the box in the cold room and the decks sealed.
- **RAMI**: The decks have my family on them.
- **ANCHOR**: The decks have eleven hundred people on them, and one of them is bitten. You.
- **MUZN**: Is that true?
- **RAMI**: It's a bite. I'm still talking.
- **ANCHOR**: You have four minutes before I have to tell the captain what I know.
- **MUZN**: Then don't tell him.
- **ANCHOR**: I'm not asking you. I'm telling you what I have to do.

**Stage 63: Get to the deck** (extract; pistol)

- **MUZN**: Go. I'll carry the box.
- **RAMI**: Muzn.
- **MUZN**: You carried it five days. It's my turn, and you've got a family up on that deck.
- **RAMI**: If the door's shut, then what?
- **MUZN**: Then I'll be on the other side of it. Go.
- **ANCHOR**: Rami. Whatever happens in the next minute, I want you to hear me say this. You did the work.
- **RAMI**: That's not what I asked for.
- **ANCHOR**: No. It's what I've got.

## What is missing

1. The story maps. Every chapter is on a placeholder today.
2. The actors. Every beat's `actorId` is empty until the soldiers are placed, so nothing
   animates yet.
3. The voice. Every `voiceKey` is empty; the subtitles carry the scene on their own until the
   lines are recorded. Four voices cover the whole campaign.
4. The radio call. It is specified above and not built: it needs a call button, a delay, a
   noise cost and a per-chapter counter.
5. The frame. `FRAME.md` has it: the cab, the radio, six scenes, one voice.

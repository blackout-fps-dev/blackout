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
| 3 | Wadi al-Ramad | the road and the culvert under it | the doctor, the only man who knows what happened |
| 4 | Sarmad | a town that went silent on purpose | what he knows, and what the vaccine needs |
| 5 | The Dam | the pump station under the dam | the cold line he needs to make it, out of a garrison nobody relieved |
| 6 | The Ship | the lower decks of the last ship | a berth for his family, and the doctor aboard |

The man they are chasing is **Dr. Sarraf**: the virologist who ran the province's serum
programme out of the dam's cold line, and the only man alive who knows what happened and what a
vaccine needs. He is the one new voice, and from chapter three every fact the player learns comes
out of him or out of chasing him.

The companion is **Muzn**, and there is exactly one of her. She is not a squad and she is
not a second gun the player can spend. She argues, she is usually right about the danger and
wrong about the people, and she is alive at the end: in chapter six she carries the sample
up to the cold room while he goes for his family.

## The second path

He can refuse the deal at the end of chapter one. Path B owns two chapters of its own, then
walks into the shared ones: 1, 7, 8, 4, 5, 6. Same six chapters as path A, and the same events
from chapter four on.

The difference between the paths is who sets the terms. In path A they set them: his family
keeps a berth and he works for it. In path B he fights his way out of the city with two
civilians and the doctor out of the culvert, and then he comes back with his own price: my
family and my people live, and then I find your cure. He walks into chapter four holding the
leash, not wearing it, and every word ANCHOR says from there lands differently because of it.

The branch is wired: `Campaign.SetPath(true)` saves one flag (`bl_story_path`), every chapter
carries the id of the chapter after it in `next`, and chapter one is the only one that decides
from the flag, which is why nothing in its dialogue has to say yes. Chapter eight's `next` is
chapter four, so the two paths meet there without a scene.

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
  nothing else: from chapter three the doctor walks with him, so the pistol in 63 is the only change.
- `map` is a placeholder until the story maps land: each chapter plays on the closest map
  that exists today so the structure can be walked end to end. The story map branch changes
  that number and nothing else in this file.

| Stage | Chapter | Map today | Shape | Weapon |
|---|---|---|---|---|
| 11 | 1 The Run | the Ostervik underground (14) | Hold | rifle |
| 12 | 1 The Run | the Ostervik underground (14) | Defend | rifle |
| 13 | 1 The Run | the Ostervik underground (14) | Hold | rifle |
| 21 | 2 The Road to Fajr Base | the depot (10) | Extract | rifle |
| 22 | 2 The Road to Fajr Base | the depot (10) | Hold | shotgun |
| 23 | 2 The Road to Fajr Base | the depot (10) | Extract | rifle |
| 31 | 3 Wadi al-Ramad | the desert road (15) | Hold | rifle |
| 32 | 3 Wadi al-Ramad | the desert road (15) | Hold | rifle |
| 33 | 3 Wadi al-Ramad | the desert road (15) | Extract | rifle |
| 41 | 4 Sarmad | the building (11) | Extract | rifle |
| 42 | 4 Sarmad | the building (11) | Defend | shotgun |
| 43 | 4 Sarmad | the building (11) | Extract | rifle |
| 51 | 5 The Dam | the garage (8) | Extract | rifle |
| 52 | 5 The Dam | the garage (8) | Hold | rifle |
| 53 | 5 The Dam | the garage (8) | Extract | rifle |
| 61 | 6 The Ship | the metro (4) | Extract | rifle |
| 62 | 6 The Ship | the metro (4) | Defend | SMG |
| 63 | 6 The Ship | the metro (4) | Extract | pistol |
| 71 | 7 The Way Out | the street (1) | Extract | rifle |
| 72 | 7 The Way Out | the street (1) | Assault | rifle |
| 73 | 7 The Way Out | the street (1) | Extract | rifle |
| 81 | 8 The Culvert | the desert road (15) | Extract | rifle |
| 82 | 8 The Culvert | the desert road (15) | Hold | rifle |
| 83 | 8 The Culvert | the desert road (15) | Extract | rifle |

## The story data

`Assets/Resources/Story/stages.json` holds the beats, keyed on the stage id. Each beat is a
second, a speaker, an English line, and optionally an actor, an animator trigger and an object
to switch on. All six chapters are written to the same depth here: 24 stages and 192 beats, and
the six frame stages are in the same file with ids 101 to 106, so the cutscene layer can start
one by id without asking the campaign where it is.
Voice, actors and objects are empty strings on purpose: a beat with no actor still says its
line, which is what lets the missions be walked before the assets exist.

Speakers: `RAMI` (the player), `MUZN` (the companion), `ANCHOR` (the relief team on the
radio), `SARRAF` (the doctor), `GARRISON` (the sergeant holding the dam, radio only), `MAN` (the
man behind the door in path B). Nobody else speaks in the
campaign. The doctor is the only new voice, and everything the player learns from chapter three
comes out of him or out of chasing him.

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

**Stage 11: Get down to the ticket hall** (hold, 6s, 6m; rifle)

- **MUZN**: Stairs. Down, down, go.  ·  السلم. انزل، انزل، يلا.
- **RAMI**: I'm going, I'm going.  ·  نازل، نازل.
- **MUZN**: There's more of them on the landing above us. I can hear them on the metal.  ·  في كتير منهم على البسطة اللي فوقنا. سامعهم على الحديد.
- **RAMI**: Yeah. I hear it too.  ·  أيوه. أنا سامعهم كمان.
- **MUZN**: The barrier's down. The ticket line. It's down and there's nobody at it.  ·  البوابات واقعة. خط التذاكر. واقعة ومفيش حد عليها.
- **RAMI**: Then somebody left in a hurry, or somebody's still down there. Give me a second, I need to see where the lock is.  ·  يبقى يا حد مشي مستعجل يا حد لسه تحت. اديني ثانية أشوف القفل فين.
- **MUZN**: Rami. Rami, they're on the stairs.  ·  رامي. رامي، هما على السلم.

**Stage 12: Hold the platform** (defend, 2 waves; rifle)

- **MUZN**: The platform's clear. I think it's clear. I can't see the far end of it.  ·  الرصيف فاضي. أظن فاضي. أنا مش شايفة آخره.
- **RAMI**: How many ways in.  ·  كام مدخل؟
- **MUZN**: Two that I can see. Maybe three, if the tunnel's open.  ·  اتنين شايفاهم. ويمكن تلاتة لو النفق مفتوح.
- **RAMI**: It's open. It's always open, that's the whole problem with these places.  ·  مفتوح. دايمًا مفتوح، دي مشكلة الأماكن دي كلها.
- **MUZN**: The water's on the rails. It's still on the rails, Rami. I can see it moving.  ·  الماية على القضبان. لسه على القضبان يا رامي، أنا شايفة الماية بتتحرك.
- **RAMI**: Then don't touch them. Don't touch the rails and don't stand near them.  ·  يبقى ماتلمسيهاش. ماتلمسيش القضبان وماتقفيش جنبها.
- **MUZN**: And if one of them comes up out of the tunnel?  ·  ولو واحد منهم طلع من النفق؟
- *(silence, no answer)*

**Stage 13: Reach the signal room** (hold, 10s, 6m; rifle)

- **MUZN**: The door's jammed. It's not locked, it's jammed. Something's bent behind it.  ·  الباب مضروب. مش مقفول، مضروب. في حاجة اتلوت وراه.
- **RAMI**: Move. Move out of the way.  ·  ابعدي. ابعدي من قدامه.
- **MUZN**: It's not moving, I've been trying. Rami, wait.  ·  مش بيتحرك، أنا بحاول. رامي، استنى.
- **ANCHOR**: Any station. Any station on this net, come back.  ·  أي محطة. أي محطة على الشبكة دي، ردّوا.
- **MUZN**: Rami.  ·  رامي.
- **RAMI**: Anchor. Anchor, this is Rami. Do you read me, over.  ·  أنكور. أنكور، أنا رامي. تسمعيني؟ انتهى.
- **ANCHOR**: Rami. I read you. Go ahead, over.  ·  رامي. سامعك. اتفضل. انتهى.
- **RAMI**: We're in the signal room, under the station. The radio's been dead down here the whole way. I've got one of you on the line and I need to know what's happening up there, over.  ·  إحنا في أوضة الإشارة، تحت المحطة. اللاسلكي كان ميت هنا طول الطريق. معايا واحد منكم على الخط ومحتاج أعرف إيه اللي بيحصل فوق. انتهى.
- **ANCHOR**: Your family's aboard. They're aboard and they're all right. The ship sails in nine days, and if you find where this started, they keep the berth. Do you read me, over.  ·  عيلتك على السفينة. هما على السفينة وهما كويسين. السفينة بتمشي بعد تسع أيام، ولو عرفت الحكاية بدأت منين، هما بيحتفظوا بالمكان. سامعني؟ انتهى.
- **RAMI**: I read you.  ·  سامعك.

### Chapter 2: The Road to Fajr Base

**Stage 21: Open the checkpoint gate** (extract; rifle)

- **MUZN**: The checkpoint's empty. The barrier's down across the road and there's nobody standing at it.  ·  نقطة التفتيش فاضية. الحاجز واقع على الطريق ومفيش حد واقف عليه.
- **RAMI**: How long has it been down.  ·  واقع من إمتى؟
- **MUZN**: Long enough for the dust to settle on it. Look at the barrier, it's gone grey.  ·  من مدة تخلي التراب يستقر عليه. بص على الحاجز، بقى رمادي.
- **ANCHOR**: The gate opens from the booth. Nine men came through it two nights ago and none of them came back.  ·  البوابة بتتفتح من الكشك. تسع رجالة عدوا منها قبل ليلتين، ولا واحد فيهم رجع.
- **MUZN**: Nine men went through a checkpoint and not one came back, and you're telling us this now.  ·  تسع رجالة عدوا نقطة تفتيش ومحدش رجع، وإنت بتقولنا دلوقتي.
- **ANCHOR**: I'm telling you now because now is when you're standing in front of it.  ·  بقولك دلوقتي عشان دلوقتي إنت واقف قصادها.
- **RAMI**: Then nine is what's inside. Stay behind me and don't touch the barrier.  ·  يبقى جوه تسعة. اقفي ورايا وماتلمسيش الحاجز.

**Stage 22: Hold the gate** (hold, 40s, 9m; shotgun)

- **ANCHOR**: The truck's turning. You need to hold that gate for forty seconds.  ·  العربية بتلف. محتاج تمسك البوابة دي أربعين ثانية.
- **MUZN**: Forty seconds is a long time to stand in a doorway.  ·  أربعين ثانية وقت كتير عشان حد يقف في باب.
- **ANCHOR**: It's the time the truck needs. If the gate closes, it doesn't come back.  ·  دي المدة اللي العربية محتاجاها. لو البوابة اتقفلت، مش هترجع.
- **MUZN**: Does she ever answer a question with a plan, or does she only ever answer with a number.  ·  هي عمرها ردّت على سؤال بخطة، ولا ردّها دايمًا رقم؟
- **RAMI**: I've got a shotgun.  ·  معايا شوزن.
- **MUZN**: You've got a shotgun and half a plan, and I'm standing behind the half.  ·  معاك شوزن ونص خطة، وأنا واقفة ورا النص.
- **RAMI**: Then keep your head down and make the half count.  ·  يبقى خلّي راسك واطي وخلّي النص يسوى حاجة.

**Stage 23: Get to the relay** (extract; rifle)

- **ANCHOR**: The relay's on the roof. Twelve metres of aerial and a battery that's dying, so whatever you say, say it once.  ·  الريلاي على السطح. اتناشر متر سلك وبطارية بتموت، فمهما تقول قوله مرة واحدة.
- **RAMI**: How long have I got.  ·  عندي وقت قد إيه.
- **ANCHOR**: Long enough to say one thing. Make it the thing that matters.  ·  قد ما تقول حاجة واحدة. خليها الحاجة اللي تفرق.
- **MUZN**: And after the relay?  ·  وبعد الريلاي؟
- **ANCHOR**: Then you call me and I bring noise down on that road.  ·  بعدها تندهلي وأنا أنزّل دوشة على الطريق ده.
- **MUZN**: Noise brings them. You know that, and you're still offering it.  ·  الدوشة بتجيبهم. إنت عارفة كده، ولسه بتعرضيها.
- **ANCHOR**: Yes. That's the price of me. Nobody rides for free.  ·  أيوه. ده تمني. محدش بيركب ببلاش.

### Chapter 3: Wadi al-Ramad

**Stage 31: Find the culvert**

- **MUZN**: There's a light down there, under the road. In the culvert, where the water comes through.  ·  في نور تحت، تحت الطريق. في البربخ، من الناحية اللي الماية بتعدي منها.
- **RAMI**: Is it moving.  ·  بيتحرك؟
- **MUZN**: It's moving. Somebody's holding it. Somebody's sat down there holding a light.  ·  بيتحرك. في حد شايله. في حد قاعد هناك وشايل نور في إيده.
- **RAMI**: Then somebody's alive, and if somebody's alive down there they've been down there long enough to be careful about it.  ·  يبقى في حد عايش، ولو في حد عايش هناك يبقى قاعد من مدة كفاية إنه يبقى حريص.
- **MUZN**: The mouth's wired shut. From the inside. Look at it, he's wired himself in.  ·  فم البربخ متسلّك. من جوه. بص عليه، هو اللي سلسل نفسه.
- **RAMI**: Because he doesn't want anything coming in after him. Hey. We're not going to hurt you.  ·  عشان مش عايز حاجة تدخل وراه. إنت. إحنا مش جايين نعملك حاجة.
- **SARRAF**: Go away. Please. Whatever you want, go and want it somewhere else.  ·  امشوا. لو سمحت. أي حاجة إنت عايزها، روح عايزها في مكان تاني.
- **RAMI**: We're not the convoy. Open the wire.  ·  إحنا مش القافلة. افتح السلك.

**Stage 32: Hold the culvert mouth**

- **MUZN**: He's stopped answering. He's sat back down and he's got his hands over his head.  ·  بطّل يرد. قعد تاني وحاطط إيديه على راسه.
- **RAMI**: Doctor. Your name's on the door of the clinic in Sarmad, so either you're the doctor or you're the man who stole his door.  ·  دكتور. اسمك على باب العيادة في سرمد، يعني يا إنت الدكتور يا إنت الراجل اللي سرق بابه.
- **SARRAF**: I'm the doctor. And the clinic is empty, and the town is quiet, and you should not have come here.  ·  أنا الدكتور. والعيادة فاضية، والبلد ساكتة، وكان المفروض ماتجوش هنا.
- **MUZN**: Rami, he's shaking. Look at his hands. He's shaking and I don't think he's eaten in days.  ·  رامي، بيرتجف. بص على إيديه. بيرتجف وأظن مكلش من أيام.
- **RAMI**: How long have you been in there.  ·  قاعد جوه من إمتى.
- **SARRAF**: Four days. Five. The convoy came on the Tuesday morning, they took everything that was cold, and then they left me the road.  ·  أربع أيام. خمسة. القافلة جت صباح التلات، خدوا كل حاجة كانت باردة، وبعدين سابولي الطريق.
- **MUZN**: What did they take.  ·  خدوا إيه.
- **SARRAF**: Everything that was cold. I've said it twice now, so say something back to me.  ·  كل حاجة كانت باردة. قلتها مرتين، فقولوا لي حاجة إنتوا كمان.

**Stage 33: Get him to the ridge**

- **MUZN**: Can you walk.  ·  تقدر تمشي؟
- **SARRAF**: I can walk. I can't walk far, and I can't walk fast, and I'd rather you knew that before we start.  ·  أقدر أمشي. مش أقدر أمشي بعيد، ومش أقدر أمشي بسرعة، وأنا أفضل إنكم تعرفوا ده قبل ما نبدأ.
- **RAMI**: Then we walk slow. The path up, that's the only way off this road.  ·  يبقى نمشي على مهلك. الممشى فوق، ده الطريق الوحيد اللي يطلّع من الطريق ده.
- **SARRAF**: You're going up to the ridge. There's a gun on the ridge, and it's been up there since before the convoy came.  ·  إنتوا طالعين الحرف. في مدفع على الحرف، وهو هناك من قبل ما القافلة تيجي.
- **MUZN**: We know about the gun.  ·  عارفين المدفع.
- **SARRAF**: No. You don't understand what I'm telling you. The gun isn't for us, it's for the road. They put it there to close the road behind them, and if it's still up there then the men who put it there are still down here.  ·  لأ. إنت مش فاهم أنا بقولك إيه. المدفع مش علينا، المدفع على الطريق. حطوه هناك عشان يقفلوا الطريق وراهم، ولو لسه فوق يبقى الرجالة اللي حطوه لسه هنا تحت.
- **RAMI**: Then we go up quiet and we take it from them, or we go up quiet and we don't.  ·  يبقى نطلع ساكتين وناخده منهم، أو نطلع ساكتين ومش ناخده.
- **SARRAF**: You're not listening to me. If that gun is still on the ridge, the convoy is still here.  ·  إنت مش سامعني. لو المدفع ده لسه على الحرف، يبقى القافلة لسه هنا.
- *(silence, no answer)*

### Chapter 4: Sarmad

**Stage 41: Get into the clinic** (extract; rifle)

- **MUZN**: No lights. No generator. No glass broken.  ·  مفيش نور. مفيش مولد. مفيش إزاز مكسور.
- **RAMI**: A town that went quiet on purpose.  ·  بلد سكتت عن قصد.
- **MUZN**: How does a whole town agree to that?  ·  إزاي بلد كلها تتفق على كده؟
- **RAMI**: They don't. One man decides, and the rest watch him do it.  ·  مابيتفقوش. واحد بيقرر، والباقي بيتفرج عليه وهو بيعملها.
- **ANCHOR**: Clinic's on the second floor. Whatever they did, they did it there.  ·  العيادة في الدور التاني. اللي عملوه، عملوه هناك.
- **MUZN**: And if they're still doing it?  ·  ولو لسه بيعملوه؟
- **RAMI**: Then we knock.  ·  يبقى نخبط.

**Stage 42: Hold the clinic** (defend, 2 waves; shotgun)

- **SARRAF**: This is my clinic. I left it in a hurry and I'm not going to apologise for the state of it.  ·  دي عيادتي. سبتها على عجل، ومش هعتذر عن حالتها.
- **RAMI**: Show me what you wrote.  ·  وريني إنت كتبت إيه.
- **SARRAF**: Subject stopped breathing on the fourth day. Kept him cold. Eleven days, and he did not turn.  ·  الحالة بطّلت تتنفس في اليوم الرابع. سيبتها باردة. حداشر يوم، ومقلبتش.
- **RAMI**: Cold.  ·  باردة.
- **MUZN**: There's a page after it. It's just a number. Nine. Over and over.  ·  في صفحة بعدها. مفيش غير رقم. تسعة. مكرر.
- **ANCHOR**: Nine is the pump station at the dam. It runs the cold line for half the province.  ·  تسعة دي محطة الطلمبات عند السد. بتشغّل خط التبريد لنص المحافظة.
- **MUZN**: So the answer was in a freezer.  ·  يبقى الإجابة كانت في تلاجة.
- **RAMI**: The answer's always somewhere stupid.  ·  الإجابة دايمًا في مكان غبي.

**Stage 43: Get out before the town wakes** (extract; rifle)

- **MUZN**: They're in the street. Standing. Not moving.  ·  هما في الشارع. واقفين. مش بيتحركوا.
- **RAMI**: Don't shoot.  ·  ماتضربي.
- **MUZN**: They're not coming at us.  ·  مش جايين علينا.
- **RAMI**: Because we're quiet. Walk. Slow.  ·  عشان إحنا ساكتين. امشي. على مهلك.
- **MUZN**: And if one of them makes a sound?  ·  ولو واحد فيهم طلع صوت؟
- **RAMI**: Then we run, and we don't stop to shoot.  ·  يبقى نجري، ومش نقف نضرب.
- **MUZN**: That's the first thing you've said today that I believe.  ·  ده أول حاجة قلتها النهاردة وأنا مصدقاها.

### Chapter 5: The Dam

**Stage 51: Reach the pump room** (extract; rifle)

- **GARRISON**: This is the dam. Whoever's on this frequency, the line is closed.  ·  ده السد. اللي على التردد ده، الخط مقفول.
- **ANCHOR**: Relief command. Open your gate.  ·  قيادة الإغاثة. افتح البوابة.
- **GARRISON**: Relief command is nine days late and forty men short. The gate stays shut.  ·  قيادة الإغاثة متأخرة تسع أيام وناقصة أربعين راجل. البوابة تفضل مقفولة.
- **MUZN**: They think we're deserters.  ·  هما فاكرينا هربانين.
- **RAMI**: They're right.  ·  هما صح.
- **MUZN**: That's not funny.  ·  ده مش مضحك.
- **RAMI**: I wasn't being funny.  ·  أنا مش بهزر.

**Stage 52: Hold the pump room** (hold, 50s, 9m; rifle)

- **GARRISON**: You're in my pump room.  ·  إنت في أوضة الطلمبات بتاعتي.
- **RAMI**: Yes.  ·  أيوه.
- **GARRISON**: Do you know what happens if I open the spillway?  ·  عارف لو فتحت السد الفرعي بيحصل إيه؟
- **RAMI**: The valley floods.  ·  الوادي بيغرق.
- **GARRISON**: The valley is full of them. Flooding it buys your ship a week.  ·  الوادي مليان منهم. غرقه بيشتري لسفينتك أسبوع.
- **MUZN**: And the cold line dies with it.  ·  وخط التبريد بيموت معاه.
- **GARRISON**: So choose, and choose out loud, because I'm old and I'm tired and I've been choosing alone for nine days.  ·  يبقى اختار، واختار بصوت عالي، عشان أنا عجوز وتعبان وبختار لوحدي من تسع أيام.
- **RAMI**: Then we choose together.  ·  يبقى نختار سوا.

**Stage 53: Get to the bridge** (extract; rifle)

- **MUZN**: The doctor's on his feet. He says he can walk.  ·  الدكتور واقف على رجليه. بيقول يقدر يمشي.
- **ANCHOR**: Bridge in four minutes or the ship sails without the doctor.  ·  الكوبري في أربع دقايق وإلا السفينة تمشي من غير الدكتور.
- **RAMI**: And my family?  ·  وعيلتي؟
- **ANCHOR**: The family's berth is the doctor. I've said it once and I won't say it again.  ·  مكان عيلتك هو الدكتور. قلتاها مرة ومش هقولها تاني.
- **MUZN**: He knows.  ·  هو عارف.
- **ANCHOR**: Good. Then run.  ·  كويس. يبقى اجري.
- **MUZN**: She says it like it costs her nothing.  ·  بتقولها كأنها مش مكلفاها حاجة.
- **RAMI**: Maybe it does.  ·  يمكن مكلفاها.

### Chapter 6: The Ship

**Stage 61: Get below to the cold room** (extract; rifle)

- **MUZN**: They're not letting us below.  ·  مش سايبينا ننزل تحت.
- **RAMI**: They will.  ·  هيسيبوا.
- **MUZN**: Rami. Your side.  ·  رامي. جنبك.
- **RAMI**: I know what's on my side.  ·  أنا عارف اللي في جنبي.
- **MUZN**: Then let me get him below.  ·  يبقى سيبيني أنزّله.
- **RAMI**: Not yet.  ·  مش دلوقتي.
- **MUZN**: Why not?  ·  ليه لأ؟
- **RAMI**: Because if I hand it to you now, they'll let you through and they'll stop looking at me.  ·  عشان لو دويتهولك دلوقتي، هيسيبوك تعدي وهيبطلوا يبصوا عليّا.

**Stage 62: Hold the corridor** (defend, 2 waves; SMG)

- **ANCHOR**: The captain wants the doctor in the cold room and the decks sealed.  ·  القبطان عايز الدكتور في الأوضة الباردة والأدوار تتقفل.
- **RAMI**: The decks have my family on them.  ·  الأدوار فيها عيلتي.
- **ANCHOR**: The decks have eleven hundred people on them, and one of them is bitten. You.  ·  الأدوار فيها ألف ومية واحد، وواحد فيهم متعوّض. إنت.
- **MUZN**: Is that true?  ·  ده صح؟
- **RAMI**: It's a bite. I'm still talking.  ·  دي عضة. وأنا لسه بتكلم.
- **ANCHOR**: You have four minutes before I have to tell the captain what I know.  ·  عندك أربع دقايق قبل ما أضطر أقول للقبطان اللي أنا عارفه.
- **MUZN**: Then don't tell him.  ·  يبقى متقولوش.
- **ANCHOR**: I'm not asking you. I'm telling you what I have to do.  ·  أنا مش بسألك. أنا بقولك اللي لازم أعمله.

**Stage 63: Get to the deck** (extract; pistol)

- **MUZN**: Go. I'll get him to the cold room.  ·  روح. أنا هوصّله الأوضة الباردة.
- **RAMI**: Muzn.  ·  مزن.
- **MUZN**: You got him out of that culvert. It's my turn, and you've got a family up on that deck.  ·  إنت طلّعته من البربخ ده. دوري، وإنت عندك عيلة على السطح ده.
- **RAMI**: If the door's shut, then what?  ·  لو الباب مقفول،
- **MUZN**: Then I'll be on the other side of it. Go.  ·  يبقى أكون في الناحية التانية منه. روح.
- **ANCHOR**: Rami. Whatever happens in the next minute, I want you to hear me say this. You did the work.  ·  رامي. مهما يحصل في الدقيقة الجاية، عايزك تسمعني بقول ده. إنت عملت الشغل.
- **RAMI**: That's not what I asked for.  ·  ده مش اللي طلبته.
- **ANCHOR**: No. It's what I've got.  ·  لأ. ده اللي عندي.

### Path B, chapter 7: The Way Out

**Stage 71: Get to the cordon** (extract; rifle)

- **ANCHOR**: Rami. Answer the radio. Over.  ·  رامي. رد على اللاسلكي. انتهى.
- **MUZN**: She's not going to stop.  ·  مش هتبطّل.
- **RAMI**: Let her talk.  ·  سيبها تتكلم.
- **ANCHOR**: The ship sails at dawn. If you're not on the quay, the berth goes to somebody else.  ·  السفينة بتمشي الفجر. لو مش على الرصيف، المكان بيروح لحد تاني.
- **RAMI**: Anchor.  ·  أنكور.
- **ANCHOR**: Go ahead. Over.  ·  اتفضل. انتهى.
- **RAMI**: We're not coming.  ·  إحنا مش جايين.
- **MUZN**: Rami.  ·  رامي.

**Stage 72: Break the cordon** (assault; rifle)

- **MUZN**: Cordon's a wall of cars and a wire.  ·  الحاجز عربيات وسلك.
- **RAMI**: And a gap.  ·  وفيه فتحة.
- **MUZN**: Where.  ·  فين.
- **RAMI**: There. The bus.  ·  هناك. الأتوبيس.
- **MUZN**: That's not a gap, that's a wall.  ·  دي مش فتحة، دي حيطة.
- **RAMI**: It's a gap. Move.  ·  دي فتحة. اتحركي.
- **MUZN**: Rami. How many.  ·  رامي. كام واحد.
- **RAMI**: Twelve. Maybe.  ·  اتناشر. يمكن.

**Stage 73: Get through the gap** (extract; rifle)

- **MUZN**: Through. Go, go.  ·  عدّينا. روح، روح.
- **RAMI**: Up. On the bus.  ·  فوق. على الأتوبيس.
- **MUZN**: Rami. The door.  ·  رامي. الباب.
- **RAMI**: I see it.  ·  شايفه.
- **MAN**: Who's out there.  ·  مين بره.
- **RAMI**: Open it.  ·  افتح.
- **MAN**: There's two of us. My sister can't run.  ·  إحنا اتنين. أختي مش بتجري.
- **RAMI**: Then she walks. Open it.  ·  يبقى تمشي. افتح.
- *(silence, no answer)*

### Path B, chapter 8: The Culvert

**Stage 81: Get them down the road** (extract; rifle)

- **MUZN**: The road's the only way out and the road's the wrong way.  ·  الطريق هو المخرج الوحيد والطريق هو الغلط.
- **RAMI**: It's the way we came in.  ·  هو الطريق اللي دخلنا منه.
- **MAN**: We can't go back. There's nothing back there.  ·  مش هنرجع. مفيش حاجة هناك.
- **RAMI**: There's nothing forward either, but forward is closer to the water.  ·  ومفيش حاجة قدامنا كمان، بس قدامنا أقرب للماية.
- **MAN**: My sister needs to sit down.  ·  أختي محتاجة تقعد.
- **MUZN**: Rami. The culvert. There's a light in it.  ·  رامي. البربخ. في نور جواه.
- **RAMI**: Then somebody's alive down there, and alive is what we need.  ·  يبقى في حد عايش هناك، وإحنا محتاجين عايش.
- *(silence, no answer)*

**Stage 82: Hold the culvert while it opens** (hold, 45s, 8m; rifle)

- **MUZN**: It's wired shut. From the inside.  ·  متسلّك من جوه.
- **RAMI**: Then there's a man in there who did it himself.  ·  يبقى في راجل جوه عملها بنفسه.
- **MAN**: Doctor? It's me. From the market.  ·  دكتور؟ أنا. من السوق.
- **SARRAF**: Go away. All of you, go away.  ·  امشوا. كلكم، امشوا.
- **RAMI**: Doctor. We're not the convoy.  ·  دكتور. إحنا مش القافلة.
- **SARRAF**: That's what the convoy said.  ·  ده نفس اللي القافلة قالته.
- **MUZN**: Rami. The road behind us.  ·  رامي. الطريق ورانا.
- **RAMI**: Open it, or they'll open it for you.  ·  افتح، وإلا هيفتحوه هما.

**Stage 83: Get him out, then make the call** (extract; rifle)

- **SARRAF**: I can walk. I can't walk far.  ·  أقدر أمشي. مش أقدر أمشي كتير.
- **RAMI**: Then you walk slow.  ·  يبقى تمشي على مهلك.
- **MUZN**: Rami. He's got nothing. No water, no bag, nothing.  ·  رامي. معاه ولا حاجة. مفيش ماية، مفيش شنطة، ولا حاجة.
- **SARRAF**: They took everything. That's why I'm alive.  ·  خدوا كل حاجة. عشان كده أنا عايش.
- **RAMI**: Who took it?  ·  مين خدها؟
- **SARRAF**: The convoy. And they'll come back for the rest when they work out what they left.  ·  القافلة. وهيرجعوا للباقي لما يعرفوا هما سابوا إيه.
- **MUZN**: Where are we taking him.  ·  هنوديه فين.
- **RAMI**: Nowhere yet.  ·  مش عارف.
- **RAMI**: Anchor. Anchor, this is Rami. Do you read. Over.  ·  أنكور. أنكور، أنا رامي. تسمعيني؟ انتهى.
- **ANCHOR**: Rami. I read you. Go ahead. Over.  ·  رامي. سامعك. اتفضل. انتهى.
- **RAMI**: I've got the doctor out of the wadi. The one your people have been looking for. You want him, my family stays on the ship and the people with me walk on. All of them. Over.  ·  معايا الدكتور طالع من الوادي. اللي ناسكم بيدوروا عليه. عايزينه؟ عيلتي تفضل على السفينة والناس اللي معايا يركبوا معايا. كلهم. انتهى.

## The frame: the cab

Six stages, ids 101 to 106, one after each chapter. Same schema as the missions, so the cutscene
layer starts one by id. The camera never leaves the cab, the light never changes, and the only
voice is ANCHOR's. `FRAME.md` has the scene description; this is the data it plays.

**Stage 101: They're aboard** (40s)

- **ANCHOR**: They're aboard. Your wife asked me for your name twice.  ·  إنتوا على السفينة. مراتك سألت عن اسمك مرتين.
- **RAMI**: And?  ·  وبعدين؟
- **ANCHOR**: I gave it to her twice.  ·  قلتهولها مرتين.
- **ANCHOR**: Nine days of water. After that the ship is a boat with too many people on it.  ·  تسع أيام ماية. بعد كده السفينة تبقى مركب فيها ناس أكتر من طاقتها.
- **RAMI**: Then I'd better be quick.  ·  يبقى الأحسن أستعجل.
- **ANCHOR**: That's the first thing you've said that I believe.  ·  ده أول كلام منك أنا مصدقاه.

**Stage 102: Four people and a drone** (30s)

- **ANCHOR**: The team is four people and a drone.  ·  الفريق أربعة ودْرون.
- **ANCHOR**: When you call, we come, and everything in that valley hears us come.  ·  لما تنده، إحنا بنيجي، وكل اللي في الوادي ده بيسمعنا بنيجي.
- **RAMI**: Then I'll call once.  ·  يبقى هنده مرة واحدة.
- **ANCHOR**: Call twice if you have to. I'd rather lose the valley than lose the man in it.  ·  نده مرتين لو لازم. أنا أفضل أخسر الوادي من أخسر الراجل اللي جواه.
- **RAMI**: Don't say that to me.  ·  متقوليش الكلام ده ليّا.
- **ANCHOR**: I'm saying it so you'll call.  ·  بقوله عشان تنده.

**Stage 103: Don't let him talk** (35s)

- **ANCHOR**: Command asked me for his name.  ·  القيادة سألتني عن اسمه.
- **RAMI**: What did you tell them?  ·  قلتيلهم إيه؟
- **ANCHOR**: I told them he's a doctor, he's alive, and that's all I know.  ·  قلت إنه دكتور وإنه عايش، وده كل اللي أنا عارفه.
- **RAMI**: And what did they say?  ·  وهما قالوا إيه؟
- **ANCHOR**: They said bring him in, and don't let him talk to anybody on the way.  ·  قالوا هاته، وماتسيبيهوش يتكلم مع حد في الطريق.
- **RAMI**: That's not the same as keeping him alive.  ·  ده مش نفس إنه يفضل عايش.
- **ANCHOR**: No. It isn't.  ·  لأ. مش نفس الحاجة.

**Stage 104: Since the stairs** (38s)

- **ANCHOR**: Nine is the pump station under the dam. It runs the cold line for half the province.  ·  تسعة دي محطة الطلمبات تحت السد. بتشغّل خط التبريد لنص المحافظة.
- **RAMI**: You told me the source was a rumour.  ·  إنت قلتلي المصدر كلام.
- **ANCHOR**: I was told it was a rumour. I've been telling you what I was told.  ·  أنا اتقاللي كلام. وأنا بقولك اللي اتقاللي.
- **RAMI**: Say the next part.  ·  قول الجزء اللي بعده.
- **ANCHOR**: The next part is that I've got a dead doctor's handwriting in front of me and a living one in your back seat, and I have to send both to a captain who is going to ask me why.  ·  الجزء اللي بعده إن قدامي خط دكتور ميت وواحد حي في الكنبة الورا، ولازم أبعت الاتنين لقبطان هيسألني ليه.
- **RAMI**: Then lie to him.  ·  يبقى اكدب عليه.
- **ANCHOR**: I've been lying to him since the stairs.  ·  أنا بكدب عليه من السلم.

**Stage 105: Write what happened** (42s)

- **ANCHOR**: The garrison's off the air.  ·  الحامية خرجت من الإرسال.
- **ANCHOR**: The sergeant's last transmission was your name and a number.  ·  آخر إرسال من الرقيب كان اسمك ورقم.
- **RAMI**: What number?  ·  رقم إيه؟
- **ANCHOR**: The spillway. He wanted it on the record that somebody else opened it.  ·  السد الفرعي. كان عايز يفضل مكتوب إن حد تاني اللي فتحه.
- **RAMI**: Somebody else did.  ·  حد تاني فعلاً فتحه.
- **ANCHOR**: That's what I'll write.  ·  ده اللي هكتبه.
- **RAMI**: Write what happened.  ·  اكتب اللي حصل.
- **ANCHOR**: I write what gets the doctor on the ship. Those were the same sentence until tonight.  ·  أنا بكتب اللي يوصّل الدكتور للسفينة. الجملتين كانوا نفس الجملة لحد الليلة.

**Stage 111: The radio stays quiet** (20s)

- **MUZN**: Rami. The radio.  ·  رامي. الراديو.
- ****:   ·  

**Stage 112: The terms** (40s)

- **ANCHOR**: Rami. Do you read. Over.  ·  رامي. تسمعني؟ انتهى.
- **RAMI**: I read you. Over.  ·  سامعك. انتهى.
- **ANCHOR**: Say your terms. Once, on the record. Over.  ·  قول شروطك. مرة واحدة، على التسجيل. انتهى.
- **RAMI**: My family stays on the ship. The two I'm bringing walk on with me. The doctor walks on with me. Then I find your cure. Over.  ·  عيلتي تفضل على السفينة. الاتنين اللي معايا يركبوا معايا. الست تعيش. وبعدها أدور على الدوا بتاعكم. انتهى.
- **ANCHOR**: The doctor is not mine to promise. The rest I can do. Over.  ·  الست مش في إيدي أوعد بيها. الباقي أقدر أعمله. انتهى.
- **RAMI**: Then do the rest. I'll start walking. Over.  ·  يبقى اعمل الباقي. أنا هبدأ أمشي. انتهى.
- **ANCHOR**: Done. Rami. Off the record.  ·  اتعمل. رامي. بره التسجيل.
- **RAMI**: Go ahead.  ·  اتفضل.
- **ANCHOR**: You should have taken the berth.  ·  كان المفروض تاخد المكان.
- **RAMI**: No.  ·  لأ.

**Stage 106: The gangway** (60s)

- **ANCHOR**: The doctor's in the cold room. The captain signed for him himself.  ·  الدكتور في الأوضة الباردة. القبطان وقّع عليه بنفسه.
- **RAMI**: And my family?  ·  وعيلتي؟
- **ANCHOR**: On the deck. Your wife's been standing at the rail since the lights came on.  ·  على السطح. مراتك واقفة على السور من ساعة ما النور نور.
  - path B: On the deck. Your wife, and the two you brought up with you.  ·  على السطح. مراتك والاتنين اللي طلعت بيهم.
- **RAMI**: There's a man at the gangway with a list.  ·  في راجل على السلم معاه ورقة.
- **ANCHOR**: There is. You're not on it, and the ramp goes up in a minute.  ·  أيوه. وإنت مش عليها، والسلم بيتشال بعد دقيقة.
- **RAMI**: You told him about the bite.  ·  إنت قلتيله على العضة.
- **ANCHOR**: I told him what I had to. He wants you off this ship and he wants it quiet.  ·  قلتله اللي كان لازم أقوله. عايزك تنزل من السفينة وعايزها تبقى ساكتة.
- **RAMI**: And the doctor stays.  ·  والدكتور يفضل.
- **ANCHOR**: The doctor stays. The doctor was never the problem. Whatever you're going to do, do it now and say it out loud, because I have to write it down.  ·  الدكتور يفضل. الدكتور عمره ما كان المشكلة. اللي هتعمله اعمله دلوقتي وقوله بصوت عالي، عشان أنا لازم أكتبه.
- **the question.** The stage stops here and the player answers. The three answers are the three endings.

## The ending: the player chooses it

The ending is not a sum of how he played. It is one question, asked in the last scene, at the
gangway, and the player answers it there. Three answers, three different scenes, and the first
answer stands: `EpilogueChoice.Choose` refuses a second one, so the ending cannot be re-rolled at
the last second.

| # | The answer | What it costs him |
|---|---|---|
| A | I'll get off the ship. Let them sail. | the berth. He keeps the deal and loses the place on it |
| B | I'm coming up, and I'll say it on the ship's channel. | the hiding. Eleven hundred people hear what he is |
| C | I'm coming up. Say nothing about the bite. | the truth, told to everyone he loves |

Each ending is its own four-shot scene in `Assets/Resources/Cinematics/epilogue.json`, keyed `A`,
`B` and `C`, with its own four lines and its own closing image. The words are in `epilogue.json`
under the same voice keys the rest of the campaign uses (121, 122 and 123), so they record the same
way every other line does.

How it is wired, end to end:

1. Stage 106's last beat carries `choiceId: "epilogue"` and the three labels, English and Arabic.
   The director fires it, sets `AwaitingChoice`, and stops: no clock, no queued line, no next beat.
2. The host draws the three labels (English on the button, Arabic under it) and nothing else can
   move the scene forward, so the question cannot be walked past.
3. The answer goes to `EpilogueChoice.Choose(n)`, which saves `bl_epilogue_choice`, and then to
   `EpilogueChoice.PlayChosen()`, which plays that ending's shots.
4. `bl_epilogue_choice` is the only thing the ending depends on. No counter, no kill count, no
   path flag: path A and path B reach the same question.

## The language

The game is spoken in **English** and captioned in **Egyptian Arabic underneath it**. Every line in
`stages.json` and in `epilogue.json` carries both: `lineEn` is what the voice records, `lineAr` is
the caption that sits under it on the same bar. A player who wants one language alone can still
have it in settings (English only, or Arabic only), but the default presentation is the two
together, English first.

Anything built on the assumption that the Arabic line is the spoken one is provisional:

- **The hold time.** The director's fallback hold used to count words in the Arabic line. It now
  counts the English line, and every beat carries its own measured `holdSeconds` on top of that.
  Anything timed off an Arabic word count before that change was provisional.
- **The cutscene package** (`chapter_01.json` to `chapter_06.json` and `vo_manifest.json`). It is
  written in Arabic only, with `lineEn` empty on every shot, and it is written for a different cast
  (Karim, Adam, Amr, Shawky) than the campaign has. It is provisional until it is rewritten for
  Rami, Muzn, ANCHOR and Sarraf with English lines and Arabic captions.
- **The three endings.** They were Arabic only, with no English line and the same older cast. They
  are rewritten: English lines, Egyptian captions, current cast.

## What is missing

1. The story maps. Every chapter is on a placeholder today.
2. The actors. Every beat's `actorId` is empty until the soldiers are placed, so nothing
   animates yet.
3. The voice. Every `voiceKey` is empty; the subtitles carry the scene on their own until the
   lines are recorded. Four voices cover the whole campaign.
4. The radio call. It is specified above and not built: it needs a call button, a delay, a
   noise cost and a per-chapter counter.
5. The frame. `FRAME.md` has it: the cab, the radio, one voice, and eight stages: six on
   path A, 111 and 112 on path B, and one beat of 106 that says different words on each.
6. The voice for the three endings. Twelve lines, keys 121 to 123, in `VOICE_SHEET.md` with the rest.
   The endings' scenes exist and play with subtitles until the lines are recorded.

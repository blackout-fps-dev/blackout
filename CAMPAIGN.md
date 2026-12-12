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

## The second path

He can refuse the deal at the end of chapter one. Path B owns two chapters of its own, then
walks into the shared ones: 1, 7, 8, 4, 5, 6. Same six chapters as path A, and the same events
from chapter four on.

The difference between the paths is who sets the terms. In path A they set them: his family
keeps a berth and he works for it. In path B he fights his way out of the city with two
civilians and the woman from the locked house, and then he comes back with his own price: my
family and my people live, and then I find your cure. He walks into chapter four holding the
leash, not wearing it, and every word ANCHOR says from there lands differently because of it.

The branch is wired: `Campaign.SetPath(true)` saves one flag (`bl_story_path`), every chapter
carries the id of the chapter after it in `next`, and chapter one is the only one that decides
from the flag, which is why nothing in its dialogue has to say yes. Chapter eight's `next` is
chapter four, so the two paths meet there without a scene.

## The box

From the culvert in chapter three he carries a cold box: a field medic's lockbox and notebook, and
later the serum stock out of the dam's cold line. It is the plot object now, and it is a clock, not
a person: the box holds a temperature and it runs out.

It is never a babysitting mechanic. He carries it, it ticks, the HUD shows what is left of it, and
that is all. It does not slow him down, it does not make him walk carefully, and it never takes a
hand off the rifle. If the box needs pressure, the pressure goes on the objective's clock, not on
the player's movement.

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
| 11 | 1 The Run | the Ostervik underground (14) | Hold | rifle |
| 12 | 1 The Run | the Ostervik underground (14) | Defend | rifle |
| 13 | 1 The Run | the Ostervik underground (14) | Hold | rifle |
| 21 | 2 The Road to Fajr Base | the depot (10) | Extract | rifle |
| 22 | 2 The Road to Fajr Base | the depot (10) | Hold | shotgun |
| 23 | 2 The Road to Fajr Base | the depot (10) | Extract | rifle |
| 31 | 3 Wadi al-Ramad | the desert road (15) | Hold | rifle |
| 32 | 3 Wadi al-Ramad | the desert road (15) | Hold | rifle |
| 33 | 3 Wadi al-Ramad | the desert road (15) | Extract | pistol |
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
| 81 | 8 The Locked House | the district (13) | Extract | rifle |
| 82 | 8 The Locked House | the district (13) | Hold | rifle |
| 83 | 8 The Locked House | the district (13) | Extract | pistol |

## The story data

`Assets/Resources/Story/stages.json` holds the beats, keyed on the stage id. Each beat is a
second, a speaker, an English line, and optionally an actor, an animator trigger and an object
to switch on. All six chapters are written to the same depth here: 24 stages and 191 beats, and
the six frame stages are in the same file with ids 101 to 106, so the cutscene layer can start
one by id without asking the campaign where it is.
Voice, actors and objects are empty strings on purpose: a beat with no actor still says its
line, which is what lets the missions be walked before the assets exist.

Speakers: `RAMI` (the player), `MUZN` (the companion), `ANCHOR` (the relief team on the
radio), `GARRISON` (the sergeant holding the dam, radio only), `MAN` (the man behind the door
in path B). Nobody else speaks in the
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

- **MUZN**: Checkpoint's empty. Barrier's down.  ·  نقطة التفتيش فاضية. الحاجز واقع.
- **RAMI**: Barrier down means somebody left in a hurry.  ·  الحاجز واقع معناه حد مشي مستعجل.
- **MUZN**: Or somebody's still here.  ·  أو معناه حد لسه هنا.
- **ANCHOR**: The gate opens from the booth. Nine men came through it two nights ago. None of them came back.  ·  البوابة بتتفتح من الكشك. تسع رجالة عدوا منها قبل ليلتين. ولا واحد فيهم رجع.
- **MUZN**: Nine.  ·  تسعة.
- **RAMI**: Then nine is what's inside.  ·  يبقى جوه تسعة.
- **MUZN**: You say that like it's good news.  ·  إنت بتقولها كأنها خبر حلو.

**Stage 22: Hold the gate** (hold, 40s, 9m; shotgun)

- **ANCHOR**: Truck's turning. Hold the gate forty seconds.  ·  العربية بتلف. امسك البوابة أربعين ثانية.
- **MUZN**: Forty seconds is a long time in a gate.  ·  أربعين ثانية في بوابة دي كتير.
- **ANCHOR**: It's the time the truck needs.  ·  دي المدة اللي العربية محتاجاها.
- **MUZN**: Does she ever answer a question with a plan?  ·  هي عمرها ردّت على سؤال بخطة؟
- **RAMI**: I've got a rifle.  ·  أنا معايا بندقية.
- **MUZN**: You've got a shotgun and half a plan.  ·  معاك شوزن ونص خطة.
- **RAMI**: Then stand behind the half.  ·  يبقى قفي ورا النص.

**Stage 23: Get to the relay** (extract; rifle)

- **ANCHOR**: Relay's on the roof. Twelve metres of aerial and a battery that's dying.  ·  الريلاي على السطح. اتناشر متر سلك وبطارية بتموت.
- **RAMI**: How long have I got?  ·  عندي وقت قد إيه؟
- **ANCHOR**: Long enough to say one thing. Make it the right thing.  ·  قد ما تقول حاجة واحدة. خليها الحاجة الصح.
- **MUZN**: And after the relay?  ·  وبعد الريلاي؟
- **ANCHOR**: Then you call me, and I bring noise.  ·  بعدها تندهلي، وأنا أجيب دوشة.
- **MUZN**: Noise brings them.  ·  الدوشة بتجيبهم.
- **ANCHOR**: Yes. That's the price of me. Nobody rides for free.  ·  أيوه. ده تمني. محدش بيركب ببلاش.

### Chapter 3: Wadi al-Ramad

**Stage 31: Find the culvert** (hold, 8s, 6m; rifle)

- **MUZN**: Road's empty.  ·  الطريق فاضي.
- **RAMI**: Yeah.  ·  أيوه.
- **MUZN**: Empty since when.  ·  فاضي من إمتى.
- **RAMI**: The convoy came through here. Tracks are still wet.  ·  القافلة عدت من هنا. الكاوتش لسه مبلول.
- **MUZN**: Rami. The culvert.  ·  رامي. البربخ.
- **RAMI**: I see it.  ·  شايفه.
- **MUZN**: Somebody's got it closed.  ·  في حد قافله.
- **RAMI**: Then open it.  ·  يبقى نفتحه.

**Stage 32: Hold the culvert mouth** (hold, 45s, 8m; rifle)

- **MUZN**: It's wired shut. From the inside.  ·  متسلّك من جوه.
- **RAMI**: Cut it.  ·  اقطعيه.
- **MUZN**: Rami. There's a woman in there.  ·  رامي. في ست جوه.
- **RAMI**: Is she moving.  ·  بتتحرك؟
- **MUZN**: She's sitting. She's looking at me.  ·  قاعدة. بتبصلي.
- **RAMI**: Tell her to come out.  ·  قوليلها تطلع.
- **MUZN**: She's not coming out.  ·  مش طالعة.
- **RAMI**: Then I'm going in.  ·  يبقى أنا داخل.

**Stage 33: Get her to the ridge** (extract; pistol)

- **MUZN**: Her arm.  ·  دراعها.
- **RAMI**: I see it.  ·  شايف.
- **MUZN**: That's old. Weeks.  ·  دي قديمة. أسابيع.
- **RAMI**: Help me get her up.  ·  ساعديني أشيلها.
- **MUZN**: The path. Up. That's the only way out of here.  ·  الممشى. فوق. ده الطريق الوحيد من هنا.
- **RAMI**: Go. I've got her.  ·  امشي. أنا شايلها.
- **MUZN**: Rami. The gun on the ridge.  ·  رامي. المدافع على الحرف.
- **RAMI**: Then we go up quiet.  ·  يبقى نطلع ساكتين.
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

- **MUZN**: Doctor's dead. Two weeks, maybe three.  ·  الدكتور ميت. أسبوعين، تلاتة.
- **RAMI**: Read what he wrote.  ·  اقري اللي كتبه.
- **MUZN**: 'Subject stopped breathing on the fourth day. Kept him cold. Eleven days and he has not turned.'  ·  «الحالة بطّلت تتنفس في اليوم الرابع. سيبتها باردة. حداشر يوم ومقلبتش.»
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

- **MUZN**: Box is sealed. She's on her feet.  ·  الصندوق مقفول. وهي واقفة على رجليها.
- **ANCHOR**: Bridge in four minutes or the ship sails without the box.  ·  الكوبري في أربع دقايق وإلا السفينة تمشي من غير الصندوق.
- **RAMI**: And my family?  ·  وعيلتي؟
- **ANCHOR**: The family's berth is the box. I've said it once and I won't say it again.  ·  مكان عيلتك هو الصندوق. قلتاها مرة ومش هقولها تاني.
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
- **MUZN**: Then give me the box.  ·  يبقى اديني الصندوق.
- **RAMI**: Not yet.  ·  مش دلوقتي.
- **MUZN**: Why not?  ·  ليه لأ؟
- **RAMI**: Because if I hand it to you now, they'll let you through and they'll stop looking at me.  ·  عشان لو دويتهولك دلوقتي، هيسيبوك تعدي وهيبطلوا يبصوا عليّا.

**Stage 62: Hold the corridor** (defend, 2 waves; SMG)

- **ANCHOR**: The captain wants the box in the cold room and the decks sealed.  ·  القبطان عايز الصندوق في الأوضة الباردة والأدوار تتقفل.
- **RAMI**: The decks have my family on them.  ·  الأدوار فيها عيلتي.
- **ANCHOR**: The decks have eleven hundred people on them, and one of them is bitten. You.  ·  الأدوار فيها ألف ومية واحد، وواحد فيهم متعوّض. إنت.
- **MUZN**: Is that true?  ·  ده صح؟
- **RAMI**: It's a bite. I'm still talking.  ·  دي عضة. وأنا لسه بتكلم.
- **ANCHOR**: You have four minutes before I have to tell the captain what I know.  ·  عندك أربع دقايق قبل ما أضطر أقول للقبطان اللي أنا عارفه.
- **MUZN**: Then don't tell him.  ·  يبقى متقولوش.
- **ANCHOR**: I'm not asking you. I'm telling you what I have to do.  ·  أنا مش بسألك. أنا بقولك اللي لازم أعمله.

**Stage 63: Get to the deck** (extract; pistol)

- **MUZN**: Go. I'll carry the box.  ·  روح. أنا هشيل الصندوق.
- **RAMI**: Muzn.  ·  مزن.
- **MUZN**: You carried it five days. It's my turn, and you've got a family up on that deck.  ·  إنت شلته خمس أيام. دوري، وإنت عندك عيلة على السطح ده.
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

### Path B, chapter 8: The Locked House

**Stage 81: Get them across the district** (extract; rifle)

- **MUZN**: She's stopping again.  ·  بتقف تاني.
- **RAMI**: Then we stop.  ·  يبقى نقف.
- **MUZN**: Rami. We stop, we don't get out.  ·  رامي. نقف، مش هنطلع.
- **MAN**: She needs a minute.  ·  محتاجة دقيقة.
- **RAMI**: She gets a minute.  ·  تاخد دقيقة.
- **MUZN**: They're on the road behind us.  ·  هما على الطريق ورانا.
- **RAMI**: Then a minute is what we've got.  ·  يبقى الدقيقة دي كل اللي عندنا.
- *(silence, no answer)*

**Stage 82: Hold the house while the door opens** (hold, 45s, 7m; rifle)

- **MUZN**: That one. Three bolts.  ·  ده. تلات حزقات.
- **RAMI**: Open it.  ·  افتحيه.
- **MUZN**: It's not the bolts. Something's pushed against it.  ·  مش الحزقات. في حاجة مزنوقة وراه.
- **RAMI**: Move.  ·  ابعدي.
- **MUZN**: Rami. There's a woman.  ·  رامي. في ست.
- **RAMI**: Is she moving.  ·  بتتحرك؟
- **MUZN**: No.  ·  لأ.
- *(silence, no answer)*

**Stage 83: Get her out, then make the call** (extract; pistol)

- **MUZN**: Her arm.  ·  دراعها.
- **RAMI**: I see it.  ·  شايف.
- **MUZN**: That's weeks old.  ·  دي من أسابيع.
- **RAMI**: Help me get her up.  ·  ساعديني أشيلها.
- **MUZN**: Where are we taking her.  ·  هنوديها فين.
- **RAMI**: Nowhere yet.  ·  مش عارف.
- **ANCHOR**: Rami. Do you read. Over.  ·  رامي. تسمعني؟ انتهى.
- **RAMI**: Anchor. There's a woman here. Bitten. Weeks ago. She hasn't turned.  ·  أنكور. معايا ست. متعوّضة. من أسابيع. ومقلبتش.
- **ANCHOR**: Say that again. Over.  ·  قول تاني. انتهى.
- **RAMI**: She hasn't turned. You want her, you take my family and the people with me. All of them. Over.  ·  مقلبتش. عايزينها؟ تاخد عيلتي والناس اللي معايا. كلهم. انتهى.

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

**Stage 103: I didn't weigh her** (35s)

- **ANCHOR**: Command asked me for her weight.  ·  القيادة سألتني عن وزنها.
- **RAMI**: What did you tell them?  ·  قلتيلهم إيه؟
- **ANCHOR**: I told them I didn't weigh her.  ·  قلت مش وزنتها.
- **RAMI**: And what did they say?  ·  وهما قالوا إيه؟
- **ANCHOR**: They said weigh her.  ·  قالوا وزّنها.
- **RAMI**: Then I'm not bringing her to you.  ·  يبقى مش جايبها ليكم.
- **ANCHOR**: You're bringing her to the ship. That's not the same thing, and you know it, or you'd have hung up.  ·  إنت جايبها للسفينة. ده مش نفس الحاجة، وإنت عارف، وإلا كنت قفلت.

**Stage 104: Since the stairs** (38s)

- **ANCHOR**: Nine is the pump station under the dam. It runs the cold line for half the province.  ·  تسعة دي محطة الطلمبات تحت السد. بتشغّل خط التبريد لنص المحافظة.
- **RAMI**: You told me the source was a rumour.  ·  إنت قلتلي المصدر كلام.
- **ANCHOR**: I was told it was a rumour. I've been telling you what I was told.  ·  أنا اتقاللي كلام. وأنا بقولك اللي اتقاللي.
- **RAMI**: Say the next part.  ·  قول الجزء اللي بعده.
- **ANCHOR**: The next part is that I've got a dead doctor's handwriting in front of me and a woman in your back seat, and I have to send both to a captain who is going to ask me why.  ·  الجزء اللي بعده إن قدامي خط دكتور ميت وست في الكنبة الورا، ولازم أبعت الاتنين لقبطان هيسألني ليه.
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
- **ANCHOR**: I write what gets the box on the ship. Those were the same sentence until tonight.  ·  أنا بكتب اللي يوصّل الصندوق للسفينة. الجملتين كانوا نفس الجملة لحد الليلة.

**Stage 111: The radio stays quiet** (20s)

- **MUZN**: Rami. The radio.  ·  رامي. الراديو.
- ****:   ·  

**Stage 112: The terms** (40s)

- **ANCHOR**: Rami. Do you read. Over.  ·  رامي. تسمعني؟ انتهى.
- **RAMI**: I read you. Over.  ·  سامعك. انتهى.
- **ANCHOR**: Say your terms. Once, on the record. Over.  ·  قول شروطك. مرة واحدة، على التسجيل. انتهى.
- **RAMI**: My family stays on the ship. The two I'm bringing walk on with me. The woman lives. Then I find your cure. Over.  ·  عيلتي تفضل على السفينة. الاتنين اللي معايا يركبوا معايا. الست تعيش. وبعدها أدور على الدوا بتاعكم. انتهى.
- **ANCHOR**: The woman is not mine to promise. The rest I can do. Over.  ·  الست مش في إيدي أوعد بيها. الباقي أقدر أعمله. انتهى.
- **RAMI**: Then do the rest. I'll start walking. Over.  ·  يبقى اعمل الباقي. أنا هبدأ أمشي. انتهى.
- **ANCHOR**: Done. Rami. Off the record.  ·  اتعمل. رامي. بره التسجيل.
- **RAMI**: Go ahead.  ·  اتفضل.
- **ANCHOR**: You should have taken the berth.  ·  كان المفروض تاخد المكان.
- **RAMI**: No.  ·  لأ.

**Stage 106: The box is in the cold room** (50s)

- **ANCHOR**: The box is in the cold room. The captain signed for it himself.  ·  الصندوق في الأوضة الباردة. القبطان وقّع عليه بنفسه.
- **RAMI**: And my family?  ·  وعيلتي؟
- **ANCHOR**: On the deck, waiting for you to come up.  ·  على السطح، مستنياك تطلع.
- **RAMI**: Why?  ·  ليه؟
- **ANCHOR**: Because you did the work. Because I signed a berth and I don't take signatures back. Pick whichever one lets you sleep.  ·  عشان إنت عملت الشغل. وعشان أنا وقّعت على مكان ومش برجع في توقيع. خد اللي يخليك تنام.
  - path B: Because you wrote the terms and I signed them. I don't take signatures back. Pick whichever one lets you sleep.  ·  عشان إنت كتبت الشروط وأنا وقّعتها. أنا مش برجع في توقيع. خد اللي يخليك تنام.
- **RAMI**: I'll take the first one.  ·  هاخد الأول.
  - path B: I'll take the second one.  ·  هاخد التاني.
- **ANCHOR**: Good. So would I.  ·  كويس. وأنا كمان.

## What is missing

1. The story maps. Every chapter is on a placeholder today.
2. The actors. Every beat's `actorId` is empty until the soldiers are placed, so nothing
   animates yet.
3. The voice. Every `voiceKey` is empty; the subtitles carry the scene on their own until the
   lines are recorded. Four voices cover the whole campaign.
4. The radio call. It is specified above and not built: it needs a call button, a delay, a
   noise cost and a per-chapter counter.
5. The frame. `FRAME.md` has it: the cab, the radio, one voice, and eight stages: six on
   path A, 111 and 112 on path B, and two beats of 106 that say different words on each.

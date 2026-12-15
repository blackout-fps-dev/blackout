# Voice sheet

Every spoken line in the campaign. The game is spoken in English and captioned in
Egyptian Arabic under it, so the `line` column is what a voice records and the `arabic`
column is the caption the player reads under it.

`voiceKey` is the file name under `Assets/Resources/Story/Voice/`, without the extension:
the story director and the cutscene player both load it from there.

Six speakers, one voice each. ANCHOR and GARRISON are always on a radio and never in the
room. There are no crowd lines and no lines for anybody outside the six.

Stages 121, 122 and 123 are the three endings, keyed A, B and C in `epilogue.json`. The
player hears exactly one of them, at the end, and which one is their own answer at the
gangway.

## Stage 11: The Run

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `11_01_muzn` | MUZN | Stairs. Down, down, go. | السلم. انزل، انزل، يلا. | clipped, quick, alert |
| `11_02_rami` | RAMI | I'm going, I'm going. | نازل، نازل. | flat, tired, low |
| `11_03_muzn` | MUZN | There's more of them on the landing above us. I can hear them on the metal. | في كتير منهم على البسطة اللي فوقنا. سامعهم على الحديد. | clipped, quick, alert |
| `11_04_rami` | RAMI | Yeah. I hear it too. | أيوه. أنا سامعهم كمان. | flat, tired, low |
| `11_05_muzn` | MUZN | The barrier's down. The ticket line. It's down and there's nobody at it. | البوابات واقعة. خط التذاكر. واقعة ومفيش حد عليها. | clipped, quick, alert |
| `11_06_rami` | RAMI | Then somebody left in a hurry, or somebody's still down there. Give me a second, I need to see where the lock is. | يبقى يا حد مشي مستعجل يا حد لسه تحت. اديني ثانية أشوف القفل فين. | flat, tired, low |
| `11_07_muzn` | MUZN | Rami. Rami, they're on the stairs. | رامي. رامي، هما على السلم. | clipped, quick, alert |

## Stage 12: The Run

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `12_01_muzn` | MUZN | The platform's clear. I think it's clear. I can't see the far end of it. | الرصيف فاضي. أظن فاضي. أنا مش شايفة آخره. | clipped, quick, alert |
| `12_02_rami` | RAMI | How many ways in. | كام مدخل؟ | flat, tired, low |
| `12_03_muzn` | MUZN | Two that I can see. Maybe three, if the tunnel's open. | اتنين شايفاهم. ويمكن تلاتة لو النفق مفتوح. | clipped, quick, alert |
| `12_04_rami` | RAMI | It's open. It's always open, that's the whole problem with these places. | مفتوح. دايمًا مفتوح، دي مشكلة الأماكن دي كلها. | flat, tired, low |
| `12_05_muzn` | MUZN | The water's on the rails. It's still on the rails, Rami. I can see it moving. | الماية على القضبان. لسه على القضبان يا رامي، أنا شايفة الماية بتتحرك. | clipped, quick, alert |
| `12_06_rami` | RAMI | Then don't touch them. Don't touch the rails and don't stand near them. | يبقى ماتلمسيهاش. ماتلمسيش القضبان وماتقفيش جنبها. | flat, tired, low |
| `12_07_muzn` | MUZN | And if one of them comes up out of the tunnel? | ولو واحد منهم طلع من النفق؟ | clipped, quick, alert |

## Stage 13: The Run

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `13_01_muzn` | MUZN | The door's jammed. It's not locked, it's jammed. Something's bent behind it. | الباب مضروب. مش مقفول، مضروب. في حاجة اتلوت وراه. | clipped, quick, alert |
| `13_02_rami` | RAMI | Move. Move out of the way. | ابعدي. ابعدي من قدامه. | flat, tired, low |
| `13_03_muzn` | MUZN | It's not moving, I've been trying. Rami, wait. | مش بيتحرك، أنا بحاول. رامي، استنى. | clipped, quick, alert |
| `13_04_anchor` | ANCHOR | Any station. Any station on this net, come back. | أي محطة. أي محطة على الشبكة دي، ردّوا. | radio voice: close mic, level, professional, a little warmth |
| `13_05_muzn` | MUZN | Rami. | رامي. | clipped, quick, alert |
| `13_06_rami` | RAMI | Anchor. Anchor, this is Rami. Do you read me, over. | أنكور. أنكور، أنا رامي. تسمعيني؟ انتهى. | flat, tired, low |
| `13_07_anchor` | ANCHOR | Rami. I read you. Go ahead, over. | رامي. سامعك. اتفضل. انتهى. | radio voice: close mic, level, professional, a little warmth |
| `13_08_rami` | RAMI | We're in the signal room, under the station. The radio's been dead down here the whole way. I've got one of you on the line and I need to know what's happening up there, over. | إحنا في أوضة الإشارة، تحت المحطة. اللاسلكي كان ميت هنا طول الطريق. معايا واحد منكم على الخط ومحتاج أعرف إيه اللي بيحصل فوق. انتهى. | flat, tired, low |
| `13_09_anchor` | ANCHOR | Your family's aboard. They're aboard and they're all right. The ship sails in nine days, and if you find where this started, they keep the berth. Do you read me, over. | عيلتك على السفينة. هما على السفينة وهما كويسين. السفينة بتمشي بعد تسع أيام، ولو عرفت الحكاية بدأت منين، هما بيحتفظوا بالمكان. سامعني؟ انتهى. | radio voice: close mic, level, professional, a little warmth |
| `13_10_rami` | RAMI | I read you. | سامعك. | flat, tired, low |

## Stage 21: The Road to Fajr Base

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `21_01_muzn` | MUZN | The checkpoint's empty. The barrier's down across the road and there's nobody standing at it. | نقطة التفتيش فاضية. الحاجز واقع على الطريق ومفيش حد واقف عليه. | clipped, quick, alert |
| `21_02_rami` | RAMI | How long has it been down. | واقع من إمتى؟ | flat, tired, low |
| `21_03_muzn` | MUZN | Long enough for the dust to settle on it. Look at the barrier, it's gone grey. | من مدة تخلي التراب يستقر عليه. بص على الحاجز، بقى رمادي. | clipped, quick, alert |
| `21_04_anchor` | ANCHOR | The gate opens from the booth. Nine men came through it two nights ago and none of them came back. | البوابة بتتفتح من الكشك. تسع رجالة عدوا منها قبل ليلتين، ولا واحد فيهم رجع. | radio voice: close mic, level, professional, a little warmth |
| `21_05_muzn` | MUZN | Nine men went through a checkpoint and not one came back, and you're telling us this now. | تسع رجالة عدوا نقطة تفتيش ومحدش رجع، وإنت بتقولنا دلوقتي. | clipped, quick, alert |
| `21_06_anchor` | ANCHOR | I'm telling you now because now is when you're standing in front of it. | بقولك دلوقتي عشان دلوقتي إنت واقف قصادها. | radio voice: close mic, level, professional, a little warmth |
| `21_07_rami` | RAMI | Then nine is what's inside. Stay behind me and don't touch the barrier. | يبقى جوه تسعة. اقفي ورايا وماتلمسيش الحاجز. | flat, tired, low |

## Stage 22: The Road to Fajr Base

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `22_01_anchor` | ANCHOR | The truck's turning. You need to hold that gate for forty seconds. | العربية بتلف. محتاج تمسك البوابة دي أربعين ثانية. | radio voice: close mic, level, professional, a little warmth |
| `22_02_muzn` | MUZN | Forty seconds is a long time to stand in a doorway. | أربعين ثانية وقت كتير عشان حد يقف في باب. | clipped, quick, alert |
| `22_03_anchor` | ANCHOR | It's the time the truck needs. If the gate closes, it doesn't come back. | دي المدة اللي العربية محتاجاها. لو البوابة اتقفلت، مش هترجع. | radio voice: close mic, level, professional, a little warmth |
| `22_04_muzn` | MUZN | Does she ever answer a question with a plan, or does she only ever answer with a number. | هي عمرها ردّت على سؤال بخطة، ولا ردّها دايمًا رقم؟ | clipped, quick, alert |
| `22_05_rami` | RAMI | I've got a shotgun. | معايا شوزن. | flat, tired, low |
| `22_06_muzn` | MUZN | You've got a shotgun and half a plan, and I'm standing behind the half. | معاك شوزن ونص خطة، وأنا واقفة ورا النص. | clipped, quick, alert |
| `22_07_rami` | RAMI | Then keep your head down and make the half count. | يبقى خلّي راسك واطي وخلّي النص يسوى حاجة. | flat, tired, low |

## Stage 23: The Road to Fajr Base

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `23_01_anchor` | ANCHOR | The relay's on the roof. Twelve metres of aerial and a battery that's dying, so whatever you say, say it once. | الريلاي على السطح. اتناشر متر سلك وبطارية بتموت، فمهما تقول قوله مرة واحدة. | radio voice: close mic, level, professional, a little warmth |
| `23_02_rami` | RAMI | How long have I got. | عندي وقت قد إيه. | flat, tired, low |
| `23_03_anchor` | ANCHOR | Long enough to say one thing. Make it the thing that matters. | قد ما تقول حاجة واحدة. خليها الحاجة اللي تفرق. | radio voice: close mic, level, professional, a little warmth |
| `23_04_muzn` | MUZN | And after the relay? | وبعد الريلاي؟ | clipped, quick, alert |
| `23_05_anchor` | ANCHOR | Then you call me and I bring noise down on that road. | بعدها تندهلي وأنا أنزّل دوشة على الطريق ده. | radio voice: close mic, level, professional, a little warmth |
| `23_06_muzn` | MUZN | Noise brings them. You know that, and you're still offering it. | الدوشة بتجيبهم. إنت عارفة كده، ولسه بتعرضيها. | clipped, quick, alert |
| `23_07_anchor` | ANCHOR | Yes. That's the price of me. Nobody rides for free. | أيوه. ده تمني. محدش بيركب ببلاش. | radio voice: close mic, level, professional, a little warmth |

## Stage 31: Wadi al-Ramad

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `31_01_muzn` | MUZN | There's a light down there, under the road. In the culvert, where the water comes through. | في نور تحت، تحت الطريق. في البربخ، من الناحية اللي الماية بتعدي منها. | clipped, quick, alert |
| `31_02_rami` | RAMI | Is it moving. | بيتحرك؟ | flat, tired, low |
| `31_03_muzn` | MUZN | It's moving. Somebody's holding it. Somebody's sat down there holding a light. | بيتحرك. في حد شايله. في حد قاعد هناك وشايل نور في إيده. | clipped, quick, alert |
| `31_04_rami` | RAMI | Then somebody's alive, and if somebody's alive down there they've been down there long enough to be careful about it. | يبقى في حد عايش، ولو في حد عايش هناك يبقى قاعد من مدة كفاية إنه يبقى حريص. | flat, tired, low |
| `31_05_muzn` | MUZN | The mouth's wired shut. From the inside. Look at it, he's wired himself in. | فم البربخ متسلّك. من جوه. بص عليه، هو اللي سلسل نفسه. | clipped, quick, alert |
| `31_06_rami` | RAMI | Because he doesn't want anything coming in after him. Hey. We're not going to hurt you. | عشان مش عايز حاجة تدخل وراه. إنت. إحنا مش جايين نعملك حاجة. | flat, tired, low |
| `31_07_sarraf` | SARRAF | Go away. Please. Whatever you want, go and want it somewhere else. | امشوا. لو سمحت. أي حاجة إنت عايزها، روح عايزها في مكان تاني. | older man, dry and exhausted |
| `31_08_rami` | RAMI | We're not the convoy. Open the wire. | إحنا مش القافلة. افتح السلك. | flat, tired, low |

## Stage 32: Wadi al-Ramad

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `32_01_muzn` | MUZN | He's stopped answering. He's sat back down and he's got his hands over his head. | بطّل يرد. قعد تاني وحاطط إيديه على راسه. | clipped, quick, alert |
| `32_02_rami` | RAMI | Doctor. Your name's on the door of the clinic in Sarmad, so either you're the doctor or you're the man who stole his door. | دكتور. اسمك على باب العيادة في سرمد، يعني يا إنت الدكتور يا إنت الراجل اللي سرق بابه. | flat, tired, low |
| `32_03_sarraf` | SARRAF | I'm the doctor. And the clinic is empty, and the town is quiet, and you should not have come here. | أنا الدكتور. والعيادة فاضية، والبلد ساكتة، وكان المفروض ماتجوش هنا. | older man, dry and exhausted |
| `32_04_muzn` | MUZN | Rami, he's shaking. Look at his hands. He's shaking and I don't think he's eaten in days. | رامي، بيرتجف. بص على إيديه. بيرتجف وأظن مكلش من أيام. | clipped, quick, alert |
| `32_05_rami` | RAMI | How long have you been in there. | قاعد جوه من إمتى. | flat, tired, low |
| `32_06_sarraf` | SARRAF | Four days. Five. The convoy came on the Tuesday morning, they took everything that was cold, and then they left me the road. | أربع أيام. خمسة. القافلة جت صباح التلات، خدوا كل حاجة كانت باردة، وبعدين سابولي الطريق. | older man, dry and exhausted |
| `32_07_muzn` | MUZN | What did they take. | خدوا إيه. | clipped, quick, alert |
| `32_08_sarraf` | SARRAF | Everything that was cold. I've said it twice now, so say something back to me. | كل حاجة كانت باردة. قلتها مرتين، فقولوا لي حاجة إنتوا كمان. | older man, dry and exhausted |

## Stage 33: Wadi al-Ramad

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `33_01_muzn` | MUZN | Can you walk. | تقدر تمشي؟ | clipped, quick, alert |
| `33_02_sarraf` | SARRAF | I can walk. I can't walk far, and I can't walk fast, and I'd rather you knew that before we start. | أقدر أمشي. مش أقدر أمشي بعيد، ومش أقدر أمشي بسرعة، وأنا أفضل إنكم تعرفوا ده قبل ما نبدأ. | older man, dry and exhausted |
| `33_03_rami` | RAMI | Then we walk slow. The path up, that's the only way off this road. | يبقى نمشي على مهلك. الممشى فوق، ده الطريق الوحيد اللي يطلّع من الطريق ده. | flat, tired, low |
| `33_04_sarraf` | SARRAF | You're going up to the ridge. There's a gun on the ridge, and it's been up there since before the convoy came. | إنتوا طالعين الحرف. في مدفع على الحرف، وهو هناك من قبل ما القافلة تيجي. | older man, dry and exhausted |
| `33_05_muzn` | MUZN | We know about the gun. | عارفين المدفع. | clipped, quick, alert |
| `33_06_sarraf` | SARRAF | No. You don't understand what I'm telling you. The gun isn't for us, it's for the road. They put it there to close the road behind them, and if it's still up there then the men who put it there are still down here. | لأ. إنت مش فاهم أنا بقولك إيه. المدفع مش علينا، المدفع على الطريق. حطوه هناك عشان يقفلوا الطريق وراهم، ولو لسه فوق يبقى الرجالة اللي حطوه لسه هنا تحت. | older man, dry and exhausted |
| `33_07_rami` | RAMI | Then we go up quiet and we take it from them, or we go up quiet and we don't. | يبقى نطلع ساكتين وناخده منهم، أو نطلع ساكتين ومش ناخده. | flat, tired, low |
| `33_08_sarraf` | SARRAF | You're not listening to me. If that gun is still on the ridge, the convoy is still here. | إنت مش سامعني. لو المدفع ده لسه على الحرف، يبقى القافلة لسه هنا. | older man, dry and exhausted |

## Stage 41: Sarmad

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `41_01_muzn` | MUZN | No lights. No generator. No glass broken. | مفيش نور. مفيش مولد. مفيش إزاز مكسور. | clipped, quick, alert |
| `41_02_rami` | RAMI | A town that went quiet on purpose. | بلد سكتت عن قصد. | flat, tired, low |
| `41_03_muzn` | MUZN | How does a whole town agree to that? | إزاي بلد كلها تتفق على كده؟ | clipped, quick, alert |
| `41_04_rami` | RAMI | They don't. One man decides, and the rest watch him do it. | مابيتفقوش. واحد بيقرر، والباقي بيتفرج عليه وهو بيعملها. | flat, tired, low |
| `41_05_anchor` | ANCHOR | Clinic's on the second floor. Whatever they did, they did it there. | العيادة في الدور التاني. اللي عملوه، عملوه هناك. | radio voice: close mic, level, professional, a little warmth |
| `41_06_muzn` | MUZN | And if they're still doing it? | ولو لسه بيعملوه؟ | clipped, quick, alert |
| `41_07_rami` | RAMI | Then we knock. | يبقى نخبط. | flat, tired, low |

## Stage 42: Sarmad

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `42_01_sarraf` | SARRAF | This is my clinic. I left it in a hurry and I'm not going to apologise for the state of it. | دي عيادتي. سبتها على عجل، ومش هعتذر عن حالتها. | older man, dry and exhausted |
| `42_02_rami` | RAMI | Show me what you wrote. | وريني إنت كتبت إيه. | flat, tired, low |
| `42_03_sarraf` | SARRAF | Subject stopped breathing on the fourth day. Kept him cold. Eleven days, and he did not turn. | الحالة بطّلت تتنفس في اليوم الرابع. سيبتها باردة. حداشر يوم، ومقلبتش. | older man, dry and exhausted |
| `42_04_rami` | RAMI | Cold. | باردة. | flat, tired, low |
| `42_05_muzn` | MUZN | There's a page after it. It's just a number. Nine. Over and over. | في صفحة بعدها. مفيش غير رقم. تسعة. مكرر. | clipped, quick, alert |
| `42_06_anchor` | ANCHOR | Nine is the pump station at the dam. It runs the cold line for half the province. | تسعة دي محطة الطلمبات عند السد. بتشغّل خط التبريد لنص المحافظة. | radio voice: close mic, level, professional, a little warmth |
| `42_07_muzn` | MUZN | So the answer was in a freezer. | يبقى الإجابة كانت في تلاجة. | clipped, quick, alert |
| `42_08_rami` | RAMI | The answer's always somewhere stupid. | الإجابة دايمًا في مكان غبي. | flat, tired, low |

## Stage 43: Sarmad

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `43_01_muzn` | MUZN | They're in the street. Standing. Not moving. | هما في الشارع. واقفين. مش بيتحركوا. | clipped, quick, alert |
| `43_02_rami` | RAMI | Don't shoot. | ماتضربي. | flat, tired, low |
| `43_03_muzn` | MUZN | They're not coming at us. | مش جايين علينا. | clipped, quick, alert |
| `43_04_rami` | RAMI | Because we're quiet. Walk. Slow. | عشان إحنا ساكتين. امشي. على مهلك. | flat, tired, low |
| `43_05_muzn` | MUZN | And if one of them makes a sound? | ولو واحد فيهم طلع صوت؟ | clipped, quick, alert |
| `43_06_rami` | RAMI | Then we run, and we don't stop to shoot. | يبقى نجري، ومش نقف نضرب. | flat, tired, low |
| `43_07_muzn` | MUZN | That's the first thing you've said today that I believe. | ده أول حاجة قلتها النهاردة وأنا مصدقاها. | clipped, quick, alert |

## Stage 51: The Dam

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `51_01_garrison` | GARRISON | This is the dam. Whoever's on this frequency, the line is closed. | ده السد. اللي على التردد ده، الخط مقفول. | older sergeant on a radio: slow, stubborn, tired |
| `51_02_anchor` | ANCHOR | Relief command. Open your gate. | قيادة الإغاثة. افتح البوابة. | radio voice: close mic, level, professional, a little warmth |
| `51_03_garrison` | GARRISON | Relief command is nine days late and forty men short. The gate stays shut. | قيادة الإغاثة متأخرة تسع أيام وناقصة أربعين راجل. البوابة تفضل مقفولة. | older sergeant on a radio: slow, stubborn, tired |
| `51_04_muzn` | MUZN | They think we're deserters. | هما فاكرينا هربانين. | clipped, quick, alert |
| `51_05_rami` | RAMI | They're right. | هما صح. | flat, tired, low |
| `51_06_muzn` | MUZN | That's not funny. | ده مش مضحك. | clipped, quick, alert |
| `51_07_rami` | RAMI | I wasn't being funny. | أنا مش بهزر. | flat, tired, low |

## Stage 52: The Dam

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `52_01_garrison` | GARRISON | You're in my pump room. | إنت في أوضة الطلمبات بتاعتي. | older sergeant on a radio: slow, stubborn, tired |
| `52_02_rami` | RAMI | Yes. | أيوه. | flat, tired, low |
| `52_03_garrison` | GARRISON | Do you know what happens if I open the spillway? | عارف لو فتحت السد الفرعي بيحصل إيه؟ | older sergeant on a radio: slow, stubborn, tired |
| `52_04_rami` | RAMI | The valley floods. | الوادي بيغرق. | flat, tired, low |
| `52_05_garrison` | GARRISON | The valley is full of them. Flooding it buys your ship a week. | الوادي مليان منهم. غرقه بيشتري لسفينتك أسبوع. | older sergeant on a radio: slow, stubborn, tired |
| `52_06_muzn` | MUZN | And the cold line dies with it. | وخط التبريد بيموت معاه. | clipped, quick, alert |
| `52_07_garrison` | GARRISON | So choose, and choose out loud, because I'm old and I'm tired and I've been choosing alone for nine days. | يبقى اختار، واختار بصوت عالي، عشان أنا عجوز وتعبان وبختار لوحدي من تسع أيام. | older sergeant on a radio: slow, stubborn, tired |
| `52_08_rami` | RAMI | Then we choose together. | يبقى نختار سوا. | flat, tired, low |

## Stage 53: The Dam

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `53_01_muzn` | MUZN | The doctor's on his feet. He says he can walk. | الدكتور واقف على رجليه. بيقول يقدر يمشي. | clipped, quick, alert |
| `53_02_anchor` | ANCHOR | Bridge in four minutes or the ship sails without the doctor. | الكوبري في أربع دقايق وإلا السفينة تمشي من غير الدكتور. | radio voice: close mic, level, professional, a little warmth |
| `53_03_rami` | RAMI | And my family? | وعيلتي؟ | flat, tired, low |
| `53_04_anchor` | ANCHOR | The family's berth is the doctor. I've said it once and I won't say it again. | مكان عيلتك هو الدكتور. قلتاها مرة ومش هقولها تاني. | radio voice: close mic, level, professional, a little warmth |
| `53_05_muzn` | MUZN | He knows. | هو عارف. | clipped, quick, alert |
| `53_06_anchor` | ANCHOR | Good. Then run. | كويس. يبقى اجري. | radio voice: close mic, level, professional, a little warmth |
| `53_07_muzn` | MUZN | She says it like it costs her nothing. | بتقولها كأنها مش مكلفاها حاجة. | clipped, quick, alert |
| `53_08_rami` | RAMI | Maybe it does. | يمكن مكلفاها. | flat, tired, low |

## Stage 61: The Ship

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `61_01_muzn` | MUZN | They're not letting us below. | مش سايبينا ننزل تحت. | clipped, quick, alert |
| `61_02_rami` | RAMI | They will. | هيسيبوا. | flat, tired, low |
| `61_03_muzn` | MUZN | Rami. Your side. | رامي. جنبك. | clipped, quick, alert |
| `61_04_rami` | RAMI | I know what's on my side. | أنا عارف اللي في جنبي. | flat, tired, low |
| `61_05_muzn` | MUZN | Then let me get him below. | يبقى سيبيني أنزّله. | clipped, quick, alert |
| `61_06_rami` | RAMI | Not yet. | مش دلوقتي. | flat, tired, low |
| `61_07_muzn` | MUZN | Why not? | ليه لأ؟ | clipped, quick, alert |
| `61_08_rami` | RAMI | Because if I hand it to you now, they'll let you through and they'll stop looking at me. | عشان لو دويتهولك دلوقتي، هيسيبوك تعدي وهيبطلوا يبصوا عليّا. | flat, tired, low |

## Stage 62: The Ship

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `62_01_anchor` | ANCHOR | The captain wants the doctor in the cold room and the decks sealed. | القبطان عايز الدكتور في الأوضة الباردة والأدوار تتقفل. | radio voice: close mic, level, professional, a little warmth |
| `62_02_rami` | RAMI | The decks have my family on them. | الأدوار فيها عيلتي. | flat, tired, low |
| `62_03_anchor` | ANCHOR | The decks have eleven hundred people on them, and one of them is bitten. You. | الأدوار فيها ألف ومية واحد، وواحد فيهم متعوّض. إنت. | radio voice: close mic, level, professional, a little warmth |
| `62_04_muzn` | MUZN | Is that true? | ده صح؟ | clipped, quick, alert |
| `62_05_rami` | RAMI | It's a bite. I'm still talking. | دي عضة. وأنا لسه بتكلم. | flat, tired, low |
| `62_06_anchor` | ANCHOR | You have four minutes before I have to tell the captain what I know. | عندك أربع دقايق قبل ما أضطر أقول للقبطان اللي أنا عارفه. | radio voice: close mic, level, professional, a little warmth |
| `62_07_muzn` | MUZN | Then don't tell him. | يبقى متقولوش. | clipped, quick, alert |
| `62_08_anchor` | ANCHOR | I'm not asking you. I'm telling you what I have to do. | أنا مش بسألك. أنا بقولك اللي لازم أعمله. | radio voice: close mic, level, professional, a little warmth |

## Stage 63: The Ship

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `63_01_muzn` | MUZN | Go. I'll get him to the cold room. | روح. أنا هوصّله الأوضة الباردة. | clipped, quick, alert |
| `63_02_rami` | RAMI | Muzn. | مزن. | flat, tired, low |
| `63_03_muzn` | MUZN | You got him out of that culvert. It's my turn, and you've got a family up on that deck. | إنت طلّعته من البربخ ده. دوري، وإنت عندك عيلة على السطح ده. | clipped, quick, alert |
| `63_04_rami` | RAMI | If the door's shut, then what? | لو الباب مقفول، | flat, tired, low |
| `63_05_muzn` | MUZN | Then I'll be on the other side of it. Go. | يبقى أكون في الناحية التانية منه. روح. | clipped, quick, alert |
| `63_06_anchor` | ANCHOR | Rami. Whatever happens in the next minute, I want you to hear me say this. You did the work. | رامي. مهما يحصل في الدقيقة الجاية، عايزك تسمعني بقول ده. إنت عملت الشغل. | radio voice: close mic, level, professional, a little warmth |
| `63_07_rami` | RAMI | That's not what I asked for. | ده مش اللي طلبته. | flat, tired, low |
| `63_08_anchor` | ANCHOR | No. It's what I've got. | لأ. ده اللي عندي. | radio voice: close mic, level, professional, a little warmth |

## Stage 71: The Way Out

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `71_01_anchor` | ANCHOR | Rami. Answer the radio. Over. | رامي. رد على اللاسلكي. انتهى. | radio voice: close mic, level, professional, a little warmth |
| `71_02_muzn` | MUZN | She's not going to stop. | مش هتبطّل. | clipped, quick, alert |
| `71_03_rami` | RAMI | Let her talk. | سيبها تتكلم. | flat, tired, low |
| `71_04_anchor` | ANCHOR | The ship sails at dawn. If you're not on the quay, the berth goes to somebody else. | السفينة بتمشي الفجر. لو مش على الرصيف، المكان بيروح لحد تاني. | radio voice: close mic, level, professional, a little warmth |
| `71_05_rami` | RAMI | Anchor. | أنكور. | flat, tired, low |
| `71_06_anchor` | ANCHOR | Go ahead. Over. | اتفضل. انتهى. | radio voice: close mic, level, professional, a little warmth |
| `71_07_rami` | RAMI | We're not coming. | إحنا مش جايين. | flat, tired, low |
| `71_08_muzn` | MUZN | Rami. | رامي. | clipped, quick, alert |

## Stage 72: The Way Out

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `72_01_muzn` | MUZN | Cordon's a wall of cars and a wire. | الحاجز عربيات وسلك. | clipped, quick, alert |
| `72_02_rami` | RAMI | And a gap. | وفيه فتحة. | flat, tired, low |
| `72_03_muzn` | MUZN | Where. | فين. | clipped, quick, alert |
| `72_04_rami` | RAMI | There. The bus. | هناك. الأتوبيس. | flat, tired, low |
| `72_05_muzn` | MUZN | That's not a gap, that's a wall. | دي مش فتحة، دي حيطة. | clipped, quick, alert |
| `72_06_rami` | RAMI | It's a gap. Move. | دي فتحة. اتحركي. | flat, tired, low |
| `72_07_muzn` | MUZN | Rami. How many. | رامي. كام واحد. | clipped, quick, alert |
| `72_08_rami` | RAMI | Twelve. Maybe. | اتناشر. يمكن. | flat, tired, low |

## Stage 73: The Way Out

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `73_01_muzn` | MUZN | Through. Go, go. | عدّينا. روح، روح. | clipped, quick, alert |
| `73_02_rami` | RAMI | Up. On the bus. | فوق. على الأتوبيس. | flat, tired, low |
| `73_03_muzn` | MUZN | Rami. The door. | رامي. الباب. | clipped, quick, alert |
| `73_04_rami` | RAMI | I see it. | شايفه. | flat, tired, low |
| `73_05_man` | MAN | Who's out there. | مين بره. | civilian, thin, frightened, fast |
| `73_06_rami` | RAMI | Open it. | افتح. | flat, tired, low |
| `73_07_man` | MAN | There's two of us. My sister can't run. | إحنا اتنين. أختي مش بتجري. | civilian, thin, frightened, fast |
| `73_08_rami` | RAMI | Then she walks. Open it. | يبقى تمشي. افتح. | flat, tired, low |

## Stage 81: The Culvert

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `81_01_muzn` | MUZN | The road's the only way out and the road's the wrong way. | الطريق هو المخرج الوحيد والطريق هو الغلط. | clipped, quick, alert |
| `81_02_rami` | RAMI | It's the way we came in. | هو الطريق اللي دخلنا منه. | flat, tired, low |
| `81_03_man` | MAN | We can't go back. There's nothing back there. | مش هنرجع. مفيش حاجة هناك. | civilian, thin, frightened, fast |
| `81_04_rami` | RAMI | There's nothing forward either, but forward is closer to the water. | ومفيش حاجة قدامنا كمان، بس قدامنا أقرب للماية. | flat, tired, low |
| `81_05_man` | MAN | My sister needs to sit down. | أختي محتاجة تقعد. | civilian, thin, frightened, fast |
| `81_06_muzn` | MUZN | Rami. The culvert. There's a light in it. | رامي. البربخ. في نور جواه. | clipped, quick, alert |
| `81_07_rami` | RAMI | Then somebody's alive down there, and alive is what we need. | يبقى في حد عايش هناك، وإحنا محتاجين عايش. | flat, tired, low |

## Stage 82: The Culvert

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `82_01_muzn` | MUZN | It's wired shut. From the inside. | متسلّك من جوه. | clipped, quick, alert |
| `82_02_rami` | RAMI | Then there's a man in there who did it himself. | يبقى في راجل جوه عملها بنفسه. | flat, tired, low |
| `82_03_man` | MAN | Doctor? It's me. From the market. | دكتور؟ أنا. من السوق. | civilian, thin, frightened, fast |
| `82_04_sarraf` | SARRAF | Go away. All of you, go away. | امشوا. كلكم، امشوا. | older man, dry and exhausted |
| `82_05_rami` | RAMI | Doctor. We're not the convoy. | دكتور. إحنا مش القافلة. | flat, tired, low |
| `82_06_sarraf` | SARRAF | That's what the convoy said. | ده نفس اللي القافلة قالته. | older man, dry and exhausted |
| `82_07_muzn` | MUZN | Rami. The road behind us. | رامي. الطريق ورانا. | clipped, quick, alert |
| `82_08_rami` | RAMI | Open it, or they'll open it for you. | افتح، وإلا هيفتحوه هما. | flat, tired, low |

## Stage 83: The Culvert

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `83_01_sarraf` | SARRAF | I can walk. I can't walk far. | أقدر أمشي. مش أقدر أمشي كتير. | older man, dry and exhausted |
| `83_02_rami` | RAMI | Then you walk slow. | يبقى تمشي على مهلك. | flat, tired, low |
| `83_03_muzn` | MUZN | Rami. He's got nothing. No water, no bag, nothing. | رامي. معاه ولا حاجة. مفيش ماية، مفيش شنطة، ولا حاجة. | clipped, quick, alert |
| `83_04_sarraf` | SARRAF | They took everything. That's why I'm alive. | خدوا كل حاجة. عشان كده أنا عايش. | older man, dry and exhausted |
| `83_05_rami` | RAMI | Who took it? | مين خدها؟ | flat, tired, low |
| `83_06_sarraf` | SARRAF | The convoy. And they'll come back for the rest when they work out what they left. | القافلة. وهيرجعوا للباقي لما يعرفوا هما سابوا إيه. | older man, dry and exhausted |
| `83_07_muzn` | MUZN | Where are we taking him. | هنوديه فين. | clipped, quick, alert |
| `83_08_rami` | RAMI | Nowhere yet. | مش عارف. | flat, tired, low |
| `83_09_rami` | RAMI | Anchor. Anchor, this is Rami. Do you read. Over. | أنكور. أنكور، أنا رامي. تسمعيني؟ انتهى. | flat, tired, low |
| `83_10_anchor` | ANCHOR | Rami. I read you. Go ahead. Over. | رامي. سامعك. اتفضل. انتهى. | radio voice: close mic, level, professional, a little warmth |
| `83_11_rami` | RAMI | I've got the doctor out of the wadi. The one your people have been looking for. You want him, my family stays on the ship and the people with me walk on. All of them. Over. | معايا الدكتور طالع من الوادي. اللي ناسكم بيدوروا عليه. عايزينه؟ عيلتي تفضل على السفينة والناس اللي معايا يركبوا معايا. كلهم. انتهى. | flat, tired, low |

## Stage 101: They're aboard

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `101_01_anchor` | ANCHOR | They're aboard. Your wife asked me for your name twice. | إنتوا على السفينة. مراتك سألت عن اسمك مرتين. | radio voice: close mic, level, professional, a little warmth |
| `101_02_rami` | RAMI | And? | وبعدين؟ | flat, tired, low |
| `101_03_anchor` | ANCHOR | I gave it to her twice. | قلتهولها مرتين. | radio voice: close mic, level, professional, a little warmth |
| `101_04_anchor` | ANCHOR | Nine days of water. After that the ship is a boat with too many people on it. | تسع أيام ماية. بعد كده السفينة تبقى مركب فيها ناس أكتر من طاقتها. | radio voice: close mic, level, professional, a little warmth |
| `101_05_rami` | RAMI | Then I'd better be quick. | يبقى الأحسن أستعجل. | flat, tired, low |
| `101_06_anchor` | ANCHOR | That's the first thing you've said that I believe. | ده أول كلام منك أنا مصدقاه. | radio voice: close mic, level, professional, a little warmth |

## Stage 102: Four people and a drone

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `102_01_anchor` | ANCHOR | The team is four people and a drone. | الفريق أربعة ودْرون. | radio voice: close mic, level, professional, a little warmth |
| `102_02_anchor` | ANCHOR | When you call, we come, and everything in that valley hears us come. | لما تنده، إحنا بنيجي، وكل اللي في الوادي ده بيسمعنا بنيجي. | radio voice: close mic, level, professional, a little warmth |
| `102_03_rami` | RAMI | Then I'll call once. | يبقى هنده مرة واحدة. | flat, tired, low |
| `102_04_anchor` | ANCHOR | Call twice if you have to. I'd rather lose the valley than lose the man in it. | نده مرتين لو لازم. أنا أفضل أخسر الوادي من أخسر الراجل اللي جواه. | radio voice: close mic, level, professional, a little warmth |
| `102_05_rami` | RAMI | Don't say that to me. | متقوليش الكلام ده ليّا. | flat, tired, low |
| `102_06_anchor` | ANCHOR | I'm saying it so you'll call. | بقوله عشان تنده. | radio voice: close mic, level, professional, a little warmth |

## Stage 103: Don't let him talk

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `103_01_anchor` | ANCHOR | Command asked me for his name. | القيادة سألتني عن اسمه. | radio voice: close mic, level, professional, a little warmth |
| `103_02_rami` | RAMI | What did you tell them? | قلتيلهم إيه؟ | flat, tired, low |
| `103_03_anchor` | ANCHOR | I told them he's a doctor, he's alive, and that's all I know. | قلت إنه دكتور وإنه عايش، وده كل اللي أنا عارفه. | radio voice: close mic, level, professional, a little warmth |
| `103_04_rami` | RAMI | And what did they say? | وهما قالوا إيه؟ | flat, tired, low |
| `103_05_anchor` | ANCHOR | They said bring him in, and don't let him talk to anybody on the way. | قالوا هاته، وماتسيبيهوش يتكلم مع حد في الطريق. | radio voice: close mic, level, professional, a little warmth |
| `103_06_rami` | RAMI | That's not the same as keeping him alive. | ده مش نفس إنه يفضل عايش. | flat, tired, low |
| `103_07_anchor` | ANCHOR | No. It isn't. | لأ. مش نفس الحاجة. | radio voice: close mic, level, professional, a little warmth |

## Stage 104: Since the stairs

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `104_01_anchor` | ANCHOR | Nine is the pump station under the dam. It runs the cold line for half the province. | تسعة دي محطة الطلمبات تحت السد. بتشغّل خط التبريد لنص المحافظة. | radio voice: close mic, level, professional, a little warmth |
| `104_02_rami` | RAMI | You told me the source was a rumour. | إنت قلتلي المصدر كلام. | flat, tired, low |
| `104_03_anchor` | ANCHOR | I was told it was a rumour. I've been telling you what I was told. | أنا اتقاللي كلام. وأنا بقولك اللي اتقاللي. | radio voice: close mic, level, professional, a little warmth |
| `104_04_rami` | RAMI | Say the next part. | قول الجزء اللي بعده. | flat, tired, low |
| `104_05_anchor` | ANCHOR | The next part is that I've got a dead doctor's handwriting in front of me and a living one in your back seat, and I have to send both to a captain who is going to ask me why. | الجزء اللي بعده إن قدامي خط دكتور ميت وواحد حي في الكنبة الورا، ولازم أبعت الاتنين لقبطان هيسألني ليه. | radio voice: close mic, level, professional, a little warmth |
| `104_06_rami` | RAMI | Then lie to him. | يبقى اكدب عليه. | flat, tired, low |
| `104_07_anchor` | ANCHOR | I've been lying to him since the stairs. | أنا بكدب عليه من السلم. | radio voice: close mic, level, professional, a little warmth |

## Stage 105: Write what happened

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `105_01_anchor` | ANCHOR | The garrison's off the air. | الحامية خرجت من الإرسال. | radio voice: close mic, level, professional, a little warmth |
| `105_02_anchor` | ANCHOR | The sergeant's last transmission was your name and a number. | آخر إرسال من الرقيب كان اسمك ورقم. | radio voice: close mic, level, professional, a little warmth |
| `105_03_rami` | RAMI | What number? | رقم إيه؟ | flat, tired, low |
| `105_04_anchor` | ANCHOR | The spillway. He wanted it on the record that somebody else opened it. | السد الفرعي. كان عايز يفضل مكتوب إن حد تاني اللي فتحه. | radio voice: close mic, level, professional, a little warmth |
| `105_05_rami` | RAMI | Somebody else did. | حد تاني فعلاً فتحه. | flat, tired, low |
| `105_06_anchor` | ANCHOR | That's what I'll write. | ده اللي هكتبه. | radio voice: close mic, level, professional, a little warmth |
| `105_07_rami` | RAMI | Write what happened. | اكتب اللي حصل. | flat, tired, low |
| `105_08_anchor` | ANCHOR | I write what gets the doctor on the ship. Those were the same sentence until tonight. | أنا بكتب اللي يوصّل الدكتور للسفينة. الجملتين كانوا نفس الجملة لحد الليلة. | radio voice: close mic, level, professional, a little warmth |

## Stage 106: The gangway

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `106_01_anchor` | ANCHOR | The doctor's in the cold room. The captain signed for him himself. | الدكتور في الأوضة الباردة. القبطان وقّع عليه بنفسه. | radio voice: close mic, level, professional, a little warmth |
| `106_02_rami` | RAMI | And my family? | وعيلتي؟ | flat, tired, low |
| `106_03_anchor` | ANCHOR | On the deck. Your wife's been standing at the rail since the lights came on. | على السطح. مراتك واقفة على السور من ساعة ما النور نور. | radio voice: close mic, level, professional, a little warmth |
| `106_04_rami` | RAMI | There's a man at the gangway with a list. | في راجل على السلم معاه ورقة. | flat, tired, low |
| `106_05_anchor` | ANCHOR | There is. You're not on it, and the ramp goes up in a minute. | أيوه. وإنت مش عليها، والسلم بيتشال بعد دقيقة. | radio voice: close mic, level, professional, a little warmth |
| `106_06_rami` | RAMI | You told him about the bite. | إنت قلتيله على العضة. | flat, tired, low |
| `106_07_anchor` | ANCHOR | I told him what I had to. He wants you off this ship and he wants it quiet. | قلتله اللي كان لازم أقوله. عايزك تنزل من السفينة وعايزها تبقى ساكتة. | radio voice: close mic, level, professional, a little warmth |
| `106_08_rami` | RAMI | And the doctor stays. | والدكتور يفضل. | flat, tired, low |
| `106_09_anchor` | ANCHOR | The doctor stays. The doctor was never the problem. Whatever you're going to do, do it now and say it out loud, because I have to write it down. | الدكتور يفضل. الدكتور عمره ما كان المشكلة. اللي هتعمله اعمله دلوقتي وقوله بصوت عالي، عشان أنا لازم أكتبه. | radio voice: close mic, level, professional, a little warmth |

## Stage 111: The radio stays quiet

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `111_01_muzn` | MUZN | Rami. The radio. | رامي. الراديو. | clipped, quick, alert |

## Stage 112: The terms

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `112_01_anchor` | ANCHOR | Rami. Do you read. Over. | رامي. تسمعني؟ انتهى. | radio voice: close mic, level, professional, a little warmth |
| `112_02_rami` | RAMI | I read you. Over. | سامعك. انتهى. | flat, tired, low |
| `112_03_anchor` | ANCHOR | Say your terms. Once, on the record. Over. | قول شروطك. مرة واحدة، على التسجيل. انتهى. | radio voice: close mic, level, professional, a little warmth |
| `112_04_rami` | RAMI | My family stays on the ship. The two I'm bringing walk on with me. The doctor walks on with me. Then I find your cure. Over. | عيلتي تفضل على السفينة. الاتنين اللي معايا يركبوا معايا. الست تعيش. وبعدها أدور على الدوا بتاعكم. انتهى. | flat, tired, low |
| `112_05_anchor` | ANCHOR | The doctor is not mine to promise. The rest I can do. Over. | الست مش في إيدي أوعد بيها. الباقي أقدر أعمله. انتهى. | radio voice: close mic, level, professional, a little warmth |
| `112_06_rami` | RAMI | Then do the rest. I'll start walking. Over. | يبقى اعمل الباقي. أنا هبدأ أمشي. انتهى. | flat, tired, low |
| `112_07_anchor` | ANCHOR | Done. Rami. Off the record. | اتعمل. رامي. بره التسجيل. | radio voice: close mic, level, professional, a little warmth |
| `112_08_rami` | RAMI | Go ahead. | اتفضل. | flat, tired, low |
| `112_09_anchor` | ANCHOR | You should have taken the berth. | كان المفروض تاخد المكان. | radio voice: close mic, level, professional, a little warmth |
| `112_10_rami` | RAMI | No. | لأ. | flat, tired, low |

## Stage 121: ending A

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `121_01_anchor` | ANCHOR | The ramp's up. The ship's moving. | السلم اتشال. السفينة بتمشي. | radio voice: close mic, level, professional, a little warmth |
| `121_02_rami` | RAMI | Tell her I did the work. Tell her that, and not the rest of it. | قوليلها إني عملت الشغل. قوليلها كده، ومتقوليش الباقي. | flat, tired, low |
| `121_03_anchor` | ANCHOR | I'll tell her you're on the quay and the ship's moving. She'll work out the rest herself. | هقولها إنك على الرصيف والسفينة بتمشي. هي هتفهم الباقي لوحدها. | radio voice: close mic, level, professional, a little warmth |
| `121_04_rami` | RAMI | No. I did the work. That was the deal. | لأ. أنا عملت الشغل. ده كان الاتفاق. | flat, tired, low |

## Stage 122: ending B

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `122_01_anchor` | ANCHOR | You're on the deck. Half of them are looking at you. | إنت على السطح. نصهم بيبصوا عليك. | radio voice: close mic, level, professional, a little warmth |
| `122_02_rami` | RAMI | Anchor. Put me on the ship's channel. All of it, not just you. | أنكور. وصّلني على قناة السفينة. كلها، مش إنت بس. | flat, tired, low |
| `122_03_anchor` | ANCHOR | That's eleven hundred people hearing it at the same time. Say it once, then. | ده ألف ومية واحد هيسمعوها في نفس اللحظة. قولها مرة واحدة يبقى. | radio voice: close mic, level, professional, a little warmth |
| `122_04_rami` | RAMI | I'm bitten. The doctor's in the cold room, and he's the only man aboard who knows what that means. | أنا معضوض. والدكتور في الأوضة الباردة، وهو الوحيد على السفينة اللي عارف ده معناه إيه. | flat, tired, low |

## Stage 123: ending C

| key | speaker | line | caption (Arabic) | direction |
|---|---|---|---|---|
| `123_01_anchor` | ANCHOR | You're on the deck. Your wife's got her arms around you. | إنت على السطح. مراتك حاطة إيديها عليك. | radio voice: close mic, level, professional, a little warmth |
| `123_02_muzn` | MUZN | Rami. Your hand. | رامي. إيدك. | clipped, quick, alert |
| `123_03_rami` | RAMI | My hand's fine. Go and stand with them. | إيدي كويسة. روحي وقفي معاهم. | flat, tired, low |
| `123_04_muzn` | MUZN | I'll stand with them. And I'll be watching you the whole way. | هقف معاهم. وهكون باصة عليك الطريق كله. | clipped, quick, alert |


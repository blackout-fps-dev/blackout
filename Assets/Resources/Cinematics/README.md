# BLACKOUT — نظام المشاهد السينمائية (Cinematics)

نظام مشاهد بيشتغل جوّه المحرك: كاميرا اللعب نفسها بتتحرك على الماب الموجود، والبيانات في ملفات JSON. مفيش فيديو، مفيش رندر خارجي، ومفيش حاجة تتحمل زيادة.

## ١. الملفات وفين تتحط

```
Assets/Resources/Cinematics/chapter_01.json   ← الفصل الأول (حارة العطارين)
Assets/Resources/Cinematics/chapter_02.json   ← الفصل التاني (مرسى الأنفوشي)
Assets/Resources/Cinematics/chapter_03.json   ← الفصل التالت (عمارة محرم بك)
Assets/Resources/Cinematics/chapter_04.json   ← الفصل الرابع (كورنيش النوّة)
Assets/Resources/Cinematics/chapter_05.json   ← الفصل الخامس (سراديب الورديان)
Assets/Resources/Cinematics/chapter_06.json   ← الفصل السادس (شحنة الفجر) — فيه ٣ نسخ نهاية
Assets/Resources/Cinematics/mode_hay.json     ← مقدمة طور الحي
Assets/Resources/Cinematics/epilogue.json     ← الخاتمة (قهوة بحري)
Assets/Resources/Cinematics/audio_manifest.json ← جدول معرّفات الصوت (مرجع، اللعبة مش بتقراه)
Assets/Resources/Cinematics/vo_manifest.json  ← كل سطر حوار ومعرّفه (مرجع للتسجيل، اللعبة مش بتقراه)
Assets/Scripts/Cinematics/ShotData.cs         ← شكل البيانات
Assets/Scripts/Cinematics/CutscenePlayer.cs   ← التشغيل، الكاميرا، التخطي
Assets/Scripts/Cinematics/CutsceneBootstrap.cs← التركيب التلقائي + شرايط السينما + زرار التخطي
```

مفيش أي تعديل مطلوب على المشاهد (scenes). الـbootstrap بيركّب نفسه أول ما اللعبة تشتغل، وبيلعب الافتتاحية أول ما مشهدها يفتح، مرة واحدة.

## ٢. تلات حاجات بس تتوصل في كود اللعبة

كلها عن طريق أحداث ساكنة في `CutscenePlayer`:

```csharp
void OnEnable()  { CutscenePlayer.CinematicStateChanged += OnCinema; }
void OnDisable() { CutscenePlayer.CinematicStateChanged -= OnCinema; }

void OnCinema(bool on)
{
    // on = true: اقفل الإدخال، خفي الـHUD، وقف ذكاء الأعداء
    // on = false: رجّع كل حاجة زي ما كانت
}
```

- **الترجمة:** `CutscenePlayer.SubtitleChanged += (ar, en) => ...` — اكتب السطر في نفس شريط الترجمة اللي مستخدم في اللعبة (اللي بيعرض العربي صح). لو الاتنين فاضيين، خفي الشريط.
- **الصوت:** `CutscenePlayer.ShotStarted += shot => ...` — اللقطة معاها `audioCue` (معرّفات مفصولة بفاصلة) و`audioDesc` (نفس الحاجة بالعربي) و`voKey` (معرّف سطر الحوار، فاضي لو اللقطة من غير كلام). فك المعرّفات بـ`CutscenePlayer.CueIds(shot)`.
- **الموسيقى:** `CutscenePlayer.MusicChanged += id => ...` — بيتبعت معرّف واحد أول المشهد، وstring فاضي في آخره. اللحظات اللي جوّه اللعب مش بتبعت موسيقى ولا سرير أجواء: بتسيب صوت اللعب زي ما هو.
- **اللحظات اللي جوّه اللعب:** من مكان الحدث في اللعبة:

```csharp
CutscenePlayer.PlayMoment("chapter_01", "CS1_M1");   // لحظة موت شوقي
CutscenePlayer.PlayMoment("chapter_06", "CS6_E1_A");  // نهاية أ
```

معرّفات اللحظات في كل ملف: `CSx_M1` (نص الفصل) و`CSx_E1` (آخر الفصل). الفصل السادس فيه `CS6_E1_A` و`CS6_E1_B` و`CS6_E1_C`، واحدة بس بتشتغل حسب قرار اللاعب.

## ٣. اسم المشهد في كل ملف

مفتاح `"scene"` في كل JSON هو الاسم اللي النظام بيدوّر بيه على المشهد وقت التحميل. الأسماء الحالية مقترحة (`MarketScene`, `AnfoushiScene`, `BuildingScene`, `CornicheScene`, `CatacombsScene`, `PortScene`, `HayScene`) — **بدّلها بأسماء المشاهد الحقيقية في الريبو**، أو سيبها فاضية لو هتشغّل المشهد يدويًا بـ`CutscenePlayer.Play("chapter_01")`.

`epilogue.json` مش بيتشغّل تلقائيًا أبدًا: بيتشغّل بعد آخر مشهد في الحملة.

## ٤. الأنكورات في الماب

كل مشهد محتاج نقط فاضية (Empty GameObjects) بأسماء ثابتة: `CS1_A1` … `CS1_A5` للفصل الأول، وهكذا. القايمة كاملة في كل ملف تحت `anchors`، وكل واحدة فيها:

- `where` — الوصف بالعربي، زي ما هو.
- `space` — `indoor` أو `outdoor`. النظام بيستخدمها عشان يبدّل سرير الأجواء لو الكاميرا جوّه.
- `side` — مكان الكاميرا بالكود، زي `beside_kiosk_2m`.
- `faces` — اللي الكاميرا بتبص عليه، زي `kiosk_window`.

الحقول التلاتة الأخيرة للماكينة: تقدر تعمل سكربت إيديتور يقرا الـJSON ويحط الأنكورات في الماب على الأساس ده، بدل ما تتحدد بالإيد.

- الكاميرا بتتحط على `anchor.position + up × height` (افتراضي ١٫٦ متر)، وبتعدّي لـ`anchorTo` لو موجود.
- **اتجاه النظر:** الأنكور الواحد لازم يبقى وشه ناحية اللي الكاميرا تبص عليه (زاوية Y بتاعة الأنكور هي اتجاه الكاميرا). لو `anchorTo` موجود، الكاميرا بتبص عليه.
- الأنكور مش موجود؟ النظام بيقرا اللقطة بموقع الكاميرا الحالي ويسجّل تحذير في اللوج (`[CINEMA] anchor not found`)، البيلد مش بيقع.
- كاميرات اللحظات اللي جوّه اللعب مش مربوطة بأنكور: بتتحط نسبة للاعب (`offset`، افتراضي ٢٫٥ متر ورا و١٫٦ فوق) وبتبص عليه.

## ٥. الصوت: معرّفات ثابتة

`audioCue` في كل لقطة بقى معرّفات مفصولة بفاصلة (`AMB_CITY_NIGHT,SFX_FOOTSTEPS`)، بحد أقصى ٤ لكل لقطة: سرير الأجواء الأول، وبعده المؤثرات. الوصف العربي القديم اتنقل لمفتاح `audioDesc` جنبه، فمفيش حاجة ضاعت. كل مشهد ليه مفتاح `music` واحد.

- المعرّف هو العقد: الكود بيدوّر بيه، والملف اللي وراه يتغير من غير ما يتلمس JSON.
- نفس المعرّف بيتكرر في كل المشاهد اللي محتاجاه، فملف واحد بيغطي ١٦ لقطة بدل ١٦ نسخة.
- الأجواء اللي برّه بتتبدّل بـ`AMB_INDOOR_TONE` لو اللقطة جوّه، وده بيحصل وقت التوليد مش وقت التشغيل.
- `MUS_INTRO` هو تراك الانترو الموجود في الريبو. **اسم الملف الحقيقي لازم يتكتب مكانه** (مش معايا من هنا). `MUS_TENSION` و`MUS_EPILOGUE` بيتقطعوا منه، مش تراكات جديدة.
- `vo_manifest.json` فيه كل سطر حوار: المعرّف، الفصل، اللقطة، المتكلم، والنص. ده اللي بيتسلّم لميكر الصوت.
- اللحظات اللي جوّه اللعب `audioCue` بتاعتها فاضية عن قصد: اللعب بيكمّل صوته، والنظام مش بيبدأ سرير جديد في نص اللعب. اللي بيبدأ صوت هو الافتتاحيات ومقدمة الطور والخاتمة.

مستويات المكس: الحوار ٠ ديسيبل، الموسيقى ‎-١٢، والأجواء ‎-١٨.

<!-- AUDIO:START -->
| المعرّف | إيه ده | المصدر |
| --- | --- | --- |
| `AMB_CATACOMBS` | صدى سراديب ونقط مية | لازم تتصدر · tunnel reverb drip |
| `AMB_CITY_NIGHT` | مدينة ليل مطفية، همس بعيد | الريبو · amb_city |
| `AMB_FACTORY_HUM` | تكييف وماكينات بيدندن | لازم تتصدر · factory room tone |
| `AMB_HARBOR` | رصيف مراكب: صفارات بعيدة وحبال | الريبو · amb_wind + SFX_SHIP_HORN |
| `AMB_INDOOR_TONE` | همس جوّه مبنى | الريبو · amb_wind واطي |
| `AMB_PORT_YARD` | رافعات وجنازير الساحة | لازم تتصدر · port yard machinery distant |
| `AMB_RAIN_LIGHT` | مطر خفيف | لازم تتصدر · rain light loop |
| `AMB_RAIN_ROOF` | مطر على الصاج | لازم تتصدر · rain on metal roof |
| `AMB_SEA_CALM` | موج هادي | لازم تتصدر · calm sea loop |
| `AMB_SEA_WAVES` | موج عالي على السور | لازم تتصدر · sea waves stone wall |
| `AMB_THUNDER_FAR` | رعد بعيد | لازم تتصدر · distant thunder |
| `AMB_WIND` | هوا | الريبو · amb_wind |
| `MUS_EPILOGUE` | بيد دافي للخاتمة | من · MUS_INTRO |
| `MUS_TENSION` | بيد توتر للمطاردة | من · MUS_INTRO |
| `SFX_BRAKE` | فرامل | لازم تتصدر · brake squeal |
| `SFX_BULLET_METAL` | رصاص على حديد | الريبو · weapons + SFX_SPARK |
| `SFX_CASSETTE` | كاسيت بيغني | من · MUS_INTRO (نفس التراك واطي ومفيه فلتر) |
| `SFX_CHAIN` | سلاسل وجنازير | لازم تتصدر · chains metal |
| `SFX_CROWD_FAR` | ناس وعيال بعيد | الريبو · amb_city (جزء الناس) |
| `SFX_DOGS_BARK` | كلاب بتنبح | لازم تتصدر · dogs barking distant |
| `SFX_DOOR_METAL` | باب حديد بيتقفل | لازم تتصدر · metal door slam |
| `SFX_DOOR_WOOD` | باب خشب بيتقفل | لازم تتصدر · wooden door |
| `SFX_FOOTSTEPS` | خطوات | الريبو · footsteps |
| `SFX_FREEZER_FROST` | صقيع وباب تجميد | لازم تتصدر · freezer door frost |
| `SFX_GENERATOR` | مولّد بيدور | لازم تتصدر · generator loop |
| `SFX_GLASS_BREAK` | قزاز بيتكسر | لازم تتصدر · glass break |
| `SFX_GUNFIRE_FAR` | رصاص بعيد | الريبو · weapons (بعيد وواطي) |
| `SFX_KEY_METAL` | مفتاح على معدن | لازم تتصدر · keys on metal |
| `SFX_PHONE_VIBRATE` | موبايل بيهتز | لازم تتصدر · phone vibrate |
| `SFX_PRAYER_FAR` | أذان فجر بعيد | لازم تتصدر · distant fajr adhan |
| `SFX_RADIO_STATIC` | راديو مشوّش | لازم تتصدر · radio static |
| `SFX_SHIP_HORN` | صفارة سفينة | لازم تتصدر · ship horn distant |
| `SFX_SIGN_CREAK` | يافطة بتزيق | لازم تتصدر · metal sign creak |
| `SFX_SPARK` | شرر كهربا | لازم تتصدر · electric spark |
| `SFX_TEA_POUR` | شاي بيتصب | لازم تتصدر · pouring tea |
| `SFX_TRAM` | فرامل وموتور ترام | لازم تتصدر · tram pass by |
| `SFX_TUKTUK` | موتور توك توك وفرامل | لازم تتصدر · tuk tuk engine |
| `SFX_WATER_LAP` | مية بتتحرك | لازم تتصدر · water drip echo |
| `SFX_WOOD_CREAK` | خشب بيطقطق | لازم تتصدر · wood creak |
<!-- AUDIO:END -->

## ٦. الاختبار

- في الإيديتور: `Esc` بيخطّي المشهد.
- على التليفون: زرار التخطي بيظهر بعد ١٫٥ ثانية، ودبل تاب في أي حتة بيخطّي كمان.
- عشان تشوف المشاهد تاني من غير ما تمسح اللعبة: نادي `CutsceneBootstrap.ForgetAll()` مرة (بيمسح مفاتيح `cs_seen_ch*`).
- سطر لوج واحد في البداية بيقول كام مشهد اتلقى: `[CINEMA] cutscenes found: 7`.

## ٧. حدود معروفة (اقراها قبل ما تبني)

1. **الترجمة العربية مش من شغل النظام ده.** النظام بيبعت السطر، والعرض مسؤولية شريط الترجمة الموجود في اللعبة (Unity legacy Text مبيوصلش الحروف العربية). لو مفيش شريط ترجمة لسه، ده أول حاجة تتعمل.
2. **زرار التخطي** افتراضيًا بيبان بعلامة `✕` (مفيش خط عربي مضمون في البيلد). غيّر النص في `CutsceneBootstrap.MakeSkipButton` لكلمة «تخطي» بخط اللعبة.
3. **الصوت:** المعرّفات مربوطة، بس الملفات نفسها لسه. اللي مكتوب جنبه «الريبو» موجود، واللي مكتوب جنبه «لازم تتصدر» محتاج تنزيل CC0 قبل البيلد. النظام مش بيعمل مكس، بيبعت المعرّفات بس.
4. **التعليق الإنجليزي:** كل لقطة فيها `line` عربي و`lineEn` فاضي. الترجمة الإنجليزية بتملا نفس المفاتيح بعدين، والنظام بيعرضها لو موجودة.
5. الحركات كلها بكاميرا واحدة، ومن غير أي باكج خارجية (مفيش Cinemachine).

## ٨. لو الماب مش جاهز

النظام بيشتغل على أي ماب فيه أنكورات. مشهد من غير أنكورات (زي `mode_hay` لو لسه مفيش أنكورات) هيلعب بموقع الكاميرا الحالي — يعني مش هيكسر البيلد، بس الشكل هيكون غلط. الأنكورات تتحط قبل تفعيل المشهد.

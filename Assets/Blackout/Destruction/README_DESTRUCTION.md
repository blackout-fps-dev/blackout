# BLACKOUT - destruction (Built-in RP, mobile budget)

ثلاث حاجات بس، زي اللي محمد طلبه:

1. عربيات: بتاخد ضرر، بتنفجر بعد حد معين، الانفجار بيأذي اللي حواليه، والعربية بتفضل حريقة سودا مكانها.
2. حواجز وأبواب وصناديق: بتتكسر لشظايا حقيقية (fracture) مش بتختفي.
3. أثر الرصاص على كل خامة بيفضل ثابت مكانه.

مفيش انهيار عمارة، مفيش destruction مترابط، ومفيش أي حاجة بتشتغل على النت.

## الملفات

Assets/Blackout/Destruction/
- Runtime/  الكود اللي بيشتغل في اللعبة
- Editor/   أدوات إيديتور (تكسير الميش، تجهيز مواد الأثر، مشهد تجربة)
- Decals/   5 أثر رصاص (concrete, metal, wood, tile, glass) + نورمال لكل واحد، 256 بكسل
- README_DESTRUCTION.md

## التركيب في 3 خطوات

1. حط المجلد `Assets/Blackout/Destruction/` زي ما هو.
2. من القائمة: `Blackout/Destruction/Create Impact Materials + Set`.
   بيعمل مواد الأثر (Standard / Fade) + `ImpactSet.asset` + يضيف `Blackout_Decals` و `Blackout_Debris` في المشهد.
3. للتجربة السريعة: `Blackout/Destruction/Create Test Rig In Scene`، اضغط Play، واضغط بالماوس على الصندوق أو العربية.

## الربط بكود السلاح (سطر واحد)

كود السلاح مش بتاعي، فمش لمسته. في المكان اللي بيتعمل فيه الـRaycast للرصاصة ضيف سطر:

```csharp
if (Physics.Raycast(ray, out hit, range))
    BlackoutDamage.Apply(hit, damagePerShot, impulse: 3f, source: gameObject);
```

`BlackoutDamage.Apply` بيعمل تلات حاجات: يطلع أثر الرصاص المناسب للخامة، يزق الـRigidbody لو فيه، ويوصل الضرر لأي `BlackoutHealth` في الأب.

## إعداد كل أوبجكت

- أي حاجة بتضرب عليها: `BlackoutSurface` واختار نوع الخامة (Concrete / Metal / Wood / Tile / Glass / Plaster / Brick).
  من غيرها النوع بيتخمّن من اسم المادة، وموادنا اسمها M_Concrete...M_Tiles_Wall فالاسم كفاية في معظم الحالات.
- صندوق / باب / حاجز بيتكسر:
  `BlackoutHealth` (maxHealth 40-80) + `BlackoutFracture`، وحط في `fragmentPrefab` البريفاب اللي بيتعمل بأداة التكسير.
- عربية:
  `BlackoutHealth` (maxHealth 200-260) + `BlackoutVehicle`.
  الانفجار: `explosionRadius` 5، `explosionDamage` 140، `explosionForce` 900.
  الشكل المحروق: يا إما `burntShell` (بريفاب بديل) يا إما `burntMaterial` (مادة سودة بتتبدل على نفس الميش).
  لو حابب نار مستمرة على الحريقة: `fireVfx`.

## الشظايا الجاهزة (مش محتاجة يونتي إديتور)

٣ مجموعات جاهزة، كل واحدة ٦ شظايا، ميش لوحده لكل شظية، مرفوعة في Resources:

| المجموعة | المقاس الأصلي (م) | فولدر Resources |
|---|---|---|
| حاجز خرساني Barrier | 2.00 عرض × 0.90 ارتفاع × 0.45 عمق | Blackout/Shards/Barrier |
| باب خشب Door | 1.00 × 2.10 × 0.06 | Blackout/Shards/Door |
| صندوق خشب Crate | 0.90 × 0.90 × 0.90 | Blackout/Shards/Crate |

أسماء الميش: `barrier_shard_1..6` و `door_shard_1..6` و `crate_shard_1..6` (FBX).

قواعد مهمة:
- كل شظية مرسومة في نفس فضاء الجسم الأصلي: الـpivot في مركز X/Z و عند قاعدة Y=0.
  يعني بتعمل Spawn للستة عند ترانسفورم الجسم زي ما هو، وبيتجمعوا مع بعض في مكانهم الصح، مفيش أوفستات محتاجة.
- الـUVs محسوبة box projection على الجسم كله، فالشظية بتاخد الجزء الصح من التكستشر.
- البيفوت بيخلي الكوليدر يتظبط لوحده: الكود بياخد mesh.bounds، فمش محتاج تحسب حاجة.
- لو عايز تحسب بنفسك: `shards_manifest.json` جانب الميش فيه center و size لكل شظية.
- اتأكدت إن مجموع الشظايا بيرجع نفس أبعاد الجسم بالظبط (2.00×0.90×0.45 / 1.00×2.10×0.06 / 0.90×0.90×0.90)، ومجموع الحجم مطابق للأصل بفرق أقل من 1.5%.

الاستخدام في الكود:

```csharp
var fr = prop.AddComponent<BlackoutFracture>();
fr.shardResourceFolder = "Blackout/Shards/Barrier";   // أو Door / Crate
fr.shardsPerBreak = 6;
```

`BlackoutFracture` بيحمّل الميش من Resources في الـAwake، ومش محتاج أي خطوة إديتور.

في نفس المجلد فيه كمان `Shards_OBJ_Fallback/` بنفس الـ18 شظية بصيغة OBJ.
لو الـFBX عمل أي مشكلة في الاستيراد، انقل مجلد المجموعة من هناك لـResources بنفس الاسم، ونفس الهندسة بالظبط.

لو عندك جسم جديد مش من التلاتة دول: فيه أداة إديتور اختيارية `Blackout/Destruction/Fracture Selected Mesh Into 6 Pieces` بتعمل بريفاب شظايا من أي ميش، وبعدها تحط البريفاب في `fragmentPrefab`.

## المستويات (Tiers)

الحدود كلها في `BlackoutDestructionSettings.Tier`:

| Tier | شظايا في المشهد | أثر رصاص |
|---|---|---|
| Low | 12 (يعني جسمين مكسورين في نفس الوقت) | 48 |
| Medium | 24 (٤ أجسام) | 96 |
| High | 48 (٨ أجسام) | 144 |

`BlackoutDebrisPool` و `BlackoutDecalPool` بياخدوا الحدود دي تلقائي (useTierBudget).

## الميزانية (الأرقام دي هي اللي بتخليها تنفع على موبايل)

- `BlackoutDebrisPool.capacity = 48` شظية في المشهد كله. لما تتملي، أقدم واحدة بتترمي.
- عمر الشظية `lifetime = 7` ثانية، وبعد ما تهدى ثانية بشوية الفيزيكس بيتقفل عليها (isKinematic) فمش بتاكل حساب.
- آخر 0.4 ثانية بتصغر وبتختفي. مفيش شظايا بتفضل على الأرض للأبد.
- `BlackoutDecalPool.capacity = 96` أثر في المشهد كله، وأقدم واحد بيترمي لما يتملي.
- الأثر بيفضل ثابت 30 ثانية وبعدها بيهدى في 3 ثواني. لو عايزه يفضل أكتر: زوّد `fadeAfter`.
- الأثر والشظايا من غير ظلال (shadows off) ومن غير reflection probes، وده مقصود.
- الانفجار بيستخدم `OverlapSphere` مرة واحدة بس، ومفيش أي تحديث كل فريم لأي عربية.

## اللي مش موجود بالقصد

- مفيش انهيار مبانٍ ولا destruction مترابط (زي ما محمد طلب).
- مفيش networking/sync للشظايا والأثر. لو اللعبة هتبقى multiplayer بعدين، ده شغل لوحده.
- العربية المحروقة بتفضل في المشهد على طول، ومش بتتشال. لو بقى عندك عربيات كتير محروقة، اعملها pooled أو خليها تختفي بعد دقيقة.
- مفيش صوت أو VFX جاهزين: الحقول موجودة (`breakVfx`, `explosionVfx`, `clip`) وفاضلة تتحط من عندكم.

## قبل الدمج

- اتأكد إن السكربتات بتكومبايل (أنا مفيش عندي Unity، فالكود ماتجربش في إيديتور).
- جرّب الـTest Rig: 8-10 رصاصات على الصندوق لازم يكسر 8 شظايا، والعربية تنفجر بعد حوالي 9-10 رصاصات، والأثر يفضل مكانه على الحيطة.
- شوف عدد الـDraw calls وقت الانفجار: المفروض يزيد بحوالي 40-48 على الأكثر، وبعد 7 ثواني يرجع زي ما كان.

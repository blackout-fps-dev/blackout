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

## تكسير الميش (الخطوة اللي محتاجة فنان)

مفيش تكسير وقت اللعب، الشظايا بتتجهز قبل البيلد:

1. اختار الأوبجكت اللي فيه `MeshFilter`.
2. `Blackout/Destruction/Fracture Selected Mesh Into 6 Pieces` (أو 10).
3. بيتعمل بريفاب `<Name>_FR.prefab` فيه الشظايا كأبناء، كل واحدة ميش لوحدها وبنفس الـUV.
4. حط البريفاب ده في `BlackoutFracture.fragmentPrefab`.

الطريقة دي بتقسم المثلثات على أقرب نقطة (Voronoi بالتقريب)، مش بتقطع الميش، فمفيش مشاكل UV أو ثقوب غريبة، وبتشتغل مع أي ميش.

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

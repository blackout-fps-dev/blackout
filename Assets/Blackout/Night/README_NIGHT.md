# BLACKOUT — إضاءة وجو الليل (المرحلة البصرية)

حزمة كود وأصول جاهزة تشتغل من غير أي خطوة إديتور: لا prefabs، لا scenes، لا إعدادات في ProjectSettings.
كل حاجة بتتبني في الكود وقت التشغيل، زي ما الخريطة بتتبني.

## الملفات

```
Assets/Blackout/Night/
  Runtime/
    BlackoutNightSettings.cs     الأرقام كلها في مكان واحد (المستويات)
    BlackoutNightMaterials.cs    بيعمل المواد من التكستشرات في Resources
    BlackoutStreetLights.cs      إضاءة بدرجتين حرارة (صوديوم دافي + محلات باردة)
    BlackoutWindowGlow.cs        شبابيك وواجهات مضيئة كإيميشِن مدمج (مش أضواء)
    BlackoutWetGround.cs         أسفلت مبلول (بدون انعكاسات)
    BlackoutSeaFog.cs            ضباب محلي ناحية البحر (باس واحد على الشاشة)
    BlackoutBreeze.cs            نسمة البحر على النباتات والقماش
    BlackoutRain.cs              مطر قصير + برك بتفدى
    BlackoutPuddles.cs           البرك
    BlackoutBloomLimiter.cs      بيمسك البلوم من PPSv2 ويقيده حسب المستوى
    BlackoutNightDemo.cs         مكوّن واحد يوصّل كل ده لشارع تجريبي وقت التشغيل
  Resources/Blackout/Night/
    Shaders/BlackoutSeaFog.shader, BlackoutFoliage.shader, BlackoutRainStreak.shader
    Textures/  (15 صورة، 3.5 MB)
```

## التركيب

على GameObject واحد في الخريطة:

```csharp
var night = go.AddComponent<BlackoutNightDemo>();   // للتجربة السريعة
night.player = playerTransform;
```

أو يدوي على كل بند:

```csharp
BlackoutNightSettings.Tier = NightTier.Medium;      // Low / Medium / High

// 1. الإضاءة: ضيف مرساة لكل عمود نور ولافتة محل
var lights = go.AddComponent<BlackoutStreetLights>();
lights.follow = playerTransform;
lights.AddAnchor(new Vector3(x, 5.4f, z), warm: true,  range: 15f, intensity: 1.0f); // عمود صوديوم
lights.AddAnchor(new Vector3(x, 2.9f, z), warm: false, range: 7f,  intensity: 0.6f); // محل

// 2. شبابيك وواجهات
var glow = go.AddComponent<BlackoutWindowGlow>();
glow.AddPatch(pos, euler, new Vector2(2.2f, 1.6f), warm: true,  shop: false);
glow.AddPatch(pos, euler, new Vector2(3.4f, 2.2f), warm: false, shop: true);

// 3. أرض مبلولة
var road = groundRenderer.gameObject.AddComponent<BlackoutWetGround>();
road.target = groundRenderer; road.pavers = true;
BlackoutWetGround.SetWetAll(1f);                     // 0 = ناشف

// 4. ضباب البحر على الكاميرا
var fog = cam.gameObject.AddComponent<BlackoutSeaFog>();
fog.seaDirection = seaForward;                       // اتجاه البحر في العالم

// 5. نسمة
var breeze = go.AddComponent<BlackoutBreeze>();
breeze.direction = seaForward;

// 6. مطر وبرك
var pud = go.AddComponent<BlackoutPuddles>(); pud.follow = playerTransform;
var rain = go.AddComponent<BlackoutRain>();   rain.follow = playerTransform; rain.puddles = pud;
```

المواد الجاهزة من غير سكربت: `BlackoutNightMaterials.WetPavers` / `WetConcrete` / `Puddle` /
`WindowGlowWarm` / `WindowGlowCool` / `ShopGlowCool` / `Foliage` / `Cloth` / `RainStreak`.

## المستويات (الأرقام الفعلية)

| | Low | Medium | High |
|---|---|---|---|
| أضواء حقيقية (pool) | 4 | 8 | 12 |
| سقف الأضواء لكل بكسل | 4 | 6 | 8 |
| شبابيك مضيئة (كواد مدمج) | 24 | 48 | 96 |
| برك | 6 | 14 | 28 |
| بلوم intensity / threshold / diffusion | 0.40 / 1.00 / 3 | 0.55 / 0.90 / 4 | 0.75 / 0.80 / 5 |
| كثافة ضباب البحر | 0.40 | 0.55 | 0.75 |
| مطر (جزيئات/ث) | 0 (مقفول) | 500 | 900 |

كل ده في `BlackoutNightSettings`، تغييره سطر واحد.

## التكلفة — تقدير من ميزانية الرسم، مش قياس على الجهاز

مش بقدر أشغّل اللعبة على موبايل، فالأرقام دي حسابية من عدد الـ draw calls والأضواء والباسات،
مش من Profiler. اللي محتاج يتقاس مرة واحدة على الفيفو:

| البند | إضافي في الفريم | ملاحظة |
|---|---|---|
| أضواء بدرجتين (Medium) | **+1.5 إلى +2.5 ms** | أغلى بند. 8 أضواء نقطية بدون ظلال، الأقرب للاعب بس |
| شبابيك/واجهات مضيئة | +0.03 ms | 2-3 draw calls، 2 مثلث لكل شباك، بدون أضواء |
| أسفلت مبلول | ~0 ms | نفس عدد الـ draw calls، الماسك بيزوّد اللمعة بس |
| بلوم محدود | **-0.3 إلى -0.6 ms** | أقل من البلوم الحالي (diffusion أقل + threshold أعلى) |
| ضباب البحر | +0.2 ms | باس واحد + عيّنة عمق، وبيطفي الفوج المدمج |
| نسمة (vertex wind) | +0.02 ms | vertex بس، صفر draw calls زيادة |
| مطر + برك | +0.2 إلى +0.35 ms | draw call واحد للمطر، والبرك quad صغيرة |

المجموع على Medium: **+2 إلى +3.5 ms**. لو الفريم عندك 33 ms (30 fps) ده 6-10%.
لو اللعبة لسه بتقع تحت 30 fps، خليها `NightTier.Low` (4 أضواء) وهتاخد +1 ms بس،
والباقي (المبلول + الضباب + النسمة + البلوم المحدود) تكلفته شبه صفر ويفضل شكله مقصود.

## قيود مقصودة

- مفيش انعكاسات حقيقية (لا planar ولا SSR) في الأسفلت ولا في البرك. اللمعة من الأضواء نفسها فقط.
- الضباب image effect واحد، مش volumetric.
- البلوم بيتقيد عن طريق reflection على PPSv2. لو الـ package مش موجود، السكربت بيسكت وبيشتغل عادي.
- شيدر الورق/القماش بياخد وزنه من `|v.vertex.y|`، فالبيفوت لازم يكون عند قاعدة النبتة أو عند الحد المعلّق للقماش.
- مفيش ظلال من أضواء الشارع (تكلفة عالية على الموبايل)؛ الظل الوحيد من ضوء القمر.


## البحر (BlackoutSea)

سطح مية واحد بشيدر `Blackout/Water`: طبقتين نورمال بيتزحلقوا بسرعات مختلفة، لون عمق غامق،
ولمعة عند زاوية النظر بدل الانعكاس، وسبيكولار حقيقي من القمر وأعمدة النور. صفر شغل في C# كل فريم
(الشيدر بيقرأ `_Time` بنفسه)، وصفر انعكاسات: لا reflection probe ولا cubemap ولا planar.

```csharp
var sea = seaGo.AddComponent<BlackoutSea>();   // على GameObject فاضي عند منسوب المية
sea.size = new Vector2(900f, 900f);
sea.tileA = 14f; sea.tileB = 31f;              // متر لكل تكرار
```

المستوى: Low بيحوّله لسطح ساكن أوتوماتيك (`WaterMode.Still`)، Medium/High بيلفوا.
**لو الشيدر طلع أغلى من جزء من المللي ثانية على الـLow:** خلي `BlackoutNightSettings.WaterMode`
ترجع `Still` لكل المستويات — الكورنيش بيخسر الحركة بس.

التكلفة: سطح lit واحد بيغطي قد ثلث الشاشة لما تبص للبحر، بلاي سترتينج + سبيكولار. مش باس إضافي.

## التكستشرات

`T_Wet_Pavers_*` و `T_Wet_Concrete_*`: نسخة مبلولة من مواد المكتبة — ألبييدو أغمق 42%،
والماسك فيه R=metal، G=AO، **A=smoothness** (نفس اتفاق المكتبة، بيتحط في خانة Metallic في Standard).
`T_Puddle_*`: بركة بألفا ناعمة + نورمال تموجات + ماسك لامع.
`T_Window_Glow_Cool/Warm`، `T_Shop_Glow_Cool`: خرائط إيميشِن للشبابيك والواجهات.
`T_Leaf_Cluster`، `T_Cloth_Awning`: cutout للنبات والقماش.
`T_Rain_Streak`: شكل قطرة المطر.
`T_Water_Normal_A/B`: تموجات متكررة (14 م و31 م لكل تكرار) للبحر.

# Man in T-Shirt (Civilian) - Unity-ready character

مدني بلبس عادي (تيشيرت وجينز). مجاني بالكامل ومرخّص CC0 1.0.

## المصدر والترخيص
- المصدر: https://grab3d.com/models/characters/man-in-t-shirt
- الترخيص: CC0 1.0 (public domain) - استخدام تجاري وشخصي بدون شرط ذكر مصدر.
- الملف الأصلي: man-in-t-shirt-rigged.fbx (سكان واقعي، 300,000 مثلث، تكستشرات 2048).

## الملفات
| الملف | المثلثات | الاستخدام |
|---|---|---|
| Civilian_LOD0.fbx | 46,000 | قريب من الكاميرا |
| Civilian_LOD1.fbx | 29,999 | مسافات متوسطة وبعيدة |
| textures/ | - | basecolor / normal / metallic / roughness، 2048x2048 |

المقاس: 1.78 م طول. وضعية الراحة: A-pose. المحور: Y فوق.

## الريج
نفس هيكل السولدجر: 24 عظمة بأسماء Mixamo، متوافقة مع Unity Humanoid.
Hips / Spine / Spine01 / Spine02 / neck / Head / Left-Right Shoulder / Arm / ForeArm / Hand / UpLeg / Leg / Foot / ToeBase، وعضم مساعد head_end و headfront.
- أنيميشن مرفق: كليبين walk و run.

## خطوات يونيتي
1. Rig > Animation Type = Humanoid > Auto-Map.
2. لو ظهر تحذير، حدد الخانات يدوي زي جدول السولدجر في حزمة Soldier_Tactical_CC0.
3. LOD Group: LOD0 على 0.5 و LOD1 على 0.15.
4. لو طالع مدبّر، لفه 180 درجة على Y.

## ملاحظات
- الأصل سكان 300 ألف مثلث، اتخفض لـ 46 ألف (LOD0) و30 ألف (LOD1).
- التكستشرات متأكد إنها بتتقرأ بعد التصدير.

## لو التكستشرات ما اتربطتش تلقائي
في يونيتي: اختار الماتيريال وحط ملف Base Map اللي بنفس الاسم من نفس الفولدر. في بلندر: File > External Data > Find Missing Files واختار فولدر الحزمة.

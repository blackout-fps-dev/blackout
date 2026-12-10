# Soldier (Tactical) - Unity-ready character

جندي حديث واقعي بلبس تكتيكي. مجاني بالكامل ومرخّص CC0 1.0.

## المصدر والترخيص
- المصدر: https://grab3d.com/models/characters/soldier
- الترخيص: CC0 1.0 (public domain) - استخدام تجاري وشخصي بدون شرط ذكر مصدر.
- الملف الأصلي: soldier-rigged.fbx (سكان واقعي، 278,969 مثلث، تكستشرات 2048).

## الملفات
| الملف | المثلثات | الاستخدام |
|---|---|---|
| Soldier_Tactical_LOD0.fbx | 52,000 | قريب من الكاميرا |
| Soldier_Tactical_LOD1.fbx | 29,999 | مسافات متوسطة وبعيدة |
| textures/ | - | basecolor / normal / metallic / roughness، 2048x2048 |

المقاس: 1.80 م طول. وضعية الراحة: A-pose. المحور: Y فوق.

## الريج
24 عظمة بأسماء Mixamo القياسية، متوافقة مع Unity Humanoid:

| عظمة الموديل | خانة Unity Humanoid |
|---|---|
| Hips | Hips |
| Spine / Spine01 / Spine02 | Spine / Chest / Upper Chest |
| neck / Head | Neck / Head |
| LeftShoulder / RightShoulder | Shoulder |
| LeftArm / RightArm | Upper Arm |
| LeftForeArm / RightForeArm | Lower Arm |
| LeftHand / RightHand | Hand |
| LeftUpLeg / RightUpLeg | Upper Leg |
| LeftLeg / RightLeg | Lower Leg |
| LeftFoot / RightFoot | Foot |
| LeftToeBase / RightToeBase | Toes |
| head_end / headfront | عضم مساعد - سيبهم فاضيين |

- أنيميشن مرفق: كليبين walk و run جوه الملف.
- مفيش عضم صوابع (اختياري في يونيتي).

## خطوات يونيتي
1. اسحب الـ FBX على المشروع، Rig > Animation Type = Humanoid > Auto-Map.
2. لو ظهر تحذير، قارن بخريطة العضم فوق وحدد الخانات يدوي.
3. Avatar Definition = Create From This Model، وبعدين Configure للتأكد إن الـ pose سليم.
4. LOD Group: LOD0 على 0.5 و LOD1 على 0.15.
5. لو الموديل طالع مدبّر، لفه 180 درجة على Y.

## ملاحظات
- الأصل سكان بـ 279 ألف مثلث، اتخفض لـ 52 ألف (LOD0) و30 ألف (LOD1) بـ decimate. الخياطة والمسام بتبان أقل في الكلوز-اب، وده طبيعي لعدو في FPS.
- التكستشرات متأكد إنها بتتقرأ بعد التصدير (اتعمل re-import واتأكد).

## لو التكستشرات ما اتربطتش تلقائي
في يونيتي: اختار الماتيريال وحط ملف Base Map اللي بنفس الاسم من نفس الفولدر. في بلندر: File > External Data > Find Missing Files واختار فولدر الحزمة.

# CMU → Unity Humanoid Bone Mapping (v1)

مستخرج من ملفات FBX نفسها (تحليل باينري لـ`Objects/Model` و`Connections`) مش من وصف الموقع.

## حقائق السكيليتون (متحقق منها)

- 44 عقدة (`Model`)، منهم **19 عظمة متحركة** فعليًا.
- التسلسل: `hip` → `abdomen` → `chest` → `neck` → `head`، و`hip` → `lThigh/rThigh` → `lShin/rShin` → `lFoot/rFoot`، و`chest` → `lCollar/rCollar` → `lShldr/rShldr` → `lForeArm/rForeArm` → `lHand/rHand`.
- الجذر: Null باسم المقطع (مثال `10_01`)، و`hip` ابنه.
- الأنيميشن: 18 AnimCurveNode = **17 منحنى دوران + 1 منحنى انتقال على `hip`** (يعني فيه Root Motion حقيقي).
- FPS: 30 (TimeMode 7 / CustomFrameRate 30).
- مفيش عظام أصابع متحركة، ومفيش Toe.

## جدول التحويل

| Unity Humanoid | عظمة CMU | ملاحظة |
|---|---|---|
| Hips | `hip` | فيه منحنى انتقال = Root Motion |
| Spine | `abdomen` | |
| Chest | `chest` | |
| UpperChest | — | مش موجود (اختياري في Unity) |
| Neck | `neck` | |
| Head | `head` | |
| Left/Right Eye | `leftEye` / `rightEye` | اختياري |
| Left/Right Shoulder | `lCollar` / `rCollar` | |
| Left/Right Upper Arm | `lShldr` / `rShldr` | |
| Left/Right Lower Arm | `lForeArm` / `rForeArm` | |
| Left/Right Hand | `lHand` / `rHand` | |
| Left/Right Upper Leg | `lThigh` / `rThigh` | |
| Left/Right Lower Leg | `lShin` / `rShin` | |
| Left/Right Foot | `lFoot` / `rFoot` | |
| Left/Right Toes | — | مش موجود (اختياري) |

عظام تُتجاهل (مش جزء من Humanoid): `lButtock`, `rButtock`, وكل عظام الأصابع `lThumb*`… `rPinky*`.

نسخة قابلة للقراءة آليًا: `docs/cmu_humanoid_mapping.json`.

## خطوات الاستيراد في Unity (للوكيل المسؤول عن المشروع)

1. انسخ الـ20 ملف FBX إلى `Assets/Resources/Animations/CMU/`.
2. لكل ملف: Rig → Animation Type = **Humanoid** → Avatar Definition = **Create From This Model** → **Configure**.
3. في شاشة الـAvatar، طبّق الجدول فوق يدويًا (Unity Auto-Map **مش هيتعرف** على `lShldr`/`rThigh` — دي أسماء BVH مش أسماء Unity).
4. اضغط **Done** وتأكد إن الـAvatar حالته سليمة (مفيش تحذير أحمر).
5. اعمل AnimatorController فيه State للركل (`10_01`) واربطه على أفاتار Rocketbox (لازم يكون هو كمان Humanoid عشان الـretargeting يشتغل).
6. إعدادات Root Motion للركل: `Root Transform Position (XZ)` = Bake Into Pose **مقفول**، و`(Y)` = مقفول، لأن الحركة فيها انتقال على `hip`؛ لو سبته شغال اللاعب هيتزحزح في المشهد.
7. **اختبر**: شغّل الـPlay، صوّر فيديو/لقطة للركل بيأثر على أفاتار Rocketbox، وحطها في `docs/evidence/`.

## لستة التحقق (كل بند ليه دليل أو يتكتب «مش متحقق»)

- [ ] الـAvatar اتعمل وقبل الـmapping من غير أخطاء — **دليل: لقطة شاشة لشاشة Avatar Configure**
- [ ] الكليب بيتشغل على أفاتار Rocketbox — **دليل: فيديو/لقطة**
- [ ] الركل بيبان ركل فعلًا (رجل بترتفع وتضرب) مش جسم بيتلوي — **دليل: نفس الفيديو**
- [ ] مفيش تشوه في الأطراف (الكتف/الكوع) — **دليل: لقطة من زاوية تانية**
- [ ] الـRoot Motion مش بيزحزح اللاعب — **دليل: ملاحظة إعدادات + فيديو**

## مخاطر معروفة

- مفيش عظام Toe → الـfoot IK أقل دقة؛ مقبول حاليًا.
- مفيش UpperChest → لوحة الظهر/الرقبة أقل مرونة شوية.
- بعض المقاطع فيها حركة انتقال كبيرة (مثل `33_01` مدة 22.5 ث) — محتاجة قص أو Loop offset.
- جودة الـretarget على Rocketbox **مش متحققة** لحد ما تتجرب في Unity.

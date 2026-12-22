# ANIMATION_SOURCES — سجل مصادر حركات كرة القدم

آخر تحديث: 2026-12-22 · كل ما هو مكتوب «نزلت» تم التحقق منه فعليًا (حجم الملف + ترويسة `Kaydara FBX Binary`).

## الحالة مقابل الحركات المطلوبة

| الحركة المطلوبة | الأصل المتاح | المصدر | الرخصة | الحالة |
|---|---|---|---|---|
| Pass (تمرير) | CMU 10_01/10_02/10_03/10_05/10_06/11_01 — «soccer - kick ball» | https://huggingface.co/datasets/gbionics/cmu-fbx | CMU MoCap Terms | نزلت — تغطية جزئية (ركل، مش تمرير ثابت في المكان) |
| Shoot (تسديد) | CMU 10_0x + 11_01 + 74_03..74_06 | https://huggingface.co/datasets/gbionics/cmu-fbx | CMU MoCap Terms | نزلت |
| Sprint (جري سريع) | CMU 09_01/09_02/09_03 — «run» | https://huggingface.co/datasets/gbionics/cmu-fbx | CMU MoCap Terms | نزلت |
| Turn (لف/تغيير اتجاه) | CMU 09_12 — «navigate» | https://huggingface.co/datasets/gbionics/cmu-fbx | CMU MoCap Terms | نزلت — أساس للف والدوران، محتاج blending |
| Goalkeeper dive (غطسة) | CMU 127_23 «Run Dive Over Roll Run» — مش غطسة حارس | https://huggingface.co/datasets/gbionics/cmu-fbx | CMU MoCap Terms | نزلت — تغطية غير كافية (مش حارس) |
| Goalkeeper catch (التقاط) | CMU 141_10 / 143_20 / 143_22 | https://huggingface.co/datasets/gbionics/cmu-fbx | CMU MoCap Terms | نزلت — التقاط عام، مش حارس |
| Goalkeeper (كامل) | مفيش | — | — | **مش موجود** في أي مصدر CC0/CMU |
| Header (ضربة رأس) | مفيش | — | — | **مش موجود** |
| Tackle (عرقلة) | مفيش | — | — | **مش موجود** |
| Dribble (دريبل) | مفيش | — | — | **مش موجود** |
| Idle | موجود أصلًا في مكتبة المشروع (وقوف/مشي/جري/كلام) | — | — | مش محتاج مصدر جديد |

## أصول مرفوضة

| الأصل | المصدر | سبب الرفض |
|---|---|---|
| 18 ملف Mixamo soccer (`Soccer Pass/Tackle/Header/Trip/Chip/Receive Soccerball/Run with ball`, `Goalkeeper Diving Save/Catch/Drop Kick/Idle/Miss/Pass/Sidestep`, `Goalie Throw`, `Jog Forward`, `Jog Strafe Left`, `Offensive Idle`) | `https://github.com/SathvikHegde/Football-Manager` | الريبو LICENSE مكتوب MIT لكن الملفات أصول Adobe Mixamo (عظام `mixamorig5:*`، 55 AnimCurveNode، FBX 7700). رخصة الريبو لا تمتد على أصول Adobe. **مرفوضة — مصدر الرخصة غير صالح.** الملفات اتمسحت من كل مكان. |
| KayKit Character Animations 1.2 | opengameart.org/content/kaykit-character-animations | CC0 لكن مفيش ولا حركة كورة (قتال/RPG). مرفوض وظيفيًا مش قانونيًا. |

## مصادر محتاجة تسجيل دخول

| المصدر | التغطية | الحالة |
|---|---|---|
| Mixamo (رسمي) | 124 نتيجة بحث «soccer» + «Soccer Game Pack» فيه 54 أنيميشن | **محتاج Adobe ID.** الحساب على المتصفح مش مسجل دخول. المستخدم طلب ينزّل الباك ويحطه على الدريڤ؛ مستني. |

## أصول إضافية محفوظة

| الأصل | الرخصة | الحجم | ملاحظة |
|---|---|---|---|
| `footballer_oga_cc0.zip` (OpenGameArt، Rudy Phelippeau) | CC0 | 1,260,557 بايت | ملفات `.blend` فيها لاعب كورة + حركات ركل/استقبال. محتاج Blender للتصدير لـFBX. |
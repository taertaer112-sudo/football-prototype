# ASSETS — سجل أصول المشروع

> الملف ده سجل رخص. أي أصل يدخل المشروع يتسجل هنا قبل الاستخدام. ممنوع GPL. ممنوع أصل مجهول المصدر.

## ANIM-CMU — CMU Graphics Lab Motion Capture Database

| الحقل | القيمة |
|---|---|
| النوع | أنيميشن سكيليتون (FBX 7400، animation-only بدون ميش) |
| المصدر الأصلي | https://mocap.cs.cmu.edu/ |
| نسخة FBX المستخدمة | https://huggingface.co/datasets/gbionics/cmu-fbx (تحويل BVH→FBX عبر Blender 3.3.1، BVH من cgspeed.com) |
| الرخصة | CMU MoCap Database Terms — "This data is free for use in research projects. You may include this data in commercially-sold products, but you may not resell this data directly, even in converted form." — https://mocap.cs.cmu.edu/ |
| الاستخدام التجاري | مسموح (منتج يُباع) — بشرط عدم إعادة بيع البيانات نفسها حتى بعد التحويل |
| الإسناد المطلوب | "The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217." |
| مكان الإسناد في اللعبة | شاشة Credits → قسم «Motion Capture» + `docs/CREDITS.md` + `Assets/Resources/Animations/CMU/README.txt` |
| حالة التسجيل | Approved (2026-12-22) — بانتظار اختبار الاستيراد في Unity |
| الملفات | 20 ملف FBX في `Assets/Resources/Animations/CMU/` |

### الملفات

| الملف | الوصف الأصلي (CMU) | المدة (ث) | الحجم (بايت) |
|---|---|---|---|
| 09_01.fbx | run | 1.23 | 100412 |
| 09_02.fbx | run | 1.08 | 98332 |
| 09_03.fbx | run | 1.07 | 97068 |
| 09_12.fbx | navigate - walk forward, backward, sideways | 15.98 | 308604 |
| 10_01.fbx | soccer - kick ball | 6.67 | 174716 |
| 10_02.fbx | soccer - kick ball | 4.92 | 151948 |
| 10_03.fbx | soccer - kick ball | 3.02 | 127932 |
| 10_05.fbx | soccer - kick ball | 3.63 | 134988 |
| 10_06.fbx | soccer - kick ball | 4.77 | 151916 |
| 11_01.fbx | soccer - kick ball | 4.97 | 154972 |
| 127_23.fbx | Run Dive Over Roll Run | 2.91 | 126540 |
| 141_10.fbx | Toss and Catch | 4.22 | 143788 |
| 143_20.fbx | Catch And Throw | 5.42 | 160828 |
| 143_22.fbx | Catch And Throw Football | 9.09 | 210636 |
| 33_01.fbx | football - throw, catch (2 subjects - A) | 22.53 | 395308 |
| 34_01.fbx | football - throw, catch (2 subjects - B) | 22.53 | 389500 |
| 74_03.fbx | kick | 3.3 | 130428 |
| 74_04.fbx | kick | 2.62 | 121276 |
| 74_05.fbx | kick | 2.69 | 120476 |
| 74_06.fbx | kick | 2.71 | 120652 |

## REJECTED — Mixamo (نسخة مرآة GitHub)

| الحقل | القيمة |
|---|---|
| الأصل | 18 ملف أنيميشن كورة بأسماء Mixamo |
| المصدر اللي اتحمّل منه | https://github.com/SathvikHegde/Football-Manager (LICENSE: MIT) |
| سبب الرفض | **مصدر الرخصة غير صالح.** ملفات FBX هي أصول Adobe Mixamo (`mixamorig5:*`, FBX 7700)، ورخصة الريبو MIT لا تمتد على أصول Adobe. |
| القرار | مرفوضة نهائيًا — اتمسحت من كل مكان في 2026-12-22 |
| البديل | Mixamo الرسمي بحساب Adobe ID (بانتظار تنزيل المستخدم) |

## ASSETS-FOOTBALLER-OGA — OpenGameArt footballer

| الحقل | القيمة |
|---|---|
| النوع | مشروع Blender (`.blend`) فيه لاعب كورة + حركات |
| المصدر | https://opengameart.org/content/a-footballer-with-some-animation |
| الرخصة | CC0 |
| الحالة | Approved — محتاج تصدير من Blender لـFBX قبل الاستخدام في Unity |
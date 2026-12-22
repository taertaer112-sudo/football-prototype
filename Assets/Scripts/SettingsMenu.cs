using UnityEngine;
using UnityEngine.UI;

// In-game settings: graphics tier and frame-rate target.
// Everything applies immediately (no restart) and is saved by QualitySelector.
public class SettingsMenu : MonoBehaviour
{
    GameObject panel;
    Text tierValue, fpsValue;

    void Start()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        Button gear = MakeButton(transform, "SETTINGS", font, new Vector2(-40f, -40f), new Vector2(190f, 58f), new Vector2(1f, 1f));
        gear.onClick.AddListener(Toggle);

        panel = new GameObject("SettingsPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(transform, false);
        var prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = Vector2.zero;
        prt.sizeDelta = new Vector2(780f, 430f);
        panel.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.10f, 0.93f);

        MakeText(panel.transform, "GRAPHICS", font, new Vector2(40f, -40f), new Vector2(300f, 40f), TextAnchor.MiddleLeft, 30);
        Button auto = MakeButton(panel.transform, "AUTO", font, new Vector2(40f, -95f), new Vector2(210f, 64f), new Vector2(0f, 1f));
        Button high = MakeButton(panel.transform, "HIGH", font, new Vector2(265f, -95f), new Vector2(210f, 64f), new Vector2(0f, 1f));
        Button mobile = MakeButton(panel.transform, "MOBILE", font, new Vector2(490f, -95f), new Vector2(210f, 64f), new Vector2(0f, 1f));
        tierValue = MakeText(panel.transform, "", font, new Vector2(40f, -170f), new Vector2(700f, 36f), TextAnchor.MiddleLeft, 23);

        MakeText(panel.transform, "FRAME RATE", font, new Vector2(40f, -215f), new Vector2(300f, 40f), TextAnchor.MiddleLeft, 30);
        Button fa = MakeButton(panel.transform, "AUTO", font, new Vector2(40f, -270f), new Vector2(160f, 64f), new Vector2(0f, 1f));
        Button f30 = MakeButton(panel.transform, "30", font, new Vector2(215f, -270f), new Vector2(160f, 64f), new Vector2(0f, 1f));
        Button f60 = MakeButton(panel.transform, "60", font, new Vector2(390f, -270f), new Vector2(160f, 64f), new Vector2(0f, 1f));
        Button f120 = MakeButton(panel.transform, "120", font, new Vector2(565f, -270f), new Vector2(160f, 64f), new Vector2(0f, 1f));
        fpsValue = MakeText(panel.transform, "", font, new Vector2(40f, -350f), new Vector2(700f, 36f), TextAnchor.MiddleLeft, 23);

        Button close = MakeButton(panel.transform, "CLOSE", font, new Vector2(590f, -20f), new Vector2(160f, 52f), new Vector2(0f, 1f));
        close.onClick.AddListener(Toggle);

        auto.onClick.AddListener(() => Pick("auto"));
        high.onClick.AddListener(() => Pick("high"));
        mobile.onClick.AddListener(() => Pick("mobile"));
        fa.onClick.AddListener(() => PickFps("auto"));
        f30.onClick.AddListener(() => PickFps("30"));
        f60.onClick.AddListener(() => PickFps("60"));
        f120.onClick.AddListener(() => PickFps("120"));

        panel.SetActive(false);
        Refresh();
    }

    void Pick(string tier) { if (QualitySelector.Instance != null) QualitySelector.Instance.SetTier(tier); Refresh(); }
    void PickFps(string fps) { if (QualitySelector.Instance != null) QualitySelector.Instance.SetFps(fps); Refresh(); }
    void Toggle() { panel.SetActive(!panel.activeSelf); Refresh(); }

    void Refresh()
    {
        if (tierValue == null) return;
        tierValue.text = "Tier: " + QualitySelector.TierSetting + "    running: " + (QualitySelector.IsHighTier ? "High" : "Mobile")
                       + (QualitySelector.BenchmarkDone ? "    benchmark: " + QualitySelector.MeasuredFps + " fps" : "    benchmark: ...");
        fpsValue.text = "Target: " + QualitySelector.FpsSetting + "    current: " + Application.targetFrameRate + " fps";
    }

    void Update() { if (panel != null && panel.activeSelf) Refresh(); }

    static Button MakeButton(Transform parent, string label, Font font, Vector2 pos, Vector2 size, Vector2 anchor)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(anchor.x, anchor.y);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(0.16f, 0.34f, 0.62f, 0.95f);
        var t = MakeText(go.transform, label, font, Vector2.zero, size, TextAnchor.MiddleCenter, 26);
        var trt = t.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        return go.GetComponent<Button>();
    }

    static Text MakeText(Transform parent, string value, Font font, Vector2 pos, Vector2 size, TextAnchor align, int fontSize)
    {
        var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.GetComponent<Text>();
        t.font = font; t.text = value; t.fontSize = fontSize; t.alignment = align;
        t.color = Color.white; t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }
}

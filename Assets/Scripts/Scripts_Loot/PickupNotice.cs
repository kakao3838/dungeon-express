using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 아이템·재화를 얻었을 때 화면 오른쪽 아래에 "+ 50 골드"처럼 잠깐 보여주는 알림.
// 사용: PickupNotice.Show("+ 50 골드");
// 첫 호출 때 스스로 화면을 만들기 때문에 씬에 따로 놓지 않아도 된다.
public class PickupNotice : MonoBehaviour
{
    private const string SettingsPath = "PickupNoticeSettings"; // Resources 폴더의 애셋 이름

    private static PickupNotice instance;

    private RectTransform container;
    private PickupNoticeSettings settings;
    private readonly List<GameObject> lines = new List<GameObject>();

    public static void Show(string message)
    {
        if (instance == null) instance = Create();
        instance.AddLine(message);
    }

    static PickupNotice Create()
    {
        var go = new GameObject("PickupNotice");
        DontDestroyOnLoad(go);

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60; // 태블릿 메뉴(100)보다 아래

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var notice = go.AddComponent<PickupNotice>();
        notice.settings = Resources.Load<PickupNoticeSettings>(SettingsPath);
        if (notice.settings == null)
            Debug.LogWarning("[PickupNotice] Resources/" + SettingsPath + " 애셋이 없어서 기본 글꼴을 씁니다. 한글이 네모로 보이면 애셋을 만들어 주세요.");

        // 오른쪽 아래에서 위로 쌓이는 칸 (새 알림이 맨 아래)
        var containerGo = new GameObject("Container", typeof(RectTransform));
        containerGo.transform.SetParent(go.transform, false);
        var rt = (RectTransform)containerGo.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-40f, 40f); // 오른쪽·아래 여백
        rt.sizeDelta = new Vector2(600f, 0f);

        var layout = containerGo.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.LowerRight;
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var fitter = containerGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        notice.container = rt;
        return notice;
    }

    void AddLine(string message)
    {
        var line = new GameObject("Line", typeof(RectTransform), typeof(CanvasGroup));
        line.transform.SetParent(container, false);

        var bg = line.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.65f);
        bg.raycastTarget = false;

        var row = line.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(24, 24, 10, 10);
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(line.transform, false);
        var text = textGo.AddComponent<TextMeshProUGUI>();
        text.font = settings != null && settings.font != null ? settings.font : TMP_Settings.defaultFontAsset;
        text.fontSize = settings != null ? settings.fontSize : 30f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.MidlineRight;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = message;

        lines.Add(line);
        int max = settings != null ? settings.maxLines : 5;
        while (lines.Count > max) Remove(lines[0]);

        LayoutRebuilder.ForceRebuildLayoutImmediate(container);
        StartCoroutine(Lifetime(line));
    }

    IEnumerator Lifetime(GameObject line)
    {
        float show = settings != null ? settings.showSeconds : 2.5f;
        float fade = settings != null ? settings.fadeSeconds : 0.4f;

        // 시간이 멈춰 있어도(태블릿, 일시정지) 줄어들도록 unscaled 시간을 씀
        yield return new WaitForSecondsRealtime(show);
        if (line == null) yield break;

        var group = line.GetComponent<CanvasGroup>();
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            if (line == null) yield break;
            group.alpha = 1f - t / fade;
            yield return null;
        }
        Remove(line);
    }

    void Remove(GameObject line)
    {
        if (line == null) return;
        lines.Remove(line);
        line.SetActive(false); // Destroy는 프레임 끝에 일어나서, 쌓이는 칸이 바로 다시 정렬되게 먼저 끔
        Destroy(line);
    }
}
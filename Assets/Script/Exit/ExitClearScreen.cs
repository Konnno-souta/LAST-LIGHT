using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 脱出した時のクリア画面。シーンに置かなくてよい(ExitClearScreen.Show で自動で作る)。
/// 白い光 → 暗転 → 「ESCAPED / 脱出成功」とクリアタイム → ボタン(タイトルへ / もう一度)。
/// </summary>
public class ExitClearScreen : MonoBehaviour
{
    private float clearTime;
    private string titleScene;
    private TMP_FontAsset font;

    private Image white;
    private Image black;
    private CanvasGroup texts;
    private CanvasGroup buttons;

    public static void Show(float clearTimeSeconds, string titleSceneName)
    {
        GameObject go = new GameObject("[ExitClearScreen]");
        ExitClearScreen s = go.AddComponent<ExitClearScreen>();
        s.clearTime = clearTimeSeconds;
        s.titleScene = titleSceneName;
        s.Build();
        s.StartCoroutine(s.Play());
    }

    private void Build()
    {
        // 今のシーンの日本語フォントを借りる
        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.font != null) { font = t.font; break; }
        }

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        white = FullImage("White", new Color(1f, 0.97f, 0.9f, 0f));
        black = FullImage("Black", new Color(0f, 0f, 0f, 0f));

        GameObject tg = new GameObject("Texts", typeof(RectTransform));
        tg.transform.SetParent(transform, false);
        Stretch(tg.GetComponent<RectTransform>());
        texts = tg.AddComponent<CanvasGroup>();
        texts.alpha = 0f;

        AddText(tg.transform, "ESCAPED", 150, new Vector2(0, 170), new Color(0.95f, 0.9f, 0.8f), FontStyles.Bold, 18f);
        AddText(tg.transform, "脱出成功", 60, new Vector2(0, 50), new Color(0.85f, 0.2f, 0.2f), FontStyles.Bold, 0f);
        int m = Mathf.FloorToInt(clearTime / 60f);
        int sec = Mathf.FloorToInt(clearTime % 60f);
        AddText(tg.transform, "クリアタイム  " + m.ToString("00") + ":" + sec.ToString("00"), 40, new Vector2(0, -40), new Color(0.8f, 0.8f, 0.8f), FontStyles.Normal, 0f);
        AddText(tg.transform, "あなたは、あの施設から生きて出られた。", 30, new Vector2(0, -110), new Color(0.6f, 0.6f, 0.6f), FontStyles.Normal, 0f);

        GameObject bg = new GameObject("Buttons", typeof(RectTransform));
        bg.transform.SetParent(transform, false);
        Stretch(bg.GetComponent<RectTransform>());
        buttons = bg.AddComponent<CanvasGroup>();
        buttons.alpha = 0f;
        buttons.interactable = false;
        buttons.blocksRaycasts = false;

        AddButton(bg.transform, "タイトルへ", new Vector2(-190, -250), GoTitle);
        AddButton(bg.transform, "もう一度", new Vector2(190, -250), Retry);
    }

    private IEnumerator Play()
    {
        // 光があふれる
        yield return Fade(white, 0f, 1f, 1.2f);
        yield return new WaitForSecondsRealtime(0.4f);

        // 世界の音を止める
        SEManager.SilenceWorld = true;
        if (BGMPlayer.Instance != null) BGMPlayer.Instance.FadeOutAll(1.5f);

        // 暗転
        black.color = new Color(0f, 0f, 0f, 1f);
        yield return Fade(white, 1f, 0f, 1.5f);
        Time.timeScale = 0f;

        // 文字とボタン
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 1.5f;
            texts.alpha = Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.5f);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.6f;
            buttons.alpha = t;
            yield return null;
        }
        buttons.interactable = true;
        buttons.blocksRaycasts = true;
    }

    private IEnumerator Fade(Image img, float a0, float a1, float time)
    {
        float t = 0f;
        Color c = img.color;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, time);
            c.a = Mathf.Lerp(a0, a1, Mathf.SmoothStep(0f, 1f, t));
            img.color = c;
            yield return null;
        }
    }

    private void GoTitle()
    {
        Time.timeScale = 1f;
        buttons.interactable = false;
        LoadingScreen.Load(titleScene);
    }

    private void Retry()
    {
        Time.timeScale = 1f;
        buttons.interactable = false;
        LoadingScreen.Load(SceneManager.GetActiveScene().name);
    }

    // ---------------- UI を作る道具 ----------------

    private Image FullImage(string objName, Color color)
    {
        GameObject g = new GameObject(objName, typeof(RectTransform));
        g.transform.SetParent(transform, false);
        Stretch(g.GetComponent<RectTransform>());
        Image img = g.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private TMP_Text AddText(Transform parent, string text, float size, Vector2 pos, Color color, FontStyles style, float spacing)
    {
        GameObject g = new GameObject("Text", typeof(RectTransform));
        g.transform.SetParent(parent, false);
        RectTransform r = g.GetComponent<RectTransform>();
        r.sizeDelta = new Vector2(1600, size * 1.4f);
        r.anchoredPosition = pos;
        TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = style;
        t.characterSpacing = spacing;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    private void AddButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        GameObject g = new GameObject("Button_" + label, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        RectTransform r = g.GetComponent<RectTransform>();
        r.sizeDelta = new Vector2(320, 80);
        r.anchoredPosition = pos;
        Image img = g.AddComponent<Image>();
        img.color = new Color(0.12f, 0.12f, 0.12f, 0.9f);
        Button b = g.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.normalColor = new Color(0.12f, 0.12f, 0.12f, 0.9f);
        cb.highlightedColor = new Color(0.45f, 0.08f, 0.08f, 1f);
        cb.pressedColor = new Color(0.6f, 0.1f, 0.1f, 1f);
        cb.selectedColor = cb.highlightedColor;
        b.colors = cb;
        b.onClick.AddListener(onClick);
        g.AddComponent<UIButtonSE>();

        TMP_Text t = AddText(g.transform, label, 36, Vector2.zero, Color.white, FontStyles.Bold, 4f);
        RectTransform tr = t.rectTransform;
        tr.sizeDelta = new Vector2(320, 80);
    }
}

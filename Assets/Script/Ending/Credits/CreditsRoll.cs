using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// スタッフロール。下から上へ、文字が流れる。
/// 流れおわったら「Thanks for playing」→ 数秒後にタイトルへ戻る。
///
/// 文字の書き方(Credits の欄):
///   ## LAST LIGHT   … 大きいタイトル
///   # 制作           … 見出し(小さく、色つき)
///   ふつうの行       … 名前など
///     (空白2つ)で始まる行 … 小さい補足
///   ---              … 大きいすきま
///   (空の行)        … 小さいすきま
///
/// Esc: すぐ「Thanks for playing」へ / Space・Enter・クリックを押している間: 4倍速
/// </summary>
public class CreditsRoll : MonoBehaviour
{
    public enum Column { Center, Right, Left }

    [Header("文字")]
    public TMP_FontAsset font;
    [TextArea(12, 40)]
    public string credits =
        "## LAST LIGHT\n" +
        "---\n" +
        "# 制作\n" +
        "Konnno-souta\n" +
        "\n" +
        "# 企画・ゲームデザイン\n" +
        "Konnno-souta\n" +
        "\n" +
        "# プログラム\n" +
        "Konnno-souta\n" +
        "\n" +
        "# マップ・レベルデザイン\n" +
        "Konnno-souta\n" +
        "\n" +
        "# サウンド\n" +
        "Konnno-souta\n" +
        "---\n" +
        "# ゲームエンジン\n" +
        "Unity 6.3 LTS\n" +
        "  Universal Render Pipeline\n" +
        "\n" +
        "# 開発言語\n" +
        "C#\n" +
        "---\n" +
        "# 3Dモデル・アセット\n" +
        "SciFi Warehouse Kit\n" +
        "Shadowlop\n" +
        "SpaceSkies Free\n" +
        "---\n" +
        "# フォント\n" +
        "07鉄瓶ゴシック\n" +
        "源暎ラテゴ / 源暎ラテミン\n" +
        "源暎モノコード\n" +
        "IPAex明朝\n" +
        "ふぉんとうは怖い明朝体\n" +
        "onryou\n" +
        "x12y20pxScanLine / x14y20pxScoreDozer\n" +
        "---\n" +
        "# 音楽\n" +
        "eternal darkness\n" +
        "  Maniira（DOVA-SYNDROME）\n" +
        "\n" +
        "Ambient Horror Track 01\n" +
        "  Music by Cleyton Kauffman (CC0)\n" +
        "Paranoid Truth\n" +
        "  OpenGameArt.org\n" +
        "---\n" +
        "# 効果音\n" +
        "Kenney\n" +
        "  Interface Sounds / UI Audio / Sci-Fi Sounds\n" +
        "  Impact Sounds / RPG Audio\n" +
        "\n" +
        "OpenGameArt.org\n" +
        "  Door Open Door Close Set / old elevator door\n" +
        "  breathing tired / Monster snarls\n" +
        "  silent beast growls / Evil creature\n" +
        "  Monster Sound Pack / Game Over IV\n" +
        "  String and piano horror stings\n" +
        "\n" +
        "Freesound.org\n" +
        "  心臓の音\n" +
        "---\n" +
        "# Special Thanks\n" +
        "プレイしてくれた、あなた\n";

    [Tooltip("文字を置く場所。Right なら、左側に化け物がよく見える")]
    public Column column = Column.Right;

    [Header("時間")]
    [Tooltip("始まってから流れはじめるまで(秒)")]
    public float startDelay = 2.5f;
    [Tooltip("全部が流れおわるまで(秒)")]
    public float scrollSeconds = 80f;
    public string thanksText = "Thanks for playing";
    [Tooltip("Thanks for playing を出している秒数")]
    public float thanksHold = 4f;

    [Header("おわったら")]
    public string titleSceneName = "Titlle";

    [Header("音楽")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Tooltip("オンなら、曲の長さに合わせて文字の流れる速さを決め、曲の終わりでタイトルへ戻る")]
    public bool fitToMusic = true;

    private RectTransform content;
    private Image black;
    private CanvasGroup thanksGroup;
    private TextMeshProUGUI thanks;
    private AudioSource musicSource;
    private bool skip;

    private static readonly Color HeaderColor = new Color(0.75f, 0.22f, 0.2f);
    private static readonly Color NameColor = new Color(0.9f, 0.88f, 0.84f);
    private static readonly Color NoteColor = new Color(0.6f, 0.58f, 0.55f);

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.volume = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Build();
        StartCoroutine(Run());
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) skip = true;
    }

    private IEnumerator Run()
    {
        if (music != null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.clip = music;
            musicSource.loop = !fitToMusic;
            musicSource.volume = 0f;
            musicSource.Play();
        }

        // 黒からふわっと明るく
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 3f;
            SetBlack(1f - Mathf.SmoothStep(0f, 1f, t));
            if (musicSource != null) musicSource.volume = musicVolume * t;
            yield return null;
        }
        SetBlack(0f);

        float wait = startDelay;
        while (wait > 0f && !skip) { wait -= Time.deltaTime; yield return null; }

        // 流す
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        float screenH = ((RectTransform)content.parent).rect.height;
        float total = content.rect.height + screenH;
        float seconds = scrollSeconds;
        if (fitToMusic && music != null)
        {
            // 曲の終わりに合わせる: 曲の長さ − (始まりの暗転と待ち) − (Thanks for playing と最後の暗転)
            float used = 3f + startDelay + 0.5f + 2.2f + thanksHold + 2.5f;
            seconds = Mathf.Max(40f, music.length - used);
        }
        float speed = total / Mathf.Max(5f, seconds);
        float y = 0f;
        while (y < total && !skip)
        {
            bool fast = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Return) || Input.GetMouseButton(0);
            y += speed * (fast ? 4f : 1f) * Time.deltaTime;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
            yield return null;
        }

        // 飛ばした時は、残りの文字を消す
        if (skip)
        {
            CanvasGroup cg = content.GetComponent<CanvasGroup>();
            float f = 1f;
            while (f > 0f) { f -= Time.deltaTime * 2f; cg.alpha = f; yield return null; }
        }

        // Thanks for playing
        yield return new WaitForSeconds(0.5f);
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 2.2f;
            float k = Mathf.SmoothStep(0f, 1f, t);
            thanksGroup.alpha = k;
            thanks.characterSpacing = Mathf.Lerp(24f, 8f, k);
            yield return null;
        }
        yield return new WaitForSeconds(thanksHold);

        // 暗くしてタイトルへ
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 2.5f;
            SetBlack(t);
            if (musicSource != null) musicSource.volume = musicVolume * (1f - t);
            yield return null;
        }
        SetBlack(1f);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        LoadingScreen.Load(titleSceneName);
    }

    // =====================================================================
    // 画面を作る
    // =====================================================================
    private void Build()
    {
        if (font == null)
        {
            foreach (TMP_Text tx in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tx.font != null) { font = tx.font; break; }
            }
        }

        GameObject cgo = new GameObject("CreditsCanvas");
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // 文字の後ろを少し暗くする(読みやすくする)
        if (column != Column.Center)
        {
            GameObject shade = new GameObject("Shade", typeof(RectTransform));
            shade.transform.SetParent(cgo.transform, false);
            RectTransform srt = shade.GetComponent<RectTransform>();
            bool right = column == Column.Right;
            srt.anchorMin = new Vector2(right ? 0.45f : 0f, 0f);
            srt.anchorMax = new Vector2(right ? 1f : 0.55f, 1f);
            srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            RawImage ri = shade.AddComponent<RawImage>();
            ri.texture = Gradient(right);
            ri.raycastTarget = false;
        }

        // 流れる文字
        GameObject rollArea = new GameObject("Roll", typeof(RectTransform));
        rollArea.transform.SetParent(cgo.transform, false);
        RectTransform area = rollArea.GetComponent<RectTransform>();
        area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
        area.offsetMin = Vector2.zero; area.offsetMax = Vector2.zero;
        rollArea.AddComponent<RectMask2D>();

        float x = column == Column.Right ? 500f : (column == Column.Left ? -500f : 0f);
        GameObject cont = new GameObject("Content", typeof(RectTransform));
        cont.transform.SetParent(rollArea.transform, false);
        content = cont.GetComponent<RectTransform>();
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(820f, 0f);
        content.anchoredPosition = new Vector2(x, 0f);
        cont.AddComponent<CanvasGroup>();
        VerticalLayoutGroup v = cont.AddComponent<VerticalLayoutGroup>();
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true; v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        v.spacing = 6f;
        ContentSizeFitter fit = cont.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        foreach (string raw in (credits ?? "").Replace("\r", "").Split('\n'))
        {
            string line = raw.TrimEnd();
            if (line.Length == 0) { Spacer(40f); continue; }
            if (line.Trim() == "---") { Spacer(150f); continue; }
            if (line.StartsWith("## ")) { Line(line.Substring(3), 76, NameColor, 16f, FontStyles.Bold); continue; }
            if (line.StartsWith("# ")) { Line(line.Substring(2), 28, HeaderColor, 6f, FontStyles.Normal); continue; }
            if (line.StartsWith("  ")) { Line(line.Trim(), 28, NoteColor, 1f, FontStyles.Normal); continue; }
            Line(line, 42, NameColor, 2f, FontStyles.Normal);
        }

        // Thanks for playing
        GameObject tg = new GameObject("Thanks", typeof(RectTransform));
        tg.transform.SetParent(cgo.transform, false);
        RectTransform trt = tg.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        thanksGroup = tg.AddComponent<CanvasGroup>();
        thanksGroup.alpha = 0f;
        GameObject tt = new GameObject("Text", typeof(RectTransform));
        tt.transform.SetParent(tg.transform, false);
        RectTransform ttr = tt.GetComponent<RectTransform>();
        ttr.anchorMin = Vector2.zero; ttr.anchorMax = Vector2.one;
        ttr.offsetMin = Vector2.zero; ttr.offsetMax = Vector2.zero;
        thanks = tt.AddComponent<TextMeshProUGUI>();
        if (font != null) thanks.font = font;
        thanks.text = thanksText;
        thanks.fontSize = 84;
        thanks.color = NameColor;
        thanks.alignment = TextAlignmentOptions.Center;
        thanks.raycastTarget = false;

        // 黒い幕(いちばん上)
        GameObject bg = new GameObject("Black", typeof(RectTransform));
        bg.transform.SetParent(cgo.transform, false);
        RectTransform brt = bg.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
        black = bg.AddComponent<Image>();
        black.raycastTarget = false;
        SetBlack(1f);
    }

    private void Line(string text, float size, Color color, float spacing, FontStyles style)
    {
        GameObject go = new GameObject("Line", typeof(RectTransform));
        go.transform.SetParent(content, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.characterSpacing = spacing;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
    }

    private void Spacer(float h)
    {
        GameObject go = new GameObject("Space", typeof(RectTransform));
        go.transform.SetParent(content, false);
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.minHeight = h;
        le.preferredHeight = h;
    }

    private void SetBlack(float a)
    {
        if (black != null) black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
    }

    private static Texture2D Gradient(bool darkOnRight)
    {
        Texture2D tex = new Texture2D(64, 1, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < 64; i++)
        {
            float u = i / 63f;
            float k = darkOnRight ? u : 1f - u;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.6f)) * 0.72f;
            tex.SetPixel(i, 0, new Color(0f, 0f, 0f, a));
        }
        tex.Apply();
        return tex;
    }
}

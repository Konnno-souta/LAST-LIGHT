using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 脱出した時の演出。シーンに置かなくてよい(ExitDoor が自動で作る)。
///  1. ゲームを止めて、カメラをドアの前へ動かす
///  2. ドアの奥の暗闇へ、カメラが吸い込まれる
///  3. 真っ暗な中に「○○は無事に小型船に乗り、脱出した」→ ふわりと消える
///  4. 「ゲームクリア」とクリアタイム
///  5. エンドロールのシーン(EndCredits)へ
/// </summary>
public class EscapeEnding : MonoBehaviour
{
    [System.Serializable]
    public class Settings
    {
        [Header("文章")]
        [Tooltip("主人公の名前。文章の {0} に入る")]
        public string heroName = "あなた";
        [TextArea(2, 4)]
        public string storyText = "{0}は無事に小型船に乗り、\n脱出した";
        public string clearText = "ゲームクリア";
        public string timeLabel = "クリアタイム";

        [Header("シーン")]
        public string creditsSceneName = "EndCredits";
        public string titleSceneName = "Titlle";

        [Header("カメラ: ドアの前へ")]
        public float approachTime = 1.6f;
        [Tooltip("ドアの何m手前で止まるか")]
        public float approachDistance = 3.2f;

        [Header("カメラ: 暗闇へ吸い込まれる")]
        public float suckTime = 2.8f;
        [Tooltip("ドアの奥へ何m進むか")]
        public float suckDepth = 7f;
        [Tooltip("吸い込まれる時に、視野角をどれだけ広げるか")]
        public float suckFovAdd = 30f;
        [Tooltip("吸い込まれる時に、カメラをどれだけ傾けるか(度)")]
        public float suckRoll = 12f;

        [Header("文章の時間(秒)")]
        public float storyFadeIn = 2.2f;
        public float storyHold = 4f;
        public float storyFadeOut = 2.4f;
        public float clearFadeIn = 1.6f;
        public float clearHold = 5f;
        public float clearFadeOut = 1.6f;
    }

    /// <summary>最後にクリアした時間(秒)。エンドロールでも使える</summary>
    public static float LastClearTime;

    private Settings s;
    private float clearTime;
    private Camera cam;
    private float baseFov = 60f;
    private TMP_FontAsset font;

    private Image black;
    private TextMeshProUGUI story;
    private TextMeshProUGUI clearLabel;
    private TextMeshProUGUI timeText;
    private CanvasGroup storyGroup;
    private CanvasGroup clearGroup;

    private Vector3 approachPos;
    private Quaternion approachRot;

    // =====================================================================
    // 準備
    // =====================================================================
    public static EscapeEnding Prepare(float clearTimeSeconds, Settings settings)
    {
        LastClearTime = clearTimeSeconds;

        GameObject go = new GameObject("[EscapeEnding]");
        DontDestroyOnLoad(go);
        EscapeEnding e = go.AddComponent<EscapeEnding>();
        e.s = settings ?? new Settings();
        e.clearTime = clearTimeSeconds;
        e.StopGameplay();
        e.Build();
        return e;
    }

    /// <summary>プレイヤー、敵、UI などを止める</summary>
    private void StopGameplay()
    {
        Time.timeScale = 1f;

        HashSet<string> stopTypes = new HashSet<string>
        {
            "HorrorPlayerController", "HorrorCameraFollow", "ShadowlopEnemyAI", "PlayerHealth",
            "FlashlightBatteryUI", "InventoryUI", "GameOverScreen", "HeartbeatSE", "EnemySE",
            "PlayerSE", "StaminaSlider", "ItemPickup", "KeyDoor", "VideoModeUI"
        };
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (mb == null || mb == this) continue;
            if (stopTypes.Contains(mb.GetType().Name)) mb.enabled = false;
        }

        foreach (NavMeshAgent agent in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
        }

        // ゲームの UI をかくす
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c != null && c.isRootCanvas) c.enabled = false;
        }

        if (BGMPlayer.Instance != null) BGMPlayer.Instance.FadeOutAll(3f);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        cam = Camera.main;
        if (cam == null) cam = FindFirstObjectByType<Camera>();
        if (cam != null)
        {
            baseFov = cam.fieldOfView;
            cam.transform.SetParent(null, true);
        }

        // 日本語のフォントを借りる
        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.font != null && t.font != TMP_Settings.defaultFontAsset) { font = t.font; break; }
        }
    }

    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 950;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject bg = new GameObject("Black", typeof(RectTransform));
        bg.transform.SetParent(transform, false);
        Stretch(bg.GetComponent<RectTransform>());
        black = bg.AddComponent<Image>();
        black.color = new Color(0f, 0f, 0f, 0f);
        black.raycastTarget = false;

        storyGroup = NewGroup("Story");
        story = NewText(storyGroup.transform, string.Format(s.storyText, s.heroName), 54, new Vector2(0, 0), new Color(0.88f, 0.86f, 0.82f));
        story.lineSpacing = 30f;

        clearGroup = NewGroup("Clear");
        clearLabel = NewText(clearGroup.transform, s.clearText, 110, new Vector2(0, 60), new Color(0.95f, 0.93f, 0.88f));
        clearLabel.characterSpacing = 18f;
        timeText = NewText(clearGroup.transform, s.timeLabel + "　" + FormatTime(clearTime), 44, new Vector2(0, -80), new Color(0.75f, 0.72f, 0.68f));
        timeText.characterSpacing = 6f;
    }

    // =====================================================================
    // 暗闇の箱(ドアの奥)
    // =====================================================================
    public void MakeVoid(Vector3 doorCenter, Vector3 outward, Vector2 doorSize)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        Material m = new Material(sh);
        m.color = Color.black;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.black);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);

        GameObject root = new GameObject("ExitVoid");
        root.transform.position = doorCenter + outward * 0.35f;
        root.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);

        float w = doorSize.x + 2f, h = doorSize.y + 2f, d = s.suckDepth + 8f;
        // 奥、左、右、上、下(全部、内側から見えるように両面)
        AddQuad(root.transform, m, new Vector3(0, 0, d), Quaternion.identity, new Vector2(w, h));
        AddQuad(root.transform, m, new Vector3(-w * 0.5f, 0, d * 0.5f), Quaternion.Euler(0, 90, 0), new Vector2(d, h));
        AddQuad(root.transform, m, new Vector3(w * 0.5f, 0, d * 0.5f), Quaternion.Euler(0, -90, 0), new Vector2(d, h));
        AddQuad(root.transform, m, new Vector3(0, h * 0.5f, d * 0.5f), Quaternion.Euler(-90, 0, 0), new Vector2(w, d));
        AddQuad(root.transform, m, new Vector3(0, -h * 0.5f, d * 0.5f), Quaternion.Euler(90, 0, 0), new Vector2(w, d));
    }

    private static void AddQuad(Transform parent, Material m, Vector3 pos, Quaternion rot, Vector2 size)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.localPosition = pos;
        q.transform.localRotation = rot;
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        MeshRenderer r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // =====================================================================
    // カメラ
    // =====================================================================
    public IEnumerator MoveToDoor(Vector3 doorCenter, Vector3 outward)
    {
        approachPos = doorCenter - outward * s.approachDistance;
        approachRot = Quaternion.LookRotation(doorCenter - approachPos, Vector3.up);
        if (cam == null) yield break;

        Vector3 p0 = cam.transform.position;
        Quaternion r0 = cam.transform.rotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, s.approachTime);
            float k = Mathf.SmoothStep(0f, 1f, t);
            cam.transform.position = Vector3.Lerp(p0, approachPos, k);
            cam.transform.rotation = Quaternion.Slerp(r0, approachRot, k);
            yield return null;
        }
    }

    public void Run(Vector3 doorCenter, Vector3 outward)
    {
        StartCoroutine(RunAll(doorCenter, outward));
    }

    private IEnumerator RunAll(Vector3 doorCenter, Vector3 outward)
    {
        // ---- 吸い込まれる ----
        AudioSource whoosh = SEManager.Play(SEManager.Bank.stinger, 0.8f, 0.6f);
        if (whoosh != null) whoosh.ignoreListenerVolume = true;

        Vector3 goal = doorCenter + outward * s.suckDepth;
        float startVolume = AudioListener.volume;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, s.suckTime);
            float e = Mathf.Pow(Mathf.Clamp01(t), 2.4f);   // だんだん速く
            if (cam != null)
            {
                Vector3 shake = Random.insideUnitSphere * 0.04f * e;
                cam.transform.position = Vector3.LerpUnclamped(approachPos, goal, e) + shake;
                float roll = s.suckRoll * e * Mathf.Sin(t * 5f);
                cam.transform.rotation = approachRot * Quaternion.Euler(0f, 0f, roll);
                cam.fieldOfView = baseFov + s.suckFovAdd * e;
            }
            SetBlack(Smooth(0.35f, 0.9f, t));
            AudioListener.volume = startVolume * (1f - Smooth(0.15f, 1f, t));
            yield return null;
        }
        SetBlack(1f);
        AudioListener.volume = 0f;
        if (cam != null)
        {
            // 何も映さない黒いカメラにする(カメラを消すと「No cameras rendering」になるため)
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 0;
        }

        yield return new WaitForSecondsRealtime(1f);

        // ---- 「○○は無事に小型船に乗り、脱出した」----
        yield return FadeIn(storyGroup, story.rectTransform, s.storyFadeIn, new Vector2(0, -12));
        yield return new WaitForSecondsRealtime(s.storyHold);
        yield return FloatAway(storyGroup, story, s.storyFadeOut);

        yield return new WaitForSecondsRealtime(1f);

        // ---- 「ゲームクリア」とクリアタイム ----
        AudioSource jingle = SEManager.Play(SEManager.Bank.gameStart, 0.6f, 0.7f);
        if (jingle != null) jingle.ignoreListenerVolume = true;
        clearGroup.transform.localScale = Vector3.one * 1.08f;
        float u = 0f;
        while (u < 1f)
        {
            u += Time.unscaledDeltaTime / Mathf.Max(0.05f, s.clearFadeIn);
            float k = Mathf.SmoothStep(0f, 1f, u);
            clearGroup.alpha = k;
            clearGroup.transform.localScale = Vector3.one * Mathf.Lerp(1.08f, 1f, k);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(s.clearHold);
        u = 0f;
        while (u < 1f)
        {
            u += Time.unscaledDeltaTime / Mathf.Max(0.05f, s.clearFadeOut);
            clearGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, u);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.6f);

        // ---- エンドロールへ ----
        AudioListener.volume = 1f;
        if (Application.CanStreamedLevelBeLoaded(s.creditsSceneName))
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(s.creditsSceneName);
            while (!op.isDone) yield return null;
            yield return null;   // エンドロール側の黒い幕が出るまで待つ
        }
        else
        {
            Debug.LogWarning("[脱出] シーン「" + s.creditsSceneName + "」が Build Settings にありません。タイトルへ戻ります。");
            LoadingScreen.Load(s.titleSceneName);
            yield return new WaitForSecondsRealtime(1f);
        }
        Destroy(gameObject);
    }

    // =====================================================================
    // 文字の動き
    // =====================================================================
    private IEnumerator FadeIn(CanvasGroup g, RectTransform rt, float time, Vector2 fromOffset)
    {
        Vector2 home = rt.anchoredPosition;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, time);
            float k = Mathf.SmoothStep(0f, 1f, t);
            g.alpha = k;
            rt.anchoredPosition = Vector2.Lerp(home + fromOffset, home, k);
            yield return null;
        }
    }

    /// <summary>ふわりと消える: 少し上へ浮きながら、文字の間が広がって、うすくなる</summary>
    private IEnumerator FloatAway(CanvasGroup g, TextMeshProUGUI text, float time)
    {
        RectTransform rt = text.rectTransform;
        Vector2 home = rt.anchoredPosition;
        float spacing = text.characterSpacing;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, time);
            float k = Mathf.SmoothStep(0f, 1f, t);
            g.alpha = 1f - k;
            rt.anchoredPosition = home + new Vector2(0f, 40f * k);
            text.characterSpacing = spacing + 14f * k;
            g.transform.localScale = Vector3.one * (1f + 0.05f * k);
            yield return null;
        }
        g.alpha = 0f;
    }

    // =====================================================================
    // 道具
    // =====================================================================
    private void SetBlack(float a)
    {
        black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
    }

    private static float Smooth(float a, float b, float t)
    {
        float k = Mathf.Clamp01((t - a) / (b - a));
        return k * k * (3f - 2f * k);
    }

    public static string FormatTime(float sec)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(sec));
        int h = total / 3600, m = (total / 60) % 60, s = total % 60;
        return h > 0 ? string.Format("{0}:{1:00}:{2:00}", h, m, s) : string.Format("{0:00}:{1:00}", m, s);
    }

    private CanvasGroup NewGroup(string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        Stretch(go.GetComponent<RectTransform>());
        CanvasGroup g = go.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        g.blocksRaycasts = false;
        return g;
    }

    private TextMeshProUGUI NewText(Transform parent, string text, float size, Vector2 pos, Color color)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1600, 400);
        rt.anchoredPosition = pos;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}

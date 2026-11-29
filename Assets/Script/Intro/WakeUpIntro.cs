using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ゲームが始まった時の「目覚め」の演出。
///  1. 真っ暗。心臓の音
///  2. 倒れたまま、天井を見上げて、まぶたが少し開いては閉じる(2、3回)
///  3. 目がちゃんと開いて、まわりを見回す
///  4. 体を起こして座る(足元を見る)
///  5. ふらつきながら立ち上がる
///  6. 操作できるようになる(目的の文字を少し出す)
/// Esc を押すと、すぐ立ち上がった所まで飛ばせる。
/// Tools/Intro/目覚めの演出をシーンに置く で置ける。オフにする時は、このオブジェクトを非表示にする。
/// </summary>
public class WakeUpIntro : MonoBehaviour
{
    [Header("時間(秒)")]
    [Tooltip("ロード画面が消えるまで、真っ暗で待つ秒数")]
    public float startBlack = 1.5f;
    [Tooltip("まわりを見回す秒数")]
    public float lookAroundTime = 3f;
    [Tooltip("体を起こして座るまでの秒数")]
    public float sitUpTime = 2.2f;
    [Tooltip("座ったまま、少し休む秒数")]
    public float sitPause = 0.8f;
    [Tooltip("立ち上がるまでの秒数")]
    public float standUpTime = 2f;

    [Header("倒れている時")]
    [Tooltip("目の高さ(立った時の目の高さに対する割合)")]
    [Range(0.05f, 0.4f)] public float lyingHeight = 0.12f;
    [Tooltip("座った時の目の高さ(割合)")]
    [Range(0.3f, 0.8f)] public float sittingHeight = 0.5f;
    [Tooltip("倒れている時、体が後ろへずれている距離(m)")]
    public float lyingBack = 0.9f;

    [Header("立ち上がったあと")]
    [Tooltip("画面に少し出す文字。空なら出さない")]
    [TextArea] public string objectiveText = "ここはどこだ…\n非常口のカードキーを見つけて、ここから出よう。";
    public float objectiveTime = 4.5f;

    [Header("音")]
    public bool playSounds = true;

    private Camera cam;
    private Vector3 endPos;
    private Quaternion endRot;
    private float endYaw;
    private float baseFov;
    private readonly List<Behaviour> paused = new List<Behaviour>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    private RectTransform topLid, bottomLid;
    private Image dim;
    private CanvasGroup objectiveGroup;
    private TextMeshProUGUI objective;
    private bool skip;
    private bool finished;

    private void Awake()
    {
        BuildOverlay();
        SetEyes(0f, 1f);
    }

    private void Start()
    {
        StartCoroutine(Run());
    }

    private void Update()
    {
        if (!finished && Input.GetKeyDown(KeyCode.Escape)) skip = true;
    }

    private IEnumerator Run()
    {
        // 1フレーム待って、プレイヤーのカメラがいつもの位置に来てから、その位置を覚える
        yield return new WaitForEndOfFrame();
        cam = Camera.main;
        if (cam == null) { Finish(); yield break; }
        endPos = cam.transform.position;
        endRot = cam.transform.rotation;
        endYaw = endRot.eulerAngles.y;
        baseFov = cam.fieldOfView;

        PauseGame();

        Transform body = FindPlayer();
        float floorY = body != null ? body.position.y : endPos.y - 2.6f;
        float eyeH = Mathf.Max(0.5f, endPos.y - floorY);
        Vector3 fwd = Quaternion.Euler(0f, endYaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, endYaw, 0f) * Vector3.right;

        // 後ろに壁やドアがあったら、めりこまないように近づける
        float back = lyingBack;
        RaycastHit hit;
        Vector3 low = new Vector3(endPos.x, floorY + 0.5f, endPos.z);
        if (Physics.Raycast(low, -fwd, out hit, lyingBack + 0.6f, ~0, QueryTriggerInteraction.Ignore))
            back = Mathf.Max(0f, hit.distance - 0.6f);

        // 倒れている時の目の位置: 少し後ろ、床の近く
        Vector3 lieBase = new Vector3(endPos.x, floorY, endPos.z) - fwd * back;
        Vector3 liePos = lieBase + Vector3.up * (eyeH * lyingHeight);
        Vector3 sitPos = new Vector3(endPos.x, floorY, endPos.z) - fwd * (back * 0.35f) + Vector3.up * (eyeH * sittingHeight);

        // 天井を見上げて、少し横に傾いた向き
        float lieYaw = endYaw + 18f;
        Pose(liePos, -72f, lieYaw, 14f, baseFov);

        // ---- 1. 真っ暗 ----
        Heartbeat();
        if (!skip) yield return Wait(startBlack);

        // ---- 2. まぶたが開きかけては閉じる ----
        float t;
        float[] opens = { 0.25f, 0.5f, 1f };
        float[] openTimes = { 1.3f, 1.1f, 1.8f };
        float[] closeTimes = { 0.45f, 0.3f, 0f };
        for (int i = 0; i < opens.Length && !skip; i++)
        {
            if (i == 1) Sound(SEManager.Bank.breathTired, 0.7f);
            if (i == 2) Heartbeat();
            t = 0f;
            while (t < 1f && !skip)
            {
                t += Time.deltaTime / openTimes[i];
                float o = Mathf.SmoothStep(0f, opens[i], t);
                SetEyes(o, 1f - o * 0.85f);
                Sway(liePos, -72f, lieYaw, 14f, 0.6f);
                yield return null;
            }
            if (closeTimes[i] > 0f)
            {
                float from = opens[i];
                t = 0f;
                while (t < 1f && !skip)
                {
                    t += Time.deltaTime / closeTimes[i];
                    float o = Mathf.Lerp(from, 0f, Mathf.SmoothStep(0f, 1f, t));
                    SetEyes(o, 1f - o * 0.85f);
                    Sway(liePos, -72f, lieYaw, 14f, 0.6f);
                    yield return null;
                }
                if (!skip) yield return Wait(0.35f);
            }
        }

        // 目のくもりが晴れる
        t = 0f;
        while (t < 1f && !skip)
        {
            t += Time.deltaTime / 1.2f;
            SetEyes(1f, Mathf.Lerp(0.15f, 0f, t));
            Sway(liePos, -72f, lieYaw, 14f, 0.5f);
            yield return null;
        }

        // ---- 3. 倒れたまま、まわりを見回す ----
        t = 0f;
        while (t < 1f && !skip)
        {
            t += Time.deltaTime / Mathf.Max(0.1f, lookAroundTime);
            float look = Mathf.Sin(t * Mathf.PI * 2f) * 28f * (1f - t * 0.3f);   // 左を見て、右を見る
            float pitch = Mathf.Lerp(-72f, -55f, t);
            Sway(liePos, pitch, lieYaw + look, Mathf.Lerp(14f, 8f, t), 0.4f);
            yield return null;
        }

        // ---- 4. 体を起こして座る ----
        Sound(SEManager.Bank.breathTired, 0.9f);
        t = 0f;
        Vector3 p0 = cam.transform.position;
        while (t < 1f && !skip)
        {
            t += Time.deltaTime / Mathf.Max(0.1f, sitUpTime);
            float k = EaseInOut(t);
            // 起き上がる時は、弧をえがいて前へ
            Vector3 pos = Vector3.Lerp(p0, sitPos, k) + fwd * Mathf.Sin(k * Mathf.PI) * 0.25f;
            float pitch = Mathf.Lerp(-55f, 28f, k);       // 天井 → 足元
            float yaw = Mathf.Lerp(lieYaw, endYaw - 6f, k);
            float roll = Mathf.Lerp(8f, -3f, k);
            Pose(pos, pitch, yaw, roll, baseFov);
            yield return null;
        }
        if (!skip) yield return SitBreath(sitPos, 28f, endYaw - 6f, sitPause);

        // ---- 5. ふらつきながら立ち上がる ----
        Sound(SEManager.Bank.footstepWalk, 0.8f);
        t = 0f;
        p0 = cam.transform.position;
        while (t < 1f && !skip)
        {
            t += Time.deltaTime / Mathf.Max(0.1f, standUpTime);
            float k = EaseInOut(t);
            // 途中で一度ぐらっとして、少し沈む
            float wobble = Mathf.Sin(t * Mathf.PI * 3f) * (1f - t);
            Vector3 pos = Vector3.Lerp(p0, endPos, k) + right * wobble * 0.12f + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.1f;
            float pitch = Mathf.Lerp(28f, 0f, k) + wobble * 3f;
            float yaw = Mathf.Lerp(endYaw - 6f, endYaw, k);
            float roll = Mathf.Lerp(-3f, 0f, k) + wobble * 5f;
            Pose(pos, pitch, yaw, roll, baseFov);
            if (t > 0.6f && t - Time.deltaTime / standUpTime <= 0.6f) Sound(SEManager.Bank.footstepWalk, 0.7f);
            yield return null;
        }

        // ---- 6. 操作できるようにする ----
        StartCoroutine(FadeOutSounds(1.5f));
        SetEyes(1f, 0f);
        cam.transform.SetPositionAndRotation(endPos, endRot);
        cam.fieldOfView = baseFov;
        Finish();

        if (!string.IsNullOrEmpty(objectiveText))
        {
            yield return Fade(objectiveGroup, 0f, 1f, 1f);
            yield return new WaitForSeconds(objectiveTime);
            yield return Fade(objectiveGroup, 1f, 0f, 1.5f);
        }
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------------
    // カメラ
    // ---------------------------------------------------------------------
    private void Pose(Vector3 pos, float pitch, float yaw, float roll, float fov)
    {
        cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, roll));
        cam.fieldOfView = fov;
    }

    /// <summary>ぼんやりした、ゆっくりの揺れ</summary>
    private void Sway(Vector3 pos, float pitch, float yaw, float roll, float amount)
    {
        float time = Time.time;
        float p = Mathf.Sin(time * 0.7f) * 2.5f * amount;
        float y = Mathf.Sin(time * 0.45f + 1f) * 3f * amount;
        float r = Mathf.Sin(time * 0.6f + 2f) * 2f * amount;
        float fov = baseFov + Mathf.Sin(time * 0.9f) * 2.5f * amount;
        Pose(pos + Vector3.up * Mathf.Sin(time * 1.1f) * 0.02f, pitch + p, yaw + y, roll + r, fov);
    }

    private IEnumerator SitBreath(Vector3 pos, float pitch, float yaw, float time)
    {
        float t = 0f;
        while (t < time && !skip)
        {
            t += Time.deltaTime;
            float b = Mathf.Sin(t * Mathf.PI * 2f / 1.6f);
            Pose(pos + Vector3.up * b * 0.03f, pitch + b * 1.5f, yaw, -3f, baseFov);
            yield return null;
        }
    }

    private static float EaseInOut(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private IEnumerator Wait(float s)
    {
        float t = 0f;
        while (t < s && !skip) { t += Time.deltaTime; yield return null; }
    }

    // ---------------------------------------------------------------------
    // ゲームを止める / もどす
    // ---------------------------------------------------------------------
    private void PauseGame()
    {
        string[] names = { "HorrorPlayerController", "HorrorCameraFollow", "InventoryUI", "StaminaSlider", "FlashlightBatteryUI", "PlayerSE" };
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (mb == null || !mb.enabled) continue;
            if (System.Array.IndexOf(names, mb.GetType().Name) < 0) continue;
            mb.enabled = false;
            paused.Add(mb);
        }

        Canvas mine = GetComponent<Canvas>();
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || c == mine || !c.isRootCanvas || !c.enabled) continue;
            if (c.GetComponentInParent<WakeUpIntro>() != null) continue;
            if (c.sortingOrder >= 9000) continue;   // ロード画面はさわらない
            c.enabled = false;
            hiddenCanvases.Add(c);
        }
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        foreach (Behaviour b in paused) if (b != null) b.enabled = true;
        foreach (Canvas c in hiddenCanvases) if (c != null) c.enabled = true;
        paused.Clear();
        hiddenCanvases.Clear();
        if (topLid != null) topLid.gameObject.SetActive(false);
        if (bottomLid != null) bottomLid.gameObject.SetActive(false);
        if (dim != null) dim.gameObject.SetActive(false);
    }

    private Transform FindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        return p != null ? p.transform : null;
    }

    // ---------------------------------------------------------------------
    // 音
    // ---------------------------------------------------------------------
    private AudioSource heartSource;
    private readonly List<AudioSource> started = new List<AudioSource>();

    private void Heartbeat()
    {
        if (!playSounds) return;
        // 心臓の音は1つだけ。もう鳴っていたら、重ねない
        if (heartSource != null && heartSource.isPlaying) return;
        heartSource = SEManager.Play(SEManager.Bank.heartbeat, 0.9f, 0.85f);
        if (heartSource != null) started.Add(heartSource);
    }

    private void Sound(SoundGroup g, float vol)
    {
        if (!playSounds) return;
        AudioSource s = SEManager.Play(g, vol);
        if (s != null) started.Add(s);
    }

    /// <summary>この演出で鳴らした音(心臓の音など)を、ゆっくり消して止める</summary>
    private IEnumerator FadeOutSounds(float time)
    {
        List<AudioSource> list = new List<AudioSource>(started);
        started.Clear();
        List<AudioClip> clips = new List<AudioClip>();
        List<float> vols = new List<float>();
        foreach (AudioSource s in list) { clips.Add(s != null ? s.clip : null); vols.Add(s != null ? s.volume : 0f); }
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, time);
            for (int i = 0; i < list.Count; i++)
            {
                // ほかの音に使い回されていたら、さわらない
                if (list[i] == null || list[i].clip != clips[i]) continue;
                list[i].volume = vols[i] * (1f - t);
            }
            yield return null;
        }
        StopSounds(list, clips);
    }

    private static void StopSounds(List<AudioSource> list, List<AudioClip> clips)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && (clips == null || list[i].clip == clips[i])) list[i].Stop();
        }
    }

    private void OnDestroy()
    {
        // 途中でシーンが変わっても、心臓の音が残らないように
        StopSounds(started, null);
        started.Clear();
    }

    // ---------------------------------------------------------------------
    // まぶた
    // ---------------------------------------------------------------------
    /// <param name="open">0 = 閉じている、1 = 全部開いている</param>
    /// <param name="haze">画面全体のくもり(暗さ) 0..1</param>
    private void SetEyes(float open, float haze)
    {
        open = Mathf.Clamp01(open);
        // 上と下のまぶたの高さ(画面の半分 + ぼかしの分)
        float h = Mathf.Lerp(700f, 0f, Mathf.Pow(open, 0.8f));
        if (topLid != null) topLid.sizeDelta = new Vector2(0f, h);
        if (bottomLid != null) bottomLid.sizeDelta = new Vector2(0f, h);
        if (dim != null) dim.color = new Color(0f, 0f, 0f, Mathf.Clamp01(haze));
    }

    private void BuildOverlay()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800;   // ロード画面(9999)より下、ゲームの画面より上
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        Texture2D grad = new Texture2D(1, 64, TextureFormat.RGBA32, false);
        grad.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < 64; i++)
        {
            float a = Mathf.SmoothStep(0f, 1f, i / 63f * 2.2f);
            grad.SetPixel(0, i, new Color(0f, 0f, 0f, Mathf.Clamp01(a)));
        }
        grad.Apply();

        dim = NewImage("Haze", null).GetComponent<Image>();
        RectTransform drt = dim.rectTransform;
        drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
        drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;

        // 上のまぶた(下のふちがぼける)
        GameObject top = NewImage("TopLid", grad);
        topLid = top.GetComponent<RectTransform>();
        topLid.anchorMin = new Vector2(0f, 1f); topLid.anchorMax = new Vector2(1f, 1f);
        topLid.pivot = new Vector2(0.5f, 1f);
        topLid.anchoredPosition = Vector2.zero;
        top.GetComponent<RawImage>().uvRect = new Rect(0f, 0f, 1f, 1f);

        // 下のまぶた(上のふちがぼける。絵を上下反対に使う)
        GameObject bottom = NewImage("BottomLid", grad);
        bottomLid = bottom.GetComponent<RectTransform>();
        bottomLid.anchorMin = new Vector2(0f, 0f); bottomLid.anchorMax = new Vector2(1f, 0f);
        bottomLid.pivot = new Vector2(0.5f, 0f);
        bottomLid.anchoredPosition = Vector2.zero;
        bottom.GetComponent<RawImage>().uvRect = new Rect(0f, 1f, 1f, -1f);

        // 目的の文字
        GameObject og = new GameObject("Objective", typeof(RectTransform));
        og.transform.SetParent(transform, false);
        RectTransform ort = og.GetComponent<RectTransform>();
        ort.anchorMin = new Vector2(0.5f, 0f); ort.anchorMax = new Vector2(0.5f, 0f);
        ort.pivot = new Vector2(0.5f, 0f);
        ort.anchoredPosition = new Vector2(0f, 150f);
        ort.sizeDelta = new Vector2(1400f, 160f);
        objectiveGroup = og.AddComponent<CanvasGroup>();
        objectiveGroup.alpha = 0f;
        objective = og.AddComponent<TextMeshProUGUI>();
        objective.text = objectiveText;
        objective.fontSize = 40;
        objective.alignment = TextAlignmentOptions.Center;
        objective.color = new Color(0.88f, 0.86f, 0.82f);
        objective.raycastTarget = false;
        TMP_FontAsset f = FindFont();
        if (f != null) objective.font = f;
    }

    /// <summary>インベントリと同じフォント(07鉄瓶ゴシック)をさがす。なければ日本語が出るほかのフォント</summary>
    private static TMP_FontAsset FindFont()
    {
        TMP_FontAsset other = null;
        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.font == null || t.font == TMP_Settings.defaultFontAsset) continue;
            if (t.font.name.Contains("鉄瓶")) return t.font;
            if (other == null) other = t.font;
        }
        return other;
    }

    private GameObject NewImage(string name, Texture2D tex)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        if (tex == null)
        {
            Image img = go.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
        }
        else
        {
            RawImage ri = go.AddComponent<RawImage>();
            ri.texture = tex;
            ri.raycastTarget = false;
        }
        return go;
    }

    private IEnumerator Fade(CanvasGroup g, float a, float b, float time)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, time);
            g.alpha = Mathf.Lerp(a, b, t);
            yield return null;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// エンドロールのカメラの切りかえ係。
/// 子どもにある CreditsShot(カメラ12台)は「どこから、どう映すか」を計算するだけ。
/// 実際に映すのは、このスクリプトが作る1台のカメラ(OutputCamera)。
/// 切りかえる時は、前のカメラの位置から次のカメラの位置へ、ふわりと移る。
/// </summary>
public class CreditsCameraDirector : MonoBehaviour
{
    public static Camera ActiveCamera { get; private set; }

    [Tooltip("映す化け物")]
    public CreditsMonster monster;

    [Tooltip("使うカメラ。空なら子どもから自動で集める")]
    public List<CreditsShot> shots = new List<CreditsShot>();

    [Tooltip("オンなら、順番をばらばらにする(同じカメラが続かないようにする)")]
    public bool shuffle = true;

    public enum Transition
    {
        Fade,   // 暗くなってから、次のカメラへ(暗転)
        Blend,  // 前のカメラから、ふわりと移る
        Mix     // ばらばらに、どちらか
    }

    [Header("切りかえ")]
    [Tooltip("カメラの切りかえ方")]
    public Transition transition = Transition.Fade;

    [Tooltip("暗くなるまでの秒数")]
    public float fadeOutTime = 0.8f;
    [Tooltip("真っ暗のままの秒数")]
    public float blackHoldTime = 0.35f;
    [Tooltip("明るくなるまでの秒数")]
    public float fadeInTime = 1.0f;

    [Tooltip("ふわりと移る秒数(Blend の時)")]
    public float blendTime = 2.2f;

    [Tooltip("移っている途中で、化け物にこれ以上近づかない(m)")]
    public float minBlendRadius = 2.4f;

    private Camera output;
    private int index = -1;
    private int lastIndex = -1;
    private CreditsShot current;
    private CreditsShot previous;
    private float timer;
    private float blend = 1f;          // 0 → 1 で、前のカメラから今のカメラへ移る
    private AudioListener listener;
    private Image dip;
    private enum DipPhase { None, Out, Hold, In }
    private DipPhase dipPhase = DipPhase.None;
    private float dipTimer;
    private int pendingIndex = -1;

    private void Awake()
    {
        if (shots.Count == 0) shots.AddRange(GetComponentsInChildren<CreditsShot>(true));
        shots.RemoveAll(s => s == null);

        // 12台のカメラは、映さない(計算だけ)
        foreach (CreditsShot s in shots)
        {
            s.Cam.enabled = false;
            AudioListener al = s.GetComponent<AudioListener>();
            if (al != null) Destroy(al);
        }

        // 実際に映すカメラを1台作る(1台目の設定をまねる)
        GameObject go = new GameObject("OutputCamera");
        go.transform.SetParent(transform, false);
        output = go.AddComponent<Camera>();
        if (shots.Count > 0) output.CopyFrom(shots[0].Cam);
        output.enabled = true;
        ActiveCamera = output;

        // 音を聞く耳は、映すカメラに付ける。
        // (前は、この親オブジェクトに付けて毎フレーム動かしていたので、
        //  子どものカメラ全部がいっしょに動いてしまい、画面がブルブルしていた)
        AudioListener rootListener = GetComponent<AudioListener>();
        if (rootListener != null) DestroyImmediate(rootListener);
        listener = go.AddComponent<AudioListener>();

        BuildDip();
    }

    private void Start()
    {
        SwitchTo(NextIndex(), false);
    }

    private void LateUpdate()
    {
        if (current == null || monster == null) return;
        float dt = Time.deltaTime;

        current.Tick(monster, dt);
        if (previous != null && blend < 1f) previous.Tick(monster, dt);

        // 前のカメラから今のカメラへ、ふわりと移る
        if (blend < 1f)
        {
            blend = Mathf.Min(1f, blend + dt / Mathf.Max(0.05f, blendTime));
        }
        float k = Ease(blend);

        Vector3 pos;
        Quaternion rot;
        float fov;
        if (previous != null && k < 1f)
        {
            // 化け物のまわりを、弧をえがいて回りこむように移る
            // (まっすぐ動くと、化け物の体や壁を通りぬけてしまうため)
            Vector3 center = monster.transform.position;
            Vector3 a = previous.transform.position - center;
            Vector3 b = current.transform.position - center;
            float angA = Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg;
            float angB = Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg;
            float ang = angA + Mathf.DeltaAngle(angA, angB) * k;
            float radA = new Vector2(a.x, a.z).magnitude;
            float radB = new Vector2(b.x, b.z).magnitude;
            float rad = Mathf.Lerp(radA, radB, k);
            // 途中で、化け物の体にめりこまないようにする
            rad = Mathf.Max(rad, minBlendRadius * Mathf.Sin(k * Mathf.PI));
            float h = Mathf.Lerp(a.y, b.y, k);
            Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
            pos = center + dir * rad + Vector3.up * h;

            // 廊下の中に収める
            float across = pos.x - center.x;
            float half = current.halfWidth;
            if (Mathf.Abs(across) > half) pos.x = center.x + Mathf.Sign(across) * half;
            pos.y = Mathf.Clamp(pos.y, center.y + 0.15f, center.y + current.ceilingHeight - 0.35f);

            // 見る点も、なめらかに移す。向きは、いつもその点を見る(くるっと回らない)
            Vector3 look = Vector3.Lerp(previous.LookPoint, current.LookPoint, k);
            Vector3 view = look - pos;
            if (view.sqrMagnitude < 0.0001f) view = current.transform.forward;
            float vertical = Mathf.Abs(Vector3.Dot(view.normalized, Vector3.up));
            Vector3 up = Vector3.Lerp(Vector3.up, monster.Forward, Mathf.InverseLerp(0.85f, 0.99f, vertical)).normalized;
            float roll = Mathf.Lerp(previous.Roll, current.Roll, k);
            rot = Quaternion.LookRotation(view, up) * Quaternion.Euler(0f, 0f, roll);
            fov = Mathf.Lerp(previous.fov, current.fov, k);
        }
        else
        {
            pos = current.transform.position;
            rot = current.transform.rotation;
            fov = current.fov;
            previous = null;
        }

        pos = KeepInside(pos);
        output.transform.SetPositionAndRotation(pos, rot);
        output.fieldOfView = fov;

        timer += dt;

        // 暗転して切りかえる
        if (dipPhase != DipPhase.None)
        {
            dipTimer += dt;
            switch (dipPhase)
            {
                case DipPhase.Out:
                    SetDip(Smooth(dipTimer / Mathf.Max(0.01f, fadeOutTime)));
                    if (dipTimer >= fadeOutTime)
                    {
                        SetDip(1f);
                        SwitchTo(pendingIndex, false);   // 真っ暗な間に、ぱっと切りかえる
                        dipPhase = DipPhase.Hold;
                        dipTimer = 0f;
                    }
                    break;
                case DipPhase.Hold:
                    if (dipTimer >= blackHoldTime) { dipPhase = DipPhase.In; dipTimer = 0f; }
                    break;
                case DipPhase.In:
                    SetDip(1f - Smooth(dipTimer / Mathf.Max(0.01f, fadeInTime)));
                    if (dipTimer >= fadeInTime) { SetDip(0f); dipPhase = DipPhase.None; }
                    break;
            }
            return;
        }

        if (timer >= current.duration)
        {
            int next = NextIndex();
            bool fade = transition == Transition.Fade || (transition == Transition.Mix && Random.value < 0.5f);
            if (fade)
            {
                pendingIndex = next;
                dipPhase = DipPhase.Out;
                dipTimer = 0f;
            }
            else
            {
                SwitchTo(next, true);
            }
        }
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// 化け物の頭からカメラまでの間に壁があったら、壁の手前にカメラを出す。
    /// (カメラが壁の外に出て、真っ黒や廊下の裏側が映るのを防ぐ)
    /// </summary>
    private Vector3 KeepInside(Vector3 pos)
    {
        Vector3 head = monster.Head;
        Vector3 d = pos - head;
        float len = d.magnitude;
        if (len < 0.01f) return pos;
        RaycastHit hit;
        if (Physics.SphereCast(head, 0.25f, d / len, out hit, len, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(monster.transform)) return pos;
            return head + d / len * Mathf.Max(0.3f, hit.distance - 0.1f);
        }
        return pos;
    }

    private static float Ease(float t)
    {
        // ゆっくり動きだして、ゆっくり止まる
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    private int NextIndex()
    {
        int n = shots.Count;
        if (n == 0) return -1;
        if (!shuffle) return (index + 1) % n;
        if (n == 1) return 0;

        for (int i = 0; i < 12; i++)
        {
            int k = Random.Range(0, n);
            if (k != index && k != lastIndex) return k;
        }
        return (index + 1) % n;
    }

    private void SwitchTo(int i, bool smooth)
    {
        if (i < 0 || i >= shots.Count) return;

        previous = smooth ? current : null;
        lastIndex = index;
        index = i;
        current = shots[i];
        current.Begin(monster);
        blend = previous != null ? 0f : 1f;
        timer = 0f;
    }

    private void OnDestroy()
    {
        if (ActiveCamera == output) ActiveCamera = null;
    }

    // ---------------- 切りかえの暗転 ----------------

    private void BuildDip()
    {
        GameObject go = new GameObject("CameraDip");
        go.transform.SetParent(transform, false);
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 5;   // エンドロールの文字(20)より下
        GameObject img = new GameObject("Black", typeof(RectTransform));
        img.transform.SetParent(go.transform, false);
        RectTransform rt = img.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        dip = img.AddComponent<Image>();
        dip.raycastTarget = false;
        SetDip(0f);
    }

    private void SetDip(float a)
    {
        if (dip != null) dip.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
    }
}

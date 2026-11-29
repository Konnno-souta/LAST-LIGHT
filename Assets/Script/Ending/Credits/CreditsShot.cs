using UnityEngine;

/// <summary>
/// エンドロールのカメラ1台。CreditsCameraDirector が、順番に1台ずつ使う。
/// 種類(Type)ごとに、化け物をいろいろな角度・動きで映す。
/// 数字は Inspector で変えられる。Scene ビューで選ぶと、だいたいの位置が見える。
/// </summary>
[RequireComponent(typeof(Camera))]
public class CreditsShot : MonoBehaviour
{
    public enum ShotType
    {
        FollowBehind,   // 後ろから追いかける
        LeadFront,      // 前を後ろ向きに歩きながら、顔を映す(少しずつ寄る)
        Orbit,          // まわりをぐるっと回る
        LowFeet,        // 床すれすれから、足元を追う
        PassBy,         // 前に置いたカメラの横を、化け物が通りすぎる
        TopDown,        // 天井から見下ろして追う
        SideTrack,      // 真横を、いっしょに進む
        Handheld,       // 手持ちカメラで、うしろからこっそり追う(ゆれる)
        FaceCloseUp,    // 顔のアップ(ゆっくり寄る)
        CraneUp,        // 低い所から、上へ持ち上がりながら引く
        SecurityCam,    // 天井の角の監視カメラ(首をふって追う)
        DutchLow        // 低い位置から、ななめに傾けて見上げる
    }

    [Header("種類")]
    public ShotType type = ShotType.FollowBehind;

    [Tooltip("このカメラを使う秒数")]
    public float duration = 7f;

    [Tooltip("視野角")]
    public float fov = 50f;

    [Header("位置(化け物から見て)")]
    [Tooltip("前後のきょり(m)")]
    public float distance = 5f;
    [Tooltip("床からの高さ(m)")]
    public float height = 2f;
    [Tooltip("左右(m)。+ が右")]
    public float side = 0f;

    [Header("動き")]
    [Tooltip("回る速さ(度/秒)、寄る・上がる速さなど")]
    public float speed = 1f;
    [Tooltip("ゆれ(0 でゆれない)")]
    [Range(0f, 2f)] public float shake = 0f;
    [Tooltip("カメラの傾き(度)")]
    public float dutch = 0f;
    [Tooltip("動きのなめらかさ(大きいほど、ぴったりついてくる)")]
    public float smoothing = 6f;

    [HideInInspector] public float ceilingHeight = 5f;
    [HideInInspector] public float halfWidth = 2.6f;

    public Camera Cam { get { if (cam == null) cam = GetComponent<Camera>(); return cam; } }

    /// <summary>このカメラが見ている点</summary>
    public Vector3 LookPoint { get { return smoothLook; } }

    /// <summary>このカメラの傾き(度)</summary>
    public float Roll { get; private set; }

    private Camera cam;
    private float t;
    private bool first;
    private Vector3 fixedPos;
    private Vector3 smoothLook;
    private float startAngle;
    private float seed;

    public void Begin(CreditsMonster m)
    {
        t = 0f;
        first = true;
        seed = Random.value * 50f;
        startAngle = Random.Range(0f, 360f);
        Cam.fieldOfView = fov;

        Vector3 f = m.Forward;
        Vector3 r = Vector3.Cross(Vector3.up, f);
        Vector3 basePos = m.transform.position;
        float fwdSpeed = m.walkSpeed;

        // 置きっぱなしのカメラは、化け物がちょうど真ん中で通るように前に置く
        if (type == ShotType.PassBy)
            fixedPos = basePos + f * (fwdSpeed * duration * 0.55f) + r * ClampSide(side) + Vector3.up * ClampY(height);
        else if (type == ShotType.SecurityCam)
            fixedPos = basePos + f * distance + r * ClampSide(side) + Vector3.up * ClampY(height);

        Tick(m, 0f);
    }

    public void Tick(CreditsMonster m, float dt)
    {
        t += dt;
        Vector3 f = m.Forward;
        Vector3 r = Vector3.Cross(Vector3.up, f);
        Vector3 basePos = m.transform.position;
        Vector3 head = m.Head;
        float k = duration > 0f ? Mathf.Clamp01(t / duration) : 0f;

        Vector3 pos;
        Vector3 look;
        Vector3 up = Vector3.up;
        float roll = dutch;
        bool snap = false;

        switch (type)
        {
            default:
            case ShotType.FollowBehind:
                pos = basePos - f * distance + r * side + Vector3.up * height;
                look = head + f * 3f - Vector3.up * 0.4f;
                break;

            case ShotType.LeadFront:
            {
                float d = Mathf.Lerp(distance, distance * 0.65f, k * speed);
                pos = basePos + f * d + r * side + Vector3.up * height;
                look = head - Vector3.up * 0.2f;
                break;
            }

            case ShotType.Orbit:
            {
                float a = startAngle + speed * t;
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * f;
                pos = basePos + dir * distance + Vector3.up * height;
                look = head - Vector3.up * 0.3f;
                break;
            }

            case ShotType.LowFeet:
                pos = basePos - f * distance + r * side + Vector3.up * height;
                look = basePos + f * 1.5f + Vector3.up * 0.6f;
                break;

            case ShotType.PassBy:
                pos = fixedPos;
                look = head - Vector3.up * 0.3f;
                snap = true;
                break;

            case ShotType.TopDown:
                pos = basePos - f * distance + Vector3.up * height;
                look = basePos + f * 1.2f;
                up = f;
                break;

            case ShotType.SideTrack:
                pos = basePos + r * side + f * distance + Vector3.up * height;
                look = head + f * 0.5f - Vector3.up * 0.4f;
                break;

            case ShotType.Handheld:
                pos = basePos - f * distance + r * side + Vector3.up * height;
                look = head + f * 2f - Vector3.up * 0.3f;
                pos += Vector3.up * Mathf.Sin(t * 5.2f) * 0.05f;   // 歩いている上下のゆれ
                break;

            case ShotType.FaceCloseUp:
            {
                float d = Mathf.Lerp(distance, distance * 0.75f, k * speed);
                pos = basePos + f * d + r * side + Vector3.up * (m.lookHeight + height);
                look = head;
                break;
            }

            case ShotType.CraneUp:
            {
                float hh = Mathf.Lerp(height, height + 3.5f * speed, Mathf.SmoothStep(0f, 1f, k));
                pos = basePos + f * Mathf.Lerp(distance, distance + 2.5f, k) + r * side + Vector3.up * hh;
                look = head - Vector3.up * 0.6f;
                break;
            }

            case ShotType.SecurityCam:
                pos = fixedPos;
                look = head;
                snap = true;
                break;

            case ShotType.DutchLow:
                pos = basePos + f * distance + r * side + Vector3.up * height;
                look = head + Vector3.up * 0.3f;
                break;
        }

        // 壁や天井にめりこまないように
        Vector3 local = pos - basePos;
        float across = Vector3.Dot(local, r);
        if (Mathf.Abs(across) > halfWidth) pos -= r * (across - Mathf.Sign(across) * halfWidth);
        pos.y = Mathf.Min(pos.y, basePos.y + ceilingHeight - 0.35f);
        pos.y = Mathf.Max(pos.y, basePos.y + 0.15f);

        // ゆれ
        if (shake > 0f)
        {
            float n1 = Mathf.PerlinNoise(seed, t * 1.3f) - 0.5f;
            float n2 = Mathf.PerlinNoise(seed + 7f, t * 1.1f) - 0.5f;
            float n3 = Mathf.PerlinNoise(seed + 13f, t * 2.7f) - 0.5f;
            pos += (r * n1 + Vector3.up * n2) * 0.12f * shake;
            look += (r * n2 + Vector3.up * n3) * 0.25f * shake;
            roll += n3 * 4f * shake;
        }

        // 監視カメラは、首ふりが少しおくれる
        float lookSmooth = type == ShotType.SecurityCam ? 2.5f : smoothing * 1.5f;

        if (first)
        {
            transform.position = pos;
            smoothLook = look;
            first = false;
        }
        else
        {
            float a = 1f - Mathf.Exp(-smoothing * dt);
            if (!snap) transform.position = Vector3.Lerp(transform.position, pos, a);
            else transform.position = pos;
            smoothLook = Vector3.Lerp(smoothLook, look, 1f - Mathf.Exp(-lookSmooth * dt));
        }

        Vector3 dirLook = smoothLook - transform.position;
        if (dirLook.sqrMagnitude < 0.0001f) dirLook = f;
        transform.rotation = Quaternion.LookRotation(dirLook, up) * Quaternion.Euler(0f, 0f, roll);
        Roll = roll;
    }

    private float ClampSide(float v) { return Mathf.Clamp(v, -halfWidth, halfWidth); }
    private float ClampY(float v) { return Mathf.Min(v, ceilingHeight - 0.35f); }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f);
        Gizmos.DrawWireSphere(transform.position, 0.2f);
        Gizmos.DrawRay(transform.position, transform.forward * 1.5f);
    }
}

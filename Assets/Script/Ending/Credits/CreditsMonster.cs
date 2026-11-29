using UnityEngine;

/// <summary>
/// エンドロールの化け物。終わりのない廊下を、前(+Z)へずっと歩きつづける。
/// ときどき立ち止まって、いま映しているカメラの方を見る。
/// 歩きのアニメーションは、最後まで行ったら最初から再生しなおす(止まらない)。
/// </summary>
public class CreditsMonster : MonoBehaviour
{
    [Header("歩く")]
    [Tooltip("歩く速さ(m/秒)。アニメーションの足の動きに合わせる")]
    public float walkSpeed = 1.1f;

    [Tooltip("歩く向き(ワールド)。廊下の向き")]
    public Vector3 walkDirection = Vector3.forward;

    [Tooltip("頭の高さ(m)。カメラがここを見る")]
    public float lookHeight = 2.8f;

    [Header("立ち止まって、カメラを見る")]
    [Tooltip("何秒ごとに立ち止まるか")]
    public Vector2 stareEvery = new Vector2(14f, 24f);

    [Tooltip("立ち止まっている秒数")]
    public Vector2 stareTime = new Vector2(2.5f, 4f);

    [Tooltip("ふり向く速さ(度/秒)")]
    public float turnSpeed = 70f;

    [Header("アニメーション")]
    public Animator animator;
    public string walkState = "Walk";
    public string idleState = "Idle";

    [Header("音")]
    [Tooltip("足音の間かく(秒)。0 で足音なし")]
    public float stepInterval = 0.95f;
    [Tooltip("足音の大きさ")]
    [Range(0f, 1f)] public float stepVolume = 0.6f;

    public bool IsStaring { get { return state != State.Walking; } }
    public Vector3 Forward { get { Vector3 f = walkDirection; f.y = 0f; return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward; } }
    public Vector3 Head { get { return transform.position + Vector3.up * lookHeight; } }

    private enum State { Walking, TurningToLook, Staring, TurningBack }
    private State state = State.Walking;
    private float timer;
    private float stepTimer;

    private void Start()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        timer = Random.Range(stareEvery.x, stareEvery.y) * 0.6f;
        transform.rotation = Quaternion.LookRotation(Forward, Vector3.up);
        Play(walkState);
    }

    private void Update()
    {
        KeepAnimationLooping();
        float dt = Time.deltaTime;

        switch (state)
        {
            case State.Walking:
                transform.position += Forward * walkSpeed * dt;
                TurnTowards(Forward, dt);
                Steps(dt);
                timer -= dt;
                if (timer <= 0f)
                {
                    state = State.TurningToLook;
                    Play(idleState);
                }
                break;

            case State.TurningToLook:
                if (TurnTowards(ToCamera(), dt) < 4f)
                {
                    state = State.Staring;
                    timer = Random.Range(stareTime.x, stareTime.y);
                    SEManager.PlayAt(SEManager.Bank.enemyIdle, Head, 30f, 0.8f);
                }
                break;

            case State.Staring:
                TurnTowards(ToCamera(), dt);
                timer -= dt;
                if (timer <= 0f)
                {
                    state = State.TurningBack;
                    Play(walkState);
                }
                break;

            case State.TurningBack:
                transform.position += Forward * walkSpeed * 0.4f * dt;
                if (TurnTowards(Forward, dt) < 3f)
                {
                    state = State.Walking;
                    timer = Random.Range(stareEvery.x, stareEvery.y);
                }
                break;
        }
    }

    private Vector3 ToCamera()
    {
        Camera c = CreditsCameraDirector.ActiveCamera;
        if (c == null) return -Forward;
        Vector3 d = c.transform.position - transform.position;
        d.y = 0f;
        return d.sqrMagnitude > 0.01f ? d.normalized : -Forward;
    }

    /// <summary>向きを変えて、残りの角度を返す</summary>
    private float TurnTowards(Vector3 dir, float dt)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return 0f;
        Quaternion target = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
        return Quaternion.Angle(transform.rotation, target);
    }

    private void Steps(float dt)
    {
        if (stepInterval <= 0f) return;
        stepTimer -= dt;
        if (stepTimer > 0f) return;
        stepTimer = stepInterval * Random.Range(0.92f, 1.08f);
        SEManager.PlayAt(SEManager.Bank.enemyStep, transform.position, 30f, stepVolume);
    }

    private void Play(string stateName)
    {
        if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(stateName)) return;
        int hash = Animator.StringToHash(stateName);
        if (animator.HasState(0, hash)) animator.CrossFadeInFixedTime(hash, 0.35f, 0);
    }

    private void KeepAnimationLooping()
    {
        if (animator == null || animator.runtimeAnimatorController == null || animator.IsInTransition(0)) return;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (!info.loop && info.normalizedTime >= 1f)
        {
            animator.Play(info.fullPathHash, 0, 0f);
        }
    }
}

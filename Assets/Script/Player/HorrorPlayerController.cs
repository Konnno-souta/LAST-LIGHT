using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ホラーゲーム向けプレイヤー移動
/// ・WASD移動
/// ・Shiftでダッシュ
/// ・スタミナ消費
/// ・スタミナ回復
/// ・UIゲージ表示
/// ・ゆっくりしたホラー風移動
/// ・しゃがみ (C キーで切りかえ / 左Ctrl を押している間 / Space か Shift で起き上がる)
///   しゃがむと背が低くなり、低いすき間を通れる。頭の上がつかえている間は立てない。
/// </summary>
[DefaultExecutionOrder(1000)]   // カメラの後にしゃがみの高さを反映するため
[RequireComponent(typeof(CharacterController))]
public class HorrorPlayerController : MonoBehaviour
{
    //==================================================
    // 移動設定
    //==================================================

    [Header("移動速度")]
    [SerializeField] private float walkSpeed = 2.0f;   // 通常移動
    [SerializeField] private float runSpeed = 4.0f;    // ダッシュ速度

    [Header("ダッシュ速度")]
    [SerializeField] private float normalRunSpeed = 6f;   // 緑
    [SerializeField] private float yellowRunSpeed = 5f;   // 黄色
    [SerializeField] private float orangeRunSpeed = 2f;   // オレンジ
    [SerializeField] private float redRunSpeed = 1f;      // 赤

    [Header("重力")]
    [SerializeField] private float gravity = -9.81f;

    //==================================================
    // しゃがみ設定
    //==================================================

    [Header("しゃがみ")]
    [Tooltip("押すたびに、しゃがむ / 立つ を切りかえるキー")]
    [SerializeField] private KeyCode crouchToggleKey = KeyCode.C;
    [Tooltip("押している間だけ、しゃがむキー")]
    [SerializeField] private KeyCode crouchHoldKey = KeyCode.LeftControl;
    [Tooltip("起き上がるキー(しゃがみを解除する)")]
    [SerializeField] private KeyCode standUpKey = KeyCode.Space;
    [Tooltip("しゃがみ中に走ろうとしたら(Shift)、自動で起き上がる")]
    [SerializeField] private bool standUpWhenRun = true;
    [Tooltip("頭がつかえて立てない時に、Console に原因の物の名前を出す")]
    [SerializeField] private bool logHeadBlock = true;
    [Tooltip("しゃがんだ時の背の高さ(CharacterController の Height)")]
    [SerializeField] private float crouchHeight = 1.0f;
    [Tooltip("しゃがんで歩く速さ")]
    [SerializeField] private float crouchSpeed = 1.0f;
    [Tooltip("しゃがむ / 立つ の速さ")]
    [SerializeField] private float crouchTransitionSpeed = 6f;

    //==================================================
    // スタミナ設定
    //==================================================

    [Header("スタミナ")]
    [SerializeField] private float maxStamina = 100f;          // 最大スタミナ
    [SerializeField] private float staminaConsume = 20f;       // 秒間消費量
    [SerializeField] private float staminaRecovery = 15f;      // 秒間回復量
    [SerializeField] private float recoveryDelay = 1.5f;       // 回復開始までの待機時間

    //==================================================
    // UI
    //==================================================

    //==================================================
    // 内部変数
    //==================================================

    private CharacterController controller;

    // 現在のスタミナ
    private float currentStamina;
    // スタミナ切れ状態
    private bool isExhausted = false;
    // 疲労状態になってからの時間
    private float exhaustedTimer = 0f;
    // 疲労後の待機時間
    [SerializeField]
    private float exhaustedRecoveryDelay = 3f;
    // この値まで回復したら再び走れる
    [SerializeField]
    private float runRecoveryThreshold = 20f;
    // 重力用
    private Vector3 velocity;

    // ダッシュ終了後の時間計測
    private float recoveryTimer;

    // ここに追加
    public float CurrentStamina => currentStamina;
    public float MaxStamina => maxStamina;

    // スタミナ切れ（走れない）状態かどうか。UI表示用
    public bool IsExhausted => isExhausted;

    // ダッシュ中かどうか
    public bool IsRunning { get; private set; }

    // しゃがみ用
    private float standHeight;
    private Vector3 standCenter;
    private bool crouchToggled;
    private float crouchAmount;   // 0 = 立っている, 1 = しゃがんでいる
    private HorrorCameraFollow crouchCamera;
    private float lastBlockLog = -10f;
    private Light crouchSpotLight;

    /// <summary>しゃがんでいるか</summary>
    public bool IsCrouching => crouchAmount > 0.5f;

    /// <summary>しゃがみ具合 0 から 1</summary>
    public float CrouchAmount => crouchAmount;

    /// <summary>立っている時から、目の高さがどれだけ下がったか(m)。カメラ用</summary>
    public float CrouchEyeDrop => (standHeight - crouchHeight) * crouchAmount * transform.lossyScale.y;

    /// <summary>頭の上がつかえていて、立ち上がれない状態か</summary>
    public bool IsHeadBlocked { get; private set; }
    void Start()
    {
        // CharacterController取得
        controller = GetComponent<CharacterController>();

        // スタミナ初期化
        currentStamina = maxStamina;

        // しゃがみ初期化
        standHeight = controller.height;
        standCenter = controller.center;
        crouchHeight = Mathf.Clamp(crouchHeight, controller.radius * 2f, standHeight);

        // しゃがんだ時に下げるカメラと懐中電灯
        crouchCamera = FindFirstObjectByType<HorrorCameraFollow>();
        if (crouchCamera != null)
        {
            var f = typeof(HorrorCameraFollow).GetField("spotLight",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f != null) crouchSpotLight = f.GetValue(crouchCamera) as Light;
        }
    }

    /// <summary>
    /// しゃがんだ分だけ、カメラと懐中電灯を下げる。
    /// HorrorCameraFollow がカメラを動かした「あと」に動かすため、このスクリプトの実行順を遅くしている。
    /// </summary>
    void LateUpdate()
    {
        float drop = CrouchEyeDrop;
        if (drop <= 0.0001f || crouchCamera == null || !crouchCamera.enabled) return;

        Transform cam = crouchCamera.transform;
        cam.position += Vector3.down * drop;
        if (crouchSpotLight != null && !crouchSpotLight.transform.IsChildOf(cam))
        {
            crouchSpotLight.transform.position += Vector3.down * drop;
        }
    }

    void Update()
    {
        UpdateCrouch();
        Move();
    }

    /// <summary>
    /// しゃがみの処理
    /// </summary>
    private void UpdateCrouch()
    {
        if (Time.deltaTime <= 0f) return;

        if (Input.GetKeyDown(crouchToggleKey))
        {
            crouchToggled = !crouchToggled;
        }

        // 起き上がる: Space キー、またはしゃがみ中に Shift(走る)
        if (crouchToggled && (Input.GetKeyDown(standUpKey) || (standUpWhenRun && Input.GetKeyDown(KeyCode.LeftShift))))
        {
            crouchToggled = false;
        }

        bool wantCrouch = crouchToggled || Input.GetKey(crouchHoldKey);

        // 立ちたい時は、頭の上に何もないか調べる
        IsHeadBlocked = crouchAmount > 0.01f && !CanStandUp();
        if (!wantCrouch && IsHeadBlocked)
        {
            wantCrouch = true;
        }

        float target = wantCrouch ? 1f : 0f;
        crouchAmount = Mathf.MoveTowards(crouchAmount, target, crouchTransitionSpeed * Time.deltaTime);

        // 足の位置はそのままで、背の高さだけ変える
        float h = Mathf.Lerp(standHeight, crouchHeight, crouchAmount);
        float bottom = standCenter.y - standHeight * 0.5f;
        controller.height = h;
        controller.center = new Vector3(standCenter.x, bottom + h * 0.5f, standCenter.z);
    }

    /// <summary>
    /// 立ち上がれるか(頭の上がつかえていないか)
    /// </summary>
    private bool CanStandUp()
    {
        Vector3 scale = transform.lossyScale;
        // 体の真上だけを調べる(細めにして、横の壁のふちに引っかからないように)
        float r = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) * 0.55f;
        float standH = standHeight * Mathf.Abs(scale.y);
        float nowH = controller.height * Mathf.Abs(scale.y);
        if (standH - nowH <= 0.01f) return true;

        // 足もと(世界の高さ)
        Vector3 c = transform.TransformPoint(controller.center);
        float feet = c.y - nowH * 0.5f;

        // 立った時の体の形(カプセル)と、重なる物を調べる
        Vector3 bottom = new Vector3(c.x, feet + r + 0.05f, c.z);
        Vector3 top = new Vector3(c.x, feet + standH - r, c.z);
        Collider[] hits = Physics.OverlapCapsule(bottom, top, r, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider col in hits)
        {
            if (col.transform.IsChildOf(transform)) continue;
            if (col.isTrigger) continue;
            // 今の頭より上にある物だけを「つかえている」とみなす(床や横の壁は無視)
            Vector3 p = col.ClosestPoint(new Vector3(c.x, feet + standH, c.z));
            if (p.y < feet + nowH - 0.05f) continue;

            if (logHeadBlock && Time.time - lastBlockLog > 2f)
            {
                lastBlockLog = Time.time;
                Debug.Log("[しゃがみ] 頭の上に「" + col.name + "」があって立てません");
            }
            return false;
        }
        return true;
    }

    /// <summary>
    /// プレイヤー移動
    /// </summary>
    private void Move()
    {
        // キー入力取得
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        // 移動方向
        Vector3 move = transform.right * x + transform.forward * z;

        //==================================================
        // ダッシュ判定
        //==================================================
        bool isRunning =
            Input.GetKey(KeyCode.LeftShift) &&
            move.magnitude > 0.1f &&
            !isExhausted &&
            !IsCrouching;   // しゃがみ中は走れない

        // 他のスクリプトから取得できるように保存
        IsRunning = isRunning;

        // 現在のダッシュ速度
        float currentRunSpeed = normalRunSpeed;

        // 黄色（40以下）
        if (currentStamina <= 40f)
        {
            currentRunSpeed = yellowRunSpeed;
        }

        // オレンジ（30以下）
        if (currentStamina <= 30f)
        {
            currentRunSpeed = orangeRunSpeed;
        }

        // 赤（10以下）
        if (currentStamina <= 10f)
        {
            currentRunSpeed = redRunSpeed;
        }

        // 実際の移動速度
        float currentSpeed = isRunning ? currentRunSpeed : walkSpeed;

        // しゃがみ中は、ゆっくり
        currentSpeed = Mathf.Lerp(currentSpeed, crouchSpeed, crouchAmount);

        //==================================================
        // スタミナ処理
        //==================================================

        if (isRunning)
        {
            recoveryTimer = 0f;
            exhaustedTimer = 0f;

            // スタミナ消費
            currentStamina -= staminaConsume * Time.deltaTime;

            // 0から100に制限
            currentStamina = Mathf.Clamp(currentStamina, 0f, maxStamina);

            // スタミナ切れ
            if (currentStamina <= 0f)
            {
                isExhausted = true;
                exhaustedTimer = 0f;
                recoveryTimer = 0f;
            }
        }
        else
        {
            //========================
            // 疲労状態
            //========================
            if (isExhausted)
            {
                exhaustedTimer += Time.deltaTime;

                // 3秒後から回復
                if (exhaustedTimer >= exhaustedRecoveryDelay)
                {
                    currentStamina += staminaRecovery * Time.deltaTime;
                    currentStamina = Mathf.Clamp(currentStamina, 0, maxStamina);

                    // 一定まで回復したら走れる
                    if (currentStamina >= runRecoveryThreshold)
                    {
                        isExhausted = false;
                        exhaustedTimer = 0f;
                        recoveryTimer = 0f;
                    }
                }
            }
            //========================
            // 通常回復
            //========================
            else
            {
                recoveryTimer += Time.deltaTime;

                if (recoveryTimer >= recoveryDelay)
                {
                    currentStamina += staminaRecovery * Time.deltaTime;
                    currentStamina = Mathf.Clamp(currentStamina, 0, maxStamina);
                }
            }
        }

        //==================================================
        // 移動処理
        //==================================================

        controller.Move(move * currentSpeed * Time.deltaTime);

        //==================================================
        // 重力処理
        //==================================================

        // 地面にいる時
        if (controller.isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }

        // 重力加算
        velocity.y += gravity * Time.deltaTime;

        // 重力移動
        controller.Move(velocity * Time.deltaTime);
    }
}
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 脱出のドア(スタート地点の EXIT のドア)。
/// 近づいて E キー: 「非常口のカードキー」を持っていれば、ドアが開いて脱出の演出(EscapeEnding)へ。
///                  持っていなければ「カードキーが必要」と表示。
/// このオブジェクトには、プレイヤーが入れる大きさの Trigger の Collider を付ける。
/// Tools/Exit/2 で自動で作れる。
/// このオブジェクトの前(青い矢印 = forward)が、ドアの外(脱出口)の向き。
/// </summary>
public class ExitDoor : MonoBehaviour
{
    [Header("カードキー")]
    [SerializeField] private string requiredKeyTag = "ExitKey";
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    [Header("表示(シーンの中のUI。KeyDoor と同じ物を使う)")]
    [SerializeField] private GameObject promptUI;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private string promptNoKey = "EXIT のドアを調べる（Eキー）";
    [SerializeField] private string promptHasKey = "非常口のカードキーを使う（Eキー）";
    [TextArea]
    [SerializeField] private string lockedText = "カードキーが必要だ…\nどこかに「非常口のカードキー」があるはずだ。";
    [SerializeField] private float messageTime = 2.5f;

    [Header("扉の見た目(空でもよい。指定すると、脱出の時に横へずれて開く)")]
    [SerializeField] private Transform doorVisual;
    [SerializeField] private Vector3 openOffset = new Vector3(0f, 0f, 1.6f);
    [SerializeField] private float openTime = 1.4f;

    [Header("脱出口の位置(このオブジェクトから見た位置)")]
    [Tooltip("ドアの真ん中。z = 前へ何m、y = 床から何m")]
    [SerializeField] private Vector3 doorCenter = new Vector3(0f, 2.4f, 1.2f);
    [Tooltip("ドアの穴の大きさ(幅, 高さ)。この奥に真っ暗な空間を作る")]
    [SerializeField] private Vector2 doorSize = new Vector2(4.5f, 4.8f);

    [Header("エンディング")]
    [SerializeField] private EscapeEnding.Settings ending = new EscapeEnding.Settings();

    private bool playerInRange;
    private bool escaping;
    private float messageTimer;

    private void Start()
    {
        if (promptUI != null) promptUI.SetActive(false);
    }

    private void Update()
    {
        if (escaping) return;

        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;
            if (messageTimer <= 0f)
            {
                if (playerInRange) ShowPrompt(); else HidePrompt();
            }
        }

        if (!playerInRange || Time.timeScale <= 0f) return;

        if (Input.GetKeyDown(interactKey))
        {
            TryEscape();
        }
    }

    private bool HasKey()
    {
        return InventoryUI.Instance != null && InventoryUI.Instance.HasItemByTag(requiredKeyTag);
    }

    private void TryEscape()
    {
        if (InventoryUI.Instance != null && InventoryUI.Instance.ConsumeItemByTag(requiredKeyTag))
        {
            StartCoroutine(Escape());
            return;
        }

        SEManager.Play(SEManager.Bank.doorLocked);
        ShowText(lockedText);
        messageTimer = messageTime;
    }

    private IEnumerator Escape()
    {
        escaping = true;
        HidePrompt();

        float clearTime = Time.timeSinceLevelLoad;

        // ゲームを止めて、カメラを自由にする
        EscapeEnding ender = EscapeEnding.Prepare(clearTime, ending);

        // カメラをドアの前へ
        Vector3 center = transform.TransformPoint(doorCenter);
        Vector3 outward = transform.forward;
        outward.y = 0f;
        outward.Normalize();
        ender.MakeVoid(center, outward, doorSize);

        SEManager.Play(SEManager.Bank.doorUnlock);
        yield return ender.MoveToDoor(center, outward);

        // 扉を開ける(見た目を指定した時だけ)
        SEManager.Play(SEManager.Bank.doorOpen);
        if (doorVisual != null)
        {
            Vector3 start = doorVisual.localPosition;
            Vector3 goal = start + openOffset;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / Mathf.Max(0.05f, openTime);
                doorVisual.localPosition = Vector3.Lerp(start, goal, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSecondsRealtime(0.6f);
        }

        // 暗闇へ吸い込まれる → 文章 → ゲームクリア → エンドロール
        ender.Run(center, outward);
    }

    // ---------------- 表示 ----------------

    private void ShowPrompt()
    {
        ShowText(HasKey() ? promptHasKey : promptNoKey);
    }

    private void ShowText(string text)
    {
        if (promptText != null) promptText.text = text;
        if (promptUI != null) promptUI.SetActive(true);
    }

    private void HidePrompt()
    {
        if (promptUI != null) promptUI.SetActive(false);
    }

    // ---------------- 近づいた判定 ----------------

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        playerInRange = true;
        if (!escaping && messageTimer <= 0f) ShowPrompt();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other)) return;
        playerInRange = false;
        if (!escaping) HidePrompt();
        messageTimer = 0f;
    }

    private static bool IsPlayer(Collider other)
    {
        return other.CompareTag("Player") || other.GetComponentInParent<HorrorPlayerController>() != null;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 c = transform.TransformPoint(doorCenter);
        Gizmos.color = Color.green;
        Gizmos.matrix = Matrix4x4.TRS(c, transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(doorSize.x, doorSize.y, 0.05f));
        Gizmos.matrix = Matrix4x4.identity;
        Gizmos.DrawLine(c, c + transform.forward * 3f);
    }
}

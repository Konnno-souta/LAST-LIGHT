using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 脱出のドア(スタート地点の EXIT のドア)。
/// 近づいて E キー: 「非常口の鍵」を持っていれば、鍵を使って脱出 → クリア画面。
///                  持っていなければ「鍵がかかっている」と表示。
/// このオブジェクトには、プレイヤーが入れる大きさの Trigger の Collider を付ける。
/// Tools/Exit/2 で自動で作れる。
/// </summary>
public class ExitDoor : MonoBehaviour
{
    [Header("鍵")]
    [SerializeField] private string requiredKeyTag = "ExitKey";
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    [Header("表示(シーンの中のUI。KeyDoor と同じ物を使う)")]
    [SerializeField] private GameObject promptUI;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private string promptNoKey = "EXIT のドアを調べる（Eキー）";
    [SerializeField] private string promptHasKey = "非常口の鍵を使う（Eキー）";
    [TextArea]
    [SerializeField] private string lockedText = "鍵がかかっている…\nどこかに「非常口の鍵」があるはずだ。";
    [SerializeField] private float messageTime = 2.5f;

    [Header("扉の見た目(空でもよい。指定すると、脱出の時に横へずれて開く)")]
    [SerializeField] private Transform doorVisual;
    [SerializeField] private Vector3 openOffset = new Vector3(0f, 0f, 1.6f);
    [SerializeField] private float openTime = 1.4f;

    [Header("クリア画面")]
    [SerializeField] private string titleSceneName = "Titlle";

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

        // プレイヤーを止める
        HorrorPlayerController player = FindFirstObjectByType<HorrorPlayerController>();
        if (player != null) player.enabled = false;

        SEManager.Play(SEManager.Bank.doorUnlock);
        yield return new WaitForSecondsRealtime(0.6f);
        SEManager.Play(SEManager.Bank.doorOpen);

        // 扉を開ける(見た目を指定した時だけ)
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

        // カメラも止める(マウスで見回せないように)
        HorrorCameraFollow cam = FindFirstObjectByType<HorrorCameraFollow>();
        if (cam != null) cam.enabled = false;

        ExitClearScreen.Show(Time.timeSinceLevelLoad, titleSceneName);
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
}

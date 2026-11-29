using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// モンスターを、決めた扉(スタート位置の KeyDoor_BayDoor)が開くまで止めておく。
/// 扉が開いたら、少し待ってから、うなり声を出して動き出す。
/// モンスターに付ける。Tools/Enemy/モンスターを戻す(扉が開くまで止める) で自動で付く。
/// </summary>
[DefaultExecutionOrder(-500)]
public class MonsterWakeOnDoor : MonoBehaviour
{
    [Tooltip("この扉が開いたら、動き出す")]
    public KeyDoor door;

    [Tooltip("扉が開いてから、動き出すまでの秒数")]
    public float wakeDelay = 2f;

    [Tooltip("動き出す時に、うなり声を出す")]
    public bool growlOnWake = true;

    private MonoBehaviour ai;
    private MonoBehaviour se;
    private NavMeshAgent agent;
    private bool awake;

    public bool IsAwake { get { return awake; } }

    private void Awake()
    {
        ai = FindComp("ShadowlopEnemyAI");
        se = FindComp("EnemySE");
        agent = GetComponent<NavMeshAgent>();

        if (door == null)
        {
            Debug.LogWarning("[モンスター] 見張る扉が入っていません。すぐに動き出します。", this);
            awake = true;
            return;
        }

        // 扉が開くまで、止めておく
        if (ai != null) ai.enabled = false;
        if (se != null) se.enabled = false;
        if (agent != null) agent.enabled = false;
    }

    private void OnEnable()
    {
        if (door != null) door.onOpened.AddListener(OnDoorOpened);
    }

    private void OnDisable()
    {
        if (door != null) door.onOpened.RemoveListener(OnDoorOpened);
    }

    private void Update()
    {
        // 念のため、扉の状態も見ておく(イベントが来なかった時のため)
        if (!awake && door != null && door.IsOpen) OnDoorOpened();
    }

    private void OnDoorOpened()
    {
        if (awake) return;
        awake = true;
        StartCoroutine(WakeUp());
    }

    private IEnumerator WakeUp()
    {
        if (wakeDelay > 0f) yield return new WaitForSeconds(wakeDelay);

        if (agent != null)
        {
            agent.enabled = true;
            if (!agent.isOnNavMesh)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(transform.position, out hit, 5f, NavMesh.AllAreas)) agent.Warp(hit.position);
            }
        }
        if (se != null) se.enabled = true;
        if (ai != null) ai.enabled = true;

        if (growlOnWake) SEManager.PlayAt(SEManager.Bank.enemyIdle, transform.position + Vector3.up * 2f, 40f, 1f);
        Debug.Log("[モンスター] 扉が開いたので、動き出しました。");
    }

    private MonoBehaviour FindComp(string typeName)
    {
        foreach (MonoBehaviour mb in GetComponents<MonoBehaviour>())
        {
            if (mb != null && mb.GetType().Name == typeName) return mb;
        }
        return null;
    }
}

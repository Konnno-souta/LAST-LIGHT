using UnityEngine;

/// <summary>
/// アイテムを置く予定の場所の目印(ゲーム中は何もしない。Sceneビューにだけ表示される)。
/// 置きたいアイテムを、この場所に置いたら、この目印は消してよい。
/// </summary>
public class ItemSpotMarker : MonoBehaviour
{
    public string label = "アイテム";
    public Color color = new Color(1f, 0.8f, 0.2f);

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = color;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.5f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 2f);
        UnityEditor.Handles.color = color;
        UnityEditor.Handles.Label(transform.position + Vector3.up * 2.2f, label);
    }
#endif
}

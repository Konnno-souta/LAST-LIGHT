using UnityEngine;

/// <summary>
/// 巡回ルート(子の順番)を、Scene ビューに線で表示する。ゲーム中は何もしない。
/// </summary>
public class PatrolRouteGizmo : MonoBehaviour
{
    public Color color = new Color(1f, 0.2f, 0.2f, 0.9f);

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        int n = transform.childCount;
        if (n == 0) return;
        Gizmos.color = color;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = transform.GetChild(i).position + Vector3.up * 0.3f;
            Vector3 b = transform.GetChild((i + 1) % n).position + Vector3.up * 0.3f;
            Gizmos.DrawSphere(a, 0.45f);
            Gizmos.DrawLine(a, b);
            UnityEditor.Handles.Label(a + Vector3.up * 1.2f, i.ToString("00") + " " + transform.GetChild(i).name.Substring(Mathf.Min(4, transform.GetChild(i).name.Length)));
        }
    }
#endif
}

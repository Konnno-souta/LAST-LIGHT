using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 「当たり判定はあるのに、見えない床」を探して、そこに床のタイルを足す。
/// 6m のマス目(Cの建物の廊下に合わせる)ごとに、真下へレイを飛ばし、
/// 当たった物に「見える形(MeshRenderer)」が無ければ、見えない床とみなす。
/// メニュー: Tools/Scene/見えない床に、床を足す
/// </summary>
public static class InvisibleFloorFiller
{
    private const float M = 6f;
    private const float ZOffset = 0.47f;   // マス目の z のずれ(Cの建物に合わせる)

    [MenuItem("Tools/Scene/見えない床に、床を足す", false, 211)]
    public static void Fill()
    {
        GameObject tile = FindKit("Floor Tile 01");
        if (tile == null) { EditorUtility.DisplayDialog("見えない床", "Floor Tile 01 が見つかりません。", "OK"); return; }

        // 見える範囲を決める(シーンの全部の Renderer)
        Bounds all = new Bounds(Vector3.zero, Vector3.zero);
        bool has = false;
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.bounds.size.magnitude > 500f) continue;
            if (!has) { all = r.bounds; has = true; } else all.Encapsulate(r.bounds);
        }
        if (!has) return;

        GameObject root = null;
        foreach (GameObject g in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (g.name == "FloorFill_Auto") root = g;
        }
        if (root == null)
        {
            root = new GameObject("FloorFill_Auto");
            Undo.RegisterCreatedObjectUndo(root, "Floor fill");
        }

        List<string> found = new List<string>();
        int x0 = Mathf.FloorToInt(all.min.x / M) - 1, x1 = Mathf.CeilToInt(all.max.x / M) + 1;
        int z0 = Mathf.FloorToInt((all.min.z - ZOffset) / M) - 1, z1 = Mathf.CeilToInt((all.max.z - ZOffset) / M) + 1;

        foreach (float level in new[] { 0f, 9f })
        {
            for (int ix = x0; ix <= x1; ix++)
            {
                for (int iz = z0; iz <= z1; iz++)
                {
                    float cx = ix * M + M * 0.5f;
                    float cz = iz * M + ZOffset + M * 0.5f;
                    // マスの中の3か所を調べる(真ん中と、少しずらした所)
                    if (!IsInvisibleFloor(new Vector3(cx, level, cz), out string what)) continue;
                    if (!IsInvisibleFloor(new Vector3(cx - 1.5f, level, cz + 1.2f), out _)) continue;

                    GameObject t = (GameObject)PrefabUtility.InstantiatePrefab(tile, root.transform);
                    t.transform.position = new Vector3(ix * M, level, iz * M + ZOffset);
                    foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = 0;
                    // 足した床には当たり判定は要らない(もとの見えない床の上を歩く)
                    foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    found.Add("(" + (ix * M) + ", " + level + ", " + (iz * M + ZOffset).ToString("0.00") + ")  当たった物: " + what);
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[InvisibleFloorFiller] 床を足した所: " + found.Count + "\n" + string.Join("\n", found));
        EditorUtility.DisplayDialog("見えない床",
            found.Count == 0 ? "見えない床は見つかりませんでした。" :
            "見えない床に、床を " + found.Count + " 枚 足しました。\n(シーンの FloorFill_Auto の中)\nくわしくは Console を見てください。", "OK");
    }

    /// <summary>この場所の床が、当たり判定だけで、見えないかどうか</summary>
    private static bool IsInvisibleFloor(Vector3 p, out string what)
    {
        what = "";
        RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit? best = null;
        foreach (RaycastHit h in hits)
        {
            if (Mathf.Abs(h.point.y - p.y) > 0.45f) continue;
            if (best == null || h.distance < best.Value.distance) best = h;
        }
        if (best == null) return false;   // 床そのものが無い(外)

        Collider col = best.Value.collider;
        what = col.transform.root.name + " / " + col.name;
        if (col.transform.root.name == "FloorFill_Auto") return false;

        // 当たった物、またはその親(2段まで)に、見える MeshRenderer があれば、見える床
        Transform t = col.transform;
        for (int i = 0; i < 3 && t != null; i++, t = t.parent)
        {
            MeshRenderer mr = t.GetComponent<MeshRenderer>();
            if (mr != null && mr.enabled && t.gameObject.layer != 9)
            {
                // その Renderer の範囲に、この場所が入っていれば見える
                Bounds b = mr.bounds;
                b.Expand(0.2f);
                if (b.Contains(best.Value.point)) return false;
            }
        }
        // ほかの Renderer が、この場所の床を覆っていないか(床のタイルが別の物になっている時)
        foreach (Collider c in Physics.OverlapBox(best.Value.point, new Vector3(0.1f, 0.15f, 0.1f)))
        {
            MeshRenderer mr = c.GetComponent<MeshRenderer>();
            if (mr != null && mr.enabled && c.gameObject.layer != 9 && c != col) return false;
        }
        return true;
    }

    private static GameObject FindKit(string kitName)
    {
        foreach (string guid in AssetDatabase.FindAssets(kitName + " t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("SciFi Warehouse Kit") && Path.GetFileNameWithoutExtension(path) == kitName)
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }
}

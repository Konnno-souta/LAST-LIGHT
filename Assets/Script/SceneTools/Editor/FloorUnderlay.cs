using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 選んだ床(当たり判定はあるのに、一部が透明な床)の下に、床のタイルを敷く。
/// 当たり判定(BoxCollider)の広さに合わせて、6m の床タイルを並べる。
/// 今の床より 1cm だけ下に置くので、見えている所はそのまま、透明な所だけタイルが見えるようになる。
/// メニュー: Tools/Scene/選んだ床の下に、床タイルを敷く
/// </summary>
public static class FloorUnderlay
{
    [MenuItem("Tools/Scene/選んだ床の下に、床タイルを敷く", false, 212)]
    public static void Lay()
    {
        GameObject tile = null;
        foreach (string guid in AssetDatabase.FindAssets("Floor Tile 01 t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("SciFi Warehouse Kit") && Path.GetFileNameWithoutExtension(path) == "Floor Tile 01")
            {
                tile = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                break;
            }
        }
        if (tile == null) { EditorUtility.DisplayDialog("床タイル", "Floor Tile 01 が見つかりません。", "OK"); return; }
        if (Selection.gameObjects.Length == 0) { EditorUtility.DisplayDialog("床タイル", "透明になっている床(例: Tunnel Floor002)を選んでから押してください。", "OK"); return; }

        int count = 0;
        foreach (GameObject sel in Selection.gameObjects)
        {
            foreach (BoxCollider col in sel.GetComponentsInChildren<BoxCollider>(true))
            {
                Bounds b = col.bounds;
                if (b.size.y > 1f) continue;          // 床だけ(うすい当たり判定)
                float top = b.max.y;

                GameObject group = new GameObject("FloorUnderlay_" + sel.name);
                Undo.RegisterCreatedObjectUndo(group, "Floor underlay");
                group.transform.SetParent(sel.transform.parent, true);

                int nx = Mathf.Max(1, Mathf.RoundToInt(b.size.x / 6f));
                int nz = Mathf.Max(1, Mathf.RoundToInt(b.size.z / 6f));
                float sx = b.size.x / nx, sz = b.size.z / nz;
                for (int ix = 0; ix < nx; ix++)
                {
                    for (int iz = 0; iz < nz; iz++)
                    {
                        GameObject t = (GameObject)PrefabUtility.InstantiatePrefab(tile, group.transform);
                        t.transform.position = new Vector3(b.min.x + ix * sx, 0f, b.min.z + iz * sz);
                        t.transform.rotation = Quaternion.identity;
                        // タイルの上の面を、今の床より 1cm 下にそろえる
                        Bounds tb = new Bounds(t.transform.position, Vector3.zero);
                        bool has = false;
                        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                        {
                            if (!has) { tb = r.bounds; has = true; } else tb.Encapsulate(r.bounds);
                        }
                        if (has)
                        {
                            t.transform.position += new Vector3(b.min.x + ix * sx - tb.min.x, (top - 0.01f) - tb.max.y, b.min.z + iz * sz - tb.min.z);
                            if (Mathf.Abs(tb.size.x - sx) > 0.05f || Mathf.Abs(tb.size.z - sz) > 0.05f)
                            {
                                Vector3 s = t.transform.localScale;
                                t.transform.localScale = new Vector3(s.x * sx / tb.size.x, s.y, s.z * sz / tb.size.z);
                            }
                        }
                        foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = 0;
                        foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                        count++;
                    }
                }
            }
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("床タイル", count == 0 ? "うすい当たり判定(BoxCollider)が見つかりませんでした。" : "床タイルを " + count + " 枚 敷きました。", "OK");
    }
}

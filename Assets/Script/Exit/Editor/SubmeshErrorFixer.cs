using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 「Failed getting triangles. Submesh index is out of bounds.」の原因を探して直す。
/// メッシュの中の部分(サブメッシュ)の数より、マテリアルの数が多い物があると、NavMesh を焼く時などに出る。
/// マテリアルが足りない物は、メッシュの一部(床など)が透明になる。それも直す。
/// メニュー: Tools/Scene/サブメッシュのエラーを探す
///           Tools/Scene/サブメッシュのエラーを直す (多すぎるマテリアルを外す)
/// </summary>
public static class SubmeshErrorFixer
{
    [MenuItem("Tools/Scene/サブメッシュのエラーを探す", false, 200)]
    public static void Find() { Run(false); }

    [MenuItem("Tools/Scene/サブメッシュのエラーを直す (マテリアルの数を合わせる)", false, 201)]
    public static void Fix() { Run(true); }

    private static void Run(bool fix)
    {
        List<string> found = new List<string>();
        int fixedCount = 0;

        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            Material[] mats = r.sharedMaterials;

            string problem = null;
            if (mf != null && mesh == null) problem = "メッシュが空(None)";
            else if (mesh != null && mats.Length > mesh.subMeshCount) problem = "マテリアルが多すぎる: " + mats.Length + " 個 / メッシュの部分 " + mesh.subMeshCount + " 個";
            else if (mesh != null && mats.Length < mesh.subMeshCount) problem = "マテリアルが足りない(一部が透明になる): " + mats.Length + " 個 / メッシュの部分 " + mesh.subMeshCount + " 個";
            else if (mesh != null && System.Array.IndexOf(mats, null) >= 0) problem = "マテリアルが空(None)の欄がある";
            if (problem == null) continue;

            found.Add(PathOf(r.transform) + "  (" + problem + ")");

            if (fix && mesh != null && (mats.Length < mesh.subMeshCount || System.Array.IndexOf(mats, null) >= 0))
            {
                // 足りない時: プレハブの元のマテリアルに戻す。プレハブでなければ、ある物で埋める
                Undo.RecordObject(r, "Fix submesh");
                MeshRenderer src = PrefabUtility.GetCorrespondingObjectFromSource(r);
                Material[] filled = new Material[mesh.subMeshCount];
                Material[] srcMats = src != null ? src.sharedMaterials : new Material[0];
                Material fallback = null;
                foreach (Material m in mats) if (m != null) { fallback = m; break; }
                if (fallback == null) foreach (Material m in srcMats) if (m != null) { fallback = m; break; }
                for (int i = 0; i < filled.Length; i++)
                {
                    Material m = i < mats.Length ? mats[i] : null;
                    if (m == null && i < srcMats.Length) m = srcMats[i];
                    if (m == null) m = fallback;
                    filled[i] = m;
                }
                r.sharedMaterials = filled;
                fixedCount++;
            }
            if (fix && mesh != null && mats.Length > mesh.subMeshCount)
            {
                Undo.RecordObject(r, "Fix submesh");
                Material[] trimmed = new Material[mesh.subMeshCount];
                for (int i = 0; i < trimmed.Length; i++) trimmed[i] = mats[i];
                r.sharedMaterials = trimmed;
                fixedCount++;
            }
        }

        foreach (MeshCollider mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mc.sharedMesh == null)
            {
                found.Add(PathOf(mc.transform) + "  (MeshCollider のメッシュが空)");
            }
        }

        if (fix && fixedCount > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg = found.Count == 0
            ? "原因になりそうな物は、見つかりませんでした。"
            : "見つかった物: " + found.Count + " 個" + (fix ? "\n直した物: " + fixedCount + " 個" : "") + "\n\nくわしくは Console を見てください。";
        Debug.Log("[SubmeshErrorFixer] " + found.Count + " 個\n" + string.Join("\n", found));
        EditorUtility.DisplayDialog("サブメッシュのエラー", msg, "OK");
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
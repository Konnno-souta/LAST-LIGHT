using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 敵(Shadowlop)の巡回ルートを作り直す。
/// 5x5の部屋 → 北の廊下 → 十字路 → Cの建物の1階の全部の部屋 → 2階(つり橋・警備室・資料室・制御室)
/// → 南の廊下 → 3x3への廊下 → 5x5 に戻る、と、マップを大きく一周する。
/// 点は NavMesh の上に合わせる(先に NavMesh を Bake しておくこと)。
/// メニュー: Tools/Enemy/巡回ルートを作り直す
/// </summary>
public static class PatrolRouteBuilder
{
    private const float CZ = -5.53f;   // Cの建物の設計図の z のずれ
    private const float H = 9f;

    private struct P
    {
        public string name; public float x, y, z;
        public P(string n, float x, float y, float z) { name = n; this.x = x; this.y = y; this.z = z; }
    }

    private static readonly P[] Route =
    {
        new P("5x5 まんなか", 33f, 0f, -92f),
        new P("5x5 北東", 43f, 0f, -82f),
        new P("5x5 北の扉", 33f, 0f, -79.5f),
        new P("北の廊下", 33f, 0f, -60f),
        new P("十字路", 33f, 0f, -38.5f),
        new P("東の廊下(別館の前)", 41f, 0f, -38.5f),
        new P("西の廊下", 21f, 0f, -38.5f),
        new P("西の縦の廊下", 9f, 0f, -20f),
        new P("C A エントランス", 9f, 0f, 6f + CZ),
        new P("C 吹き抜け 南", 21f, 0f, 6f + CZ),
        new P("C B 倉庫", 8.6f, 0f, 21f + CZ),
        new P("C 吹き抜け 北", 21f, 0f, 24f + CZ),
        new P("C E ロッカー室", 36f, 0f, 20f + CZ),
        new P("C D 発電機室", 36f, 0f, 6f + CZ),
        new P("C 吹き抜け 階段の下", 26.5f, 0f, 1.5f + CZ),
        new P("C 2階 つり橋", 24f, H, 21f + CZ),
        new P("C 2階 警備室", 9f, H, 24f + CZ),
        new P("C 2階 資料室", 9f, H, 9f + CZ),
        new P("C 2階 つり橋 (戻り)", 22f, H, 21f + CZ),
        new P("C 2階 制御室", 36f, H, 18f + CZ),
        new P("C 2階 つり橋 (戻り2)", 27f, H, 21f + CZ),
        new P("C 吹き抜け (下りた所)", 21f, 0f, 14f + CZ),
        new P("Cの南の廊下", 33f, 0f, -15f),
        new P("十字路 (戻り)", 33f, 0f, -38.5f),
        new P("5x5 南西", 22f, 0f, -103f),
        new P("3x3への廊下", -2f, 0f, -92f),
        new P("5x5 西の扉の前", 21f, 0f, -92f),
    };

    [MenuItem("Tools/Enemy/巡回ルートを作り直す", false, 1)]
    public static void Build()
    {
        if (EditorApplication.isPlaying) return;

        GameObject old = null;
        foreach (GameObject g in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (g.name == "PatrolRoute_Auto") old = g;
        }
        if (old != null) Undo.DestroyObjectImmediate(old);

        GameObject root = new GameObject("PatrolRoute_Auto");
        Undo.RegisterCreatedObjectUndo(root, "Patrol route");
        root.AddComponent<PatrolRouteGizmo>();

        List<Transform> points = new List<Transform>();
        List<string> skipped = new List<string>();
        int i = 0;
        foreach (P p in Route)
        {
            Vector3 want = new Vector3(p.x, p.y + 0.5f, p.z);
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(want, out hit, 3.5f, NavMesh.AllAreas))
            {
                skipped.Add(p.name);
                continue;
            }
            GameObject g = new GameObject("P" + i.ToString("00") + "_" + p.name);
            g.transform.SetParent(root.transform, false);
            g.transform.position = hit.position;
            points.Add(g.transform);
            i++;
        }

        int enemies = 0;
        System.Type aiType = System.Type.GetType("ShadowlopEnemyAI, Assembly-CSharp");
        if (aiType != null && points.Count > 0)
        {
            foreach (Object ai in Object.FindObjectsByType(aiType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                SerializedObject so = new SerializedObject(ai);
                SerializedProperty arr = so.FindProperty("patrolPoints");
                if (arr == null) continue;
                arr.arraySize = points.Count;
                for (int k = 0; k < points.Count; k++) arr.GetArrayElementAtIndex(k).objectReferenceValue = points[k];
                so.ApplyModifiedProperties();
                enemies++;
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root;
        string msg = "巡回ルートを作りました。\n点: " + points.Count + " 個 / 敵に設定: " + enemies + " 体\n" +
                     "Scene ビューに、赤い線でルートが出ます。";
        if (skipped.Count > 0)
        {
            msg += "\n\nNavMesh が無くて、とばした点:\n - " + string.Join("\n - ", skipped) +
                   "\n(NavMesh を Bake してから、もう一度押してください)";
        }
        if (points.Count == 0) msg = "NavMesh が見つかりませんでした。先に NavMesh Surface を Bake してください。";
        EditorUtility.DisplayDialog("巡回ルート", msg, "OK");
    }
}

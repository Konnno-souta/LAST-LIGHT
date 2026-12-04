using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// シーンのヒエラルキーの整理整頓ウィンドウ。
///  Tools/Cleanup/ヒエラルキーを整理整頓する
///
/// 一番上の階層(ルート)にある物を、仲間ごとの「フォルダ」(空の GameObject)に入れます。
///   --- システム --- / --- カメラ --- / --- プレイヤー --- / --- モンスター --- / --- 明かり ---
///   --- UI --- / --- アイテム --- / --- ドア --- / --- マップ --- / --- そのほか ---
///
/// ・フォルダは位置 0、回転 0、大きさ 1 なので、中に入れても物の位置は変わりません。
/// ・Ctrl+Z で戻せます。「フォルダをほどく」で、元の一番上の階層に戻すこともできます。
/// ・DontDestroyOnLoad を使うスクリプトが付いている物は、一番上にないと動かないので、そのままにします。
/// ・フォルダは Hierarchy で色付きの見出しになります(HierarchyFolderDrawer.cs)。
/// </summary>
public class HierarchyTidyWindow : EditorWindow
{
    public const string FolderHead = "--- ";
    public const string FolderTail = " ---";

    // 並べる順番
    private static readonly string[] Categories =
    {
        "システム", "カメラ", "プレイヤー", "モンスター", "明かり", "UI", "アイテム", "ドア", "マップ", "そのほか"
    };
    private const int Keep = -1;   // そのまま(一番上に置いておく)

    private class Row
    {
        public GameObject go;
        public int cat;
        public string why;
    }

    private List<Row> rows;
    private Scene scannedScene;
    private bool sortInside = true;
    private Vector2 scroll;
    private bool[] sceneOn;
    private string[] scenePaths;
    private bool showMany;

    [MenuItem("Tools/Cleanup/ヒエラルキーを整理整頓する", false, 4)]
    public static void Open()
    {
        HierarchyTidyWindow w = GetWindow<HierarchyTidyWindow>("ヒエラルキーの整理整頓");
        w.minSize = new Vector2(560, 480);
        w.Scan();
    }

    private void OnEnable()
    {
        EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
    }

    private void OnDisable()
    {
        EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
    }

    private void OnSceneChanged(Scene a, Scene b) { Scan(); Repaint(); }

    // ---------------------------------------------------------------------
    // 調べる
    // ---------------------------------------------------------------------
    private void Scan()
    {
        scannedScene = SceneManager.GetActiveScene();
        rows = new List<Row>();
        foreach (GameObject g in Targets(scannedScene))
        {
            string why;
            int c = Classify(g, out why);
            rows.Add(new Row { go = g, cat = c, why = why });
        }
        rows.Sort((a, b) => a.cat != b.cat ? a.cat.CompareTo(b.cat) : EditorUtility.NaturalCompare(a.go.name, b.go.name));

        scenePaths = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
        if (sceneOn == null || sceneOn.Length != scenePaths.Length) sceneOn = scenePaths.Select(_ => true).ToArray();
    }

    // 整理する物 = 一番上の物 + 今あるフォルダの中の物
    private static List<GameObject> Targets(Scene scene)
    {
        List<GameObject> list = new List<GameObject>();
        if (!scene.IsValid() || !scene.isLoaded) return list;
        foreach (GameObject g in scene.GetRootGameObjects())
        {
            if (IsFolder(g))
            {
                foreach (Transform c in g.transform) list.Add(c.gameObject);
            }
            else list.Add(g);
        }
        return list;
    }

    public static bool IsFolder(GameObject g)
    {
        return g != null && g.name.StartsWith(FolderHead) && g.name.EndsWith(FolderTail) && g.GetComponents<Component>().Length == 1;
    }

    private static string FolderName(int cat) { return FolderHead + Categories[cat] + FolderTail; }

    private static int Index(string cat) { return Array.IndexOf(Categories, cat); }

    // 仲間を決める
    private static int Classify(GameObject g, out string why)
    {
        string n = g.name.ToLower();

        if (UsesDontDestroyOnLoad(g)) { why = "DontDestroyOnLoad を使うので一番上のまま"; return Keep; }

        if (g.CompareTag("Player") || g.GetComponent<CharacterController>() != null || n.Contains("player"))
        { why = "プレイヤー"; return Index("プレイヤー"); }

        if (g.GetComponent<Camera>() != null || n.Contains("camera"))
        { why = "カメラが付いている"; return Index("カメラ"); }

        if (g.GetComponent<Canvas>() != null) { why = "Canvas"; return Index("UI"); }

        if (HasType(g, "EventSystem")) { why = "EventSystem"; return Index("システム"); }

        if (HasType(g, "Enemy") || HasType(g, "NavMeshAgent") || HasType(g, "CreditsMonster") ||
            n.Contains("shadowlop") || n.Contains("monster") || n.Contains("enemy") || n.Contains("patrol"))
        { why = "モンスター・見回りの道"; return Index("モンスター"); }

        if (HasType(g, "KeyDoor") || HasType(g, "ExitDoor") || n.Contains("door"))
        { why = "ドア"; return Index("ドア"); }

        if (HasType(g, "ItemPickup") || n.Contains("keycard") || n.Contains("item") || n.Contains("battery") || n.Contains("flashlight"))
        { why = "アイテム"; return Index("アイテム"); }

        if (g.GetComponent<Light>() != null || HasType(g, "Volume") || n.Contains("light") || n.Contains("fog") || n.Contains("dark"))
        { why = "明かり・霧・暗さ"; return Index("明かり"); }

        if (n.Contains("bgm") || n.Contains("manager") || n.Contains("intro") || n.Contains("sound") || n.Contains("audio") ||
            (n.Contains("credits") && !n.Contains("corridor")))
        { why = "ゲームの進行・音"; return Index("システム"); }

        if (HasType(g, "NavMeshSurface") || g.GetComponentInChildren<Renderer>(true) != null || g.GetComponentInChildren<Collider>(true) != null ||
            n.Contains("room") || n.Contains("corridor") || n.Contains("building") || n.Contains("wall") || n.Contains("floor"))
        { why = "建物・床・小物"; return Index("マップ"); }

        why = "わからない";
        return Index("そのほか");
    }

    private static bool HasType(GameObject g, string part)
    {
        foreach (Component c in g.GetComponents<Component>())
            if (c != null && c.GetType().Name.Contains(part)) return true;
        return false;
    }

    private static bool UsesDontDestroyOnLoad(GameObject g)
    {
        foreach (MonoBehaviour mb in g.GetComponents<MonoBehaviour>())
        {
            if (mb == null) continue;
            MonoScript ms = MonoScript.FromMonoBehaviour(mb);
            if (ms == null) continue;
            string text = ms.text;
            if (text.Contains("DontDestroyOnLoad(gameObject") || text.Contains("DontDestroyOnLoad(this")) return true;
        }
        return false;
    }

    // ---------------------------------------------------------------------
    // 整理する
    // ---------------------------------------------------------------------
    private static void Organize(Scene scene, List<Row> plan, bool sortInside)
    {
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("ヒエラルキーの整理整頓");

        Dictionary<int, Transform> folders = new Dictionary<int, Transform>();
        foreach (GameObject g in scene.GetRootGameObjects())
        {
            if (!IsFolder(g)) continue;
            int c = Array.IndexOf(Categories, g.name.Substring(FolderHead.Length, g.name.Length - FolderHead.Length - FolderTail.Length));
            if (c >= 0 && !folders.ContainsKey(c)) folders[c] = g.transform;
        }

        foreach (Row r in plan)
        {
            if (r.go == null) continue;
            Transform parent = null;
            if (r.cat != Keep)
            {
                if (!folders.TryGetValue(r.cat, out parent))
                {
                    GameObject f = new GameObject(FolderName(r.cat));
                    SceneManager.MoveGameObjectToScene(f, scene);
                    f.transform.position = Vector3.zero;
                    f.transform.rotation = Quaternion.identity;
                    f.transform.localScale = Vector3.one;
                    Undo.RegisterCreatedObjectUndo(f, "フォルダを作る");
                    parent = f.transform;
                    folders[r.cat] = parent;
                }
            }
            if (r.go.transform.parent != parent) Undo.SetTransformParent(r.go.transform, parent, "フォルダに入れる");
        }

        // フォルダの並び: そのまま → システム → カメラ …
        int index = 0;
        foreach (Row r in plan.Where(x => x.cat == Keep && x.go != null))
        {
            Undo.RecordObject(r.go.transform, "並べる");
            r.go.transform.SetSiblingIndex(index++);
        }
        foreach (KeyValuePair<int, Transform> kv in folders.OrderBy(k => k.Key))
        {
            Undo.RecordObject(kv.Value, "並べる");
            kv.Value.SetSiblingIndex(index++);

            if (sortInside)
            {
                List<Transform> kids = kv.Value.Cast<Transform>().OrderBy(t => t.name, Comparer<string>.Create(EditorUtility.NaturalCompare)).ToList();
                for (int i = 0; i < kids.Count; i++)
                {
                    Undo.RecordObject(kids[i], "並べる");
                    kids[i].SetSiblingIndex(i);
                }
            }
        }

        // 空のフォルダは消す
        foreach (Transform f in folders.Values.ToList())
            if (f != null && f.childCount == 0) Undo.DestroyObjectImmediate(f.gameObject);

        Undo.CollapseUndoOperations(undo);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // フォルダをほどいて、中の物を一番上に戻す
    private static int Unpack(Scene scene)
    {
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("フォルダをほどく");
        int count = 0;
        foreach (GameObject g in scene.GetRootGameObjects())
        {
            if (!IsFolder(g)) continue;
            int at = g.transform.GetSiblingIndex();
            List<Transform> kids = g.transform.Cast<Transform>().ToList();
            foreach (Transform t in kids)
            {
                Undo.SetTransformParent(t, null, "フォルダから出す");
                Undo.RecordObject(t, "並べる");
                t.SetSiblingIndex(at++);
            }
            Undo.DestroyObjectImmediate(g);
            count++;
        }
        Undo.CollapseUndoOperations(undo);
        if (count > 0) EditorSceneManager.MarkSceneDirty(scene);
        return count;
    }

    private static List<Row> AutoPlan(Scene scene)
    {
        List<Row> plan = new List<Row>();
        foreach (GameObject g in Targets(scene))
        {
            string why;
            plan.Add(new Row { go = g, cat = Classify(g, out why), why = why });
        }
        return plan;
    }

    // ---------------------------------------------------------------------
    // 画面
    // ---------------------------------------------------------------------
    private void OnGUI()
    {
        if (rows == null || scannedScene != SceneManager.GetActiveScene()) Scan();

        if (EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("再生中は使えません。再生を止めてください。", MessageType.Warning);
            return;
        }

        EditorGUILayout.HelpBox(
            "一番上の階層にある物を、仲間ごとのフォルダに入れます。位置は変わりません。\n" +
            "右の欄で入れるフォルダを変えられます。Ctrl+Z か「フォルダをほどく」で戻せます。", MessageType.Info);

        EditorGUILayout.LabelField("今のシーン: " + scannedScene.name + "　(" + rows.Count + " 個)", EditorStyles.boldLabel);

        string[] options = new[] { "そのまま(一番上)" }.Concat(Categories).ToArray();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        int last = int.MinValue;
        foreach (Row r in rows)
        {
            if (r.go == null) continue;
            if (r.cat != last)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField(r.cat == Keep ? "そのまま" : Categories[r.cat], EditorStyles.boldLabel);
                last = r.cat;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(r.go.name, EditorStyles.label, GUILayout.MinWidth(180))) EditorGUIUtility.PingObject(r.go);
                GUILayout.Label(r.why, EditorStyles.miniLabel, GUILayout.Width(150));
                int sel = EditorGUILayout.Popup(r.cat + 1, options, GUILayout.Width(130));
                r.cat = sel - 1;
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        sortInside = EditorGUILayout.ToggleLeft("フォルダの中を名前順にする", sortInside);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("調べ直す", GUILayout.Height(30))) Scan();
            if (GUILayout.Button("フォルダをほどく", GUILayout.Height(30)))
            {
                int n = Unpack(scannedScene);
                Scan();
                ShowNotification(new GUIContent(n + " 個のフォルダをほどきました"));
            }
            if (GUILayout.Button("このシーンを整理する", GUILayout.Height(30)))
            {
                Organize(scannedScene, rows, sortInside);
                Scan();
                ShowNotification(new GUIContent("整理しました。シーンを保存してください (Ctrl+S)"));
            }
        }

        // ゲームのシーンをまとめて
        EditorGUILayout.Space(8);
        showMany = EditorGUILayout.Foldout(showMany, "Build のシーンをまとめて整理する", true, EditorStyles.foldoutHeader);
        if (showMany)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField("右の欄では変えられません。自動で決めた仲間で整理して、保存します。", EditorStyles.wordWrappedMiniLabel);
            for (int i = 0; i < scenePaths.Length; i++) sceneOn[i] = EditorGUILayout.ToggleLeft(scenePaths[i].Replace("Assets/", ""), sceneOn[i]);
            EditorGUI.indentLevel--;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("チェックしたシーンを整理する", GUILayout.Height(26))) RunMany(false);
                if (GUILayout.Button("チェックしたシーンのフォルダをほどく", GUILayout.Height(26))) RunMany(true);
            }
        }
    }

    private void RunMany(bool unpack)
    {
        string[] list = scenePaths.Where((p, i) => sceneOn[i]).ToArray();
        if (list.Length == 0) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("ヒエラルキーの整理整頓",
            list.Length + " 個のシーンを" + (unpack ? "ほどいて" : "整理して") + "保存します。\n先に GitHub にコミットしておくと安心です。", "する", "やめる")) return;

        SceneSetup[] before = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            for (int i = 0; i < list.Length; i++)
            {
                EditorUtility.DisplayProgressBar("ヒエラルキーの整理整頓", list[i], (float)i / list.Length);
                Scene s = EditorSceneManager.OpenScene(list[i], OpenSceneMode.Single);
                if (unpack) Unpack(s);
                else Organize(s, AutoPlan(s), sortInside);
                EditorSceneManager.SaveScene(s);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (before.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(before);
        }
        Scan();
        Repaint();
        EditorUtility.DisplayDialog("ヒエラルキーの整理整頓", "終わりました。ゲームを一度再生して、問題がないか確かめてください。", "OK");
    }
}

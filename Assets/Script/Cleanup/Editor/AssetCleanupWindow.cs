using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 使っていない素材(アセット)を消すウィンドウ。
///  Tools/Cleanup/使っていない素材を消す
///
/// 「使っている」の決め方:
///   ゲームのシーン3つ(Titlle / MainScene / EndCredits)と、すべての Resources フォルダ、Settings フォルダの物から、
///   Unity にたどってもらった物(AssetDatabase.GetDependencies)を「使っている」とする。
///   開いた時に、今のプロジェクトで調べ直すので、GitHub の古い状態とずれない。
///
/// 消さない物:
///   ・自分で作った Material / Prefab / Model / Script など
///   ・一部だけ使っているアセット(SciFi Warehouse Kit など)。ツールが名前で読みこむことがあるため
///     (見本のシーンだけは消してよい)
///   ・説明書きやライセンスのファイル(.txt / .pdf)
/// </summary>
public class AssetCleanupWindow : EditorWindow
{
    private class Group
    {
        public string title;
        public string note;
        public bool on = true;
        public List<string> files = new List<string>();
        public List<string> folders = new List<string>();   // 丸ごと消すフォルダ
        public long bytes;
    }

    private static readonly string[] Scenes = { "Assets/Scenes/Titlle.unity", "Assets/Scenes/MainScene.unity", "Assets/Scenes/EndCredits.unity" };

    private List<Group> groups;
    private HashSet<string> used;
    private Vector2 scroll;

    [MenuItem("Tools/Cleanup/使っていない素材を消す", false, 2)]
    public static void Open()
    {
        AssetCleanupWindow w = GetWindow<AssetCleanupWindow>("素材のお片づけ");
        w.minSize = new Vector2(560, 420);
        w.Scan();
    }

    // ---------------------------------------------------------------------
    // 調べる
    // ---------------------------------------------------------------------
    private void Scan()
    {
        EditorUtility.DisplayProgressBar("素材のお片づけ", "使っている物を調べています…", 0.2f);
        try
        {
            List<string> roots = new List<string>();
            foreach (string s in Scenes) if (File.Exists(s)) roots.Add(s);
            // すべての Resources フォルダ(TextMesh Pro の設定や、予備のフォントもここにある)と、Settings フォルダ
            roots.AddRange(AssetDatabase.GetAllAssetPaths().Where(p =>
                p.StartsWith("Assets/") && !AssetDatabase.IsValidFolder(p) &&
                (p.Contains("/Resources/") || p.StartsWith("Assets/Settings/"))));
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) if (s.enabled) roots.Add(s.path);
            used = new HashSet<string>(AssetDatabase.GetDependencies(roots.Distinct().ToArray(), true));

            groups = new List<Group>();

            // 1. 丸ごと使っていないアセット
            Group whole = new Group { title = "丸ごと使っていないアセット", note = "中の物を、ゲームで1つも使っていないフォルダ" };
            foreach (string f in new[] { "Assets/SpaceSkies Free", "Assets/Aseets_iroiro/LoafbrrAssets", "Assets/Aseets_iroiro/kΩsmaragd" })
            {
                if (AssetDatabase.IsValidFolder(f) && !AnyUsed(f)) whole.folders.Add(f);
            }
            groups.Add(whole);

            // 2. 見本のシーン(デモ)
            Group demo = new Group { title = "アセットの見本のシーン", note = "アセットに入っていた、見本用のシーンとスクリプト" };
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.StartsWith("Assets/Scenes/") || Scenes.Contains(p) || used.Contains(p)) continue;
                if (whole.folders.Any(f => p.StartsWith(f + "/"))) continue;
                demo.files.Add(p);
            }
            foreach (string f in new[] { "Assets/ScifiOfficeLite/Scene", "Assets/ScifiOfficeLite/Scripts" })
            {
                if (AssetDatabase.IsValidFolder(f) && !AnyUsed(f))
                {
                    demo.folders.Add(f);
                    demo.files.RemoveAll(p => p.StartsWith(f + "/"));
                }
            }
            groups.Add(demo);

            // 3. 懐中電灯のアセット(モデル1つだけ使っている)
            Group flash = new Group { title = "懐中電灯のアセットの、使っていない物", note = "Flashlight.FBX など、使っている物は残す" };
            AddUnusedFiles(flash, "Assets/Aseets_iroiro/Flashlight", null);
            groups.Add(flash);

            // 4. 効果音
            Group se = new Group { title = "使っていない効果音・音楽", note = "SEBank に登録していない音。必要なら、あとでもう一度ダウンロードできる", on = false };
            AddUnusedFiles(se, "Assets/Sound/SE", new[] { ".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac" });
            groups.Add(se);

            // 5. フォント
            Group font = new Group { title = "使っていないフォント", note = "onryou、怖い明朝体 など(ライセンスの説明書きは残す)", on = false };
            AddUnusedFiles(font, "Assets/Font", new[] { ".ttf", ".otf", ".ttc", ".asset", ".png", ".mat" });
            groups.Add(font);

            // 6. そのほか
            Group misc = new Group { title = "そのほか", note = "使っていないテレイン、Unity の最初の説明書き など" };
            foreach (string p in new[] { "Assets/New Terrain.asset", "Assets/NoiseRT.renderTexture", "Assets/Readme.asset" })
                if (File.Exists(p) && !used.Contains(p)) misc.files.Add(p);
            if (AssetDatabase.IsValidFolder("Assets/_TerrainAutoUpgrade") && !AnyUsed("Assets/_TerrainAutoUpgrade")) misc.folders.Add("Assets/_TerrainAutoUpgrade");
            groups.Add(misc);

            foreach (Group g in groups)
            {
                g.bytes = g.files.Sum(Size) + g.folders.Sum(FolderSize);
                if (g.files.Count == 0 && g.folders.Count == 0) g.on = false;
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    private bool AnyUsed(string folder)
    {
        string pre = folder + "/";
        return used.Any(p => p.StartsWith(pre));
    }

    private void AddUnusedFiles(Group g, string folder, string[] exts)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (string guid in AssetDatabase.FindAssets("", new[] { folder }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetDatabase.IsValidFolder(p) || used.Contains(p)) continue;
            if (p.Contains(".fbm/")) continue;   // モデルの中に入っている絵は残す
            string ext = Path.GetExtension(p).ToLower();
            if (ext == ".txt" || ext == ".pdf" || ext == ".md" || ext == ".cs") continue;
            if (exts != null && !exts.Contains(ext)) continue;
            if (!g.files.Contains(p)) g.files.Add(p);
        }
    }

    private static long Size(string p) { try { return new FileInfo(p).Length; } catch { return 0; } }

    private static long FolderSize(string f)
    {
        try { return Directory.GetFiles(f, "*", SearchOption.AllDirectories).Where(x => !x.EndsWith(".meta")).Sum(x => new FileInfo(x).Length); }
        catch { return 0; }
    }

    private static string MB(long b) { return (b / 1048576f).ToString("0.0") + " MB"; }

    // ---------------------------------------------------------------------
    // 画面
    // ---------------------------------------------------------------------
    private void OnGUI()
    {
        if (groups == null) { if (GUILayout.Button("調べる")) Scan(); return; }

        EditorGUILayout.HelpBox("ゲームのシーン3つと Resources から、使っている物を調べました。\nチェックした物を消します。先に GitHub にコミットしておくと、元に戻せます。", MessageType.Info);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (Group g in groups)
        {
            int count = g.files.Count + g.folders.Count;
            using (new EditorGUI.DisabledScope(count == 0))
            {
                g.on = EditorGUILayout.ToggleLeft(g.title + "　(" + count + " 個 / " + MB(g.bytes) + ")", g.on && count > 0, EditorStyles.boldLabel);
            }
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField(g.note, EditorStyles.miniLabel);
            foreach (string f in g.folders.Take(6)) EditorGUILayout.LabelField("📁 " + f.Replace("Assets/", ""), EditorStyles.miniLabel);
            foreach (string f in g.files.Take(6)) EditorGUILayout.LabelField(f.Replace("Assets/", ""), EditorStyles.miniLabel);
            if (count > 12) EditorGUILayout.LabelField("…ほか " + (count - 12) + " 個", EditorStyles.miniLabel);
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(6);
        }
        EditorGUILayout.EndScrollView();

        long total = groups.Where(g => g.on).Sum(g => g.bytes);
        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("調べ直す", GUILayout.Height(30))) Scan();
            using (new EditorGUI.DisabledScope(total == 0))
            {
                if (GUILayout.Button("チェックした物を消す(" + MB(total) + ")", GUILayout.Height(30))) Delete();
            }
        }
    }

    private void Delete()
    {
        List<string> paths = new List<string>();
        foreach (Group g in groups.Where(x => x.on))
        {
            paths.AddRange(g.folders);
            paths.AddRange(g.files.Where(f => !g.folders.Any(d => f.StartsWith(d + "/"))));
        }
        if (paths.Count == 0) return;
        if (!EditorUtility.DisplayDialog("素材のお片づけ", paths.Count + " 個(フォルダをふくむ)を消します。\nよろしいですか？", "消す", "やめる")) return;

        List<string> failed = new List<string>();
        AssetDatabase.StartAssetEditing();
        try { AssetDatabase.DeleteAssets(paths.ToArray(), failed); }
        finally { AssetDatabase.StopAssetEditing(); }

        // 中身のないフォルダの .meta だけ残っている物(_Recovery.meta など)
        if (File.Exists("Assets/_Recovery.meta") && !Directory.Exists("Assets/_Recovery")) File.Delete("Assets/_Recovery.meta");

        AssetDatabase.Refresh();
        if (failed.Count > 0) Debug.LogWarning("[お片づけ] 消せなかった物:\n" + string.Join("\n", failed));
        EditorUtility.DisplayDialog("素材のお片づけ",
            "消しました。" + (failed.Count > 0 ? "\n(" + failed.Count + " 個は消せませんでした。Console を見てください)" : "") +
            "\n\nゲームを最初から最後まで再生して、ピンク色や音の抜けがないか確かめてください。", "OK");
        Scan();
        Repaint();
    }
}

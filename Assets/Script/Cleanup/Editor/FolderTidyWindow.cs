using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// フォルダの整理整頓ウィンドウ。
///  Tools/Cleanup/フォルダを整理整頓する
///
/// 自分で作ったフォルダ(Script / Material / Model / Texture / Prefab / Scenes / Sound / TutorialInfo)の中を見て、
/// 種類ごとの置き場所に動かします。
///   .cs          → Assets/Script
///   .mat         → Assets/Material
///   .png など    → Assets/Texture   (モデルの横にある絵は Assets/Model)
///   .fbx         → Assets/Model
///   .prefab      → Assets/Prefab
///   .controller  → Assets/Animation
///   アイテムのデータ(.asset) → Assets/GameData
///
/// Unity の機能(AssetDatabase.MoveAsset)で動かすので、シーンやプレハブのつながりは切れません。
///
/// 動かさない物:
///   ・スクリプトの中に "Assets/..." と場所が書いてある物(ツールが場所で読みこむため)
///   ・Resources フォルダの物、Settings フォルダの物、シーンの横の明るさデータ
///   ・アセットストアから入れたアセットの中身
///
/// 動かした記録は プロジェクト/Logs/FolderTidy_last.txt に残り、「元に戻す」で戻せます。
/// </summary>
public class FolderTidyWindow : EditorWindow
{
    // ---------------------------------------------------------------------
    // データ
    // ---------------------------------------------------------------------
    private class Item
    {
        public string src;
        public string dst;      // 消す物は null
        public string why;
        public bool on = true;
    }

    private class Group
    {
        public string title;
        public string note;
        public bool open = true;
        public bool del;        // true なら「消す」グループ
        public List<Item> items = new List<Item>();
    }

    private const string LogPath = "Logs/FolderTidy_last.txt";

    // 調べるフォルダ
    private static readonly string[] OwnTops = { "Script", "Material", "Model", "Texture", "Prefab", "Animation", "GameData", "Scenes" };

    // 置き場所の名前にならない、よくあるフォルダ名
    private static readonly string[] Generic =
    {
        "materials", "material", "textures", "texture", "models", "model", "prefabs", "prefab",
        "scripts", "script", "images", "image", "animations", "animation", "meshes", "mesh"
    };

    // ファイル名から仲間を決める(上から順に見る)
    private static readonly string[,] Keywords =
    {
        { "keycard", "KeyCard" }, { "access_card", "KeyCard" }, { "reader_", "KeyCard" },
        { "exitkey", "ExitKey" },
        { "blood", "Horror" }, { "fog", "Horror" }, { "horror", "Horror" },
        { "shadowlop", "Enemy" }, { "monster", "Enemy" },
        { "row_", "UI" }, { "slot_", "UI" }, { "stamina", "UI" }, { "battery_gauge", "UI" },
        { "icon_", "UI" }, { "preview_", "UI" },
        { "remy", "Character" }, { "running", "Character" }, { "walking", "Character" },
        { "gameover", "GameOver" }, { "poster", "Poster" }, { "title", "Title" },
    };

    // Script フォルダの直下にあるスクリプトの仲間
    private static readonly string[,] ScriptKeywords =
    {
        { "horror", "Horror" }, { "blood", "Horror" }, { "fog", "Horror" },
        { "flashlight", "Player" }, { "battery", "Player" },
        { "startbutton", "Title" }, { "title", "Title" },
    };

    private List<Group> groups;
    private List<string> locked;      // 場所が書いてあるので動かさない物
    private List<string> problems;    // 同じ名前があるなど
    private List<string> notes;       // 自分で確かめてほしい物
    private bool removeEmpty = true;
    private bool showReport;
    private Vector2 scroll;

    [MenuItem("Tools/Cleanup/フォルダを整理整頓する", false, 3)]
    public static void Open()
    {
        FolderTidyWindow w = GetWindow<FolderTidyWindow>("フォルダの整理整頓");
        w.minSize = new Vector2(640, 460);
        w.Scan();
    }

    // ---------------------------------------------------------------------
    // 調べる
    // ---------------------------------------------------------------------
    private void Scan()
    {
        groups = new List<Group>();
        locked = new List<string>();
        problems = new List<string>();
        notes = new List<string>();

        HashSet<string> lockFiles;
        HashSet<string> lockFolders;
        ReadPathsInCode(out lockFiles, out lockFolders);

        Group gType = new Group { title = "種類とちがうフォルダにあるファイル", note = "例: Material フォルダの中の .png → Texture フォルダへ" };
        Group gScript = new Group { title = "スクリプトを Script フォルダへ", note = "Sound や TutorialInfo の中のスクリプトを、Script の中にまとめる" };
        Group gEditor = new Group { title = "Editor フォルダの外にある、エディター専用スクリプト", note = "このままだと、ゲームを書き出す(ビルド)時にエラーになる" };
        Group gName = new Group { title = "名前の整理", note = "「KeyItem 1」「(1)」のような、コピーでできた名前を直す" };
        Group gJunk = new Group { title = "いらないファイル", note = "Mac の .DS_Store、Audacity の作業ファイル(.aup / .au) など。Unity では使えない", del = true };

        // 調べる対象のファイル
        List<string> files = new List<string>();
        foreach (string top in OwnTops)
        {
            string dir = "Assets/" + top;
            if (!Directory.Exists(dir)) continue;
            SearchOption opt = top == "Scenes" ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories;
            files.AddRange(Directory.GetFiles(dir, "*", opt));
        }
        if (Directory.Exists("Assets/Sound")) files.AddRange(Directory.GetFiles("Assets/Sound", "*", SearchOption.TopDirectoryOnly));
        if (Directory.Exists("Assets/TutorialInfo/Scripts")) files.AddRange(Directory.GetFiles("Assets/TutorialInfo/Scripts", "*", SearchOption.AllDirectories));

        HashSet<string> plannedDst = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string raw in files)
        {
            string p = raw.Replace('\\', '/');
            if (p.EndsWith(".meta") || Path.GetFileName(p).StartsWith(".")) continue;
            if (p.Contains("/Resources/") || HasAsmdefAbove(p)) continue;
            if (p.EndsWith("/FolderTidyWindow.cs")) continue;

            string dst = null;
            Group g = null;
            string why = null;

            string top = p.Split('/')[1];
            string ext = Path.GetExtension(p).ToLower();
            string file = Path.GetFileName(p);

            if (ext == ".cs")
            {
                // 1. エディター専用なのに Editor の外
                if (!p.Contains("/Editor/") && IsEditorOnly(p))
                {
                    string baseDir = top == "Script" ? Path.GetDirectoryName(p).Replace('\\', '/') : "Assets/Script";
                    dst = baseDir + "/Editor/" + file;
                    g = gEditor; why = "UnityEditor を使っている";
                }
                // 2. Script の外にあるスクリプト
                else if (top != "Script")
                {
                    if (top == "TutorialInfo") dst = "Assets/Script/" + (p.Contains("/Editor/") ? "Editor/" : "") + file;
                    else if (top == "Sound") dst = "Assets/Script/Sound/" + file;
                    else
                    {
                        string cat = Category(p, file);
                        if (p.Contains("/Editor/") && !cat.Split('/').Contains("Editor")) cat = Join(cat, "Editor");
                        dst = "Assets/Script/" + Join(cat, file);
                    }
                    g = gScript; why = top + " フォルダにある";
                }
                else
                {
                    string dir = Path.GetDirectoryName(p).Replace('\\', '/');
                    string newDir = FixCopiedFolderName(dir, p);
                    string newFile = FixCopiedFileName(p);

                    // 3. 「KeyItem 1」 「(1).cs」
                    if (newDir != dir || newFile != file)
                    {
                        dst = newDir + "/" + newFile;
                        g = gName;
                        why = newFile != file ? "ファイル名とクラス名をそろえる" : "フォルダ名を直す";
                    }
                    // 4. Script の直下にあるスクリプト
                    else if (dir == "Assets/Script")
                    {
                        string cat = Lookup(ScriptKeywords, file.ToLower());
                        if (cat != null)
                        {
                            dst = "Assets/Script/" + cat + "/" + file;
                            g = gScript; why = "Script の直下にある";
                        }
                    }
                }
            }
            else
            {
                string root = RootFor(p, ext);
                if (root != null && !InRightPlace(p, top, root, ext))
                {
                    // モデルの横にある絵は、モデルといっしょに
                    if (root == "Texture" && FolderHasModel(p)) root = "Model";
                    string cat = Category(p, file);
                    if (ext == ".rendertexture" && cat == "") cat = "RenderTexture";
                    dst = "Assets/" + root + "/" + Join(cat, file);
                    g = gType; why = top + " → " + root;
                }
            }

            if (dst == null || dst == p) continue;

            // 場所が書いてある物は動かさない(スクリプトはクラス名で読むので動かしてよい)
            if (ext != ".cs" && IsLocked(p, lockFiles, lockFolders))
            {
                locked.Add(p);
                continue;
            }
            // 行き先に同じ名前がある
            if (File.Exists(dst) || Directory.Exists(dst) || plannedDst.Contains(dst))
            {
                problems.Add(p + "\n　→ " + dst + " には同じ名前の物があるので、動かしませんでした");
                continue;
            }
            plannedDst.Add(dst);
            g.items.Add(new Item { src = p, dst = dst, why = why });
        }

        // いらないファイル(アセットストアの物もふくめて全部)
        foreach (string raw in Directory.GetFiles("Assets", "*", SearchOption.AllDirectories))
        {
            string p = raw.Replace('\\', '/');
            string n = Path.GetFileName(p).ToLower();
            if (n == ".ds_store" || n == "thumbs.db" || n == "desktop.ini" || n.EndsWith(".aup") || n.EndsWith(".orig"))
                gJunk.items.Add(new Item { src = p, why = "いらないファイル" });
        }
        foreach (string raw in Directory.GetDirectories("Assets", "*_data", SearchOption.AllDirectories))
        {
            string p = raw.Replace('\\', '/');
            if (Directory.GetFiles(p, "*.au", SearchOption.AllDirectories).Length > 0)
                gJunk.items.Add(new Item { src = p, why = "Audacity の作業フォルダ" });
        }
        // .au の入ったフォルダの中のファイルは、フォルダごと消すので外す
        gJunk.items.RemoveAll(a => gJunk.items.Any(b => b != a && a.src.StartsWith(b.src + "/")));

        // 自分で確かめてほしい物
        foreach (string guid in AssetDatabase.FindAssets("", OwnTops.Select(t => "Assets/" + t).Where(AssetDatabase.IsValidFolder).ToArray()))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string n = Path.GetFileNameWithoutExtension(p);
            if (Regex.IsMatch(n, @" \(\d+\)$") && !p.EndsWith(".cs"))
            {
                string original = Path.GetDirectoryName(p).Replace('\\', '/') + "/" + Regex.Replace(n, @" \(\d+\)$", "") + Path.GetExtension(p);
                notes.Add(p + (File.Exists(original) ? "\n　(" + Path.GetFileName(original) + " もあります。どちらを使っているか確かめてください)" : ""));
            }
        }

        groups.Add(gType);
        groups.Add(gScript);
        groups.Add(gEditor);
        groups.Add(gName);
        groups.Add(gJunk);
        foreach (Group g in groups) g.items.Sort((a, b) => string.CompareOrdinal(a.src, b.src));
    }

    // ---------------------------------------------------------------------
    // きまり
    // ---------------------------------------------------------------------

    // このファイルの種類の置き場所(null なら、どこにあってもよい)
    private static string RootFor(string p, string ext)
    {
        switch (ext)
        {
            case ".mat": case ".physicmaterial": case ".physicsmaterial": return "Material";
            case ".png": case ".jpg": case ".jpeg": case ".tga": case ".psd": case ".tif": case ".tiff": case ".bmp": case ".rendertexture": return "Texture";
            case ".fbx": case ".obj": case ".blend": return "Model";
            case ".prefab": return "Prefab";
            case ".controller": case ".anim": case ".overridecontroller": case ".mask": return "Animation";
            case ".asset":
                Type t = AssetDatabase.GetMainAssetTypeAtPath(p);
                if (t == null) return null;
                if (t == typeof(Mesh)) return "Model";
                if (typeof(ScriptableObject).IsAssignableFrom(t) && t.Assembly.GetName().Name.StartsWith("Assembly-CSharp")) return "GameData";
                return null;
        }
        return null;
    }

    private static bool InRightPlace(string p, string top, string root, string ext)
    {
        if (top == root) return true;
        if (top == "Model" && root == "Texture") return true;   // モデル用の絵は Model の中でよい
        if (top == "Scenes" && ext == ".asset") return true;     // シーンのデータ
        return false;
    }

    private static bool FolderHasModel(string p)
    {
        string dir = Path.GetDirectoryName(p);
        // Material の直下のような大きいフォルダは、いろいろ混ざっているので見ない
        if (dir.Replace('\\', '/').Split('/').Length < 3) return false;
        return Directory.GetFiles(dir).Any(f => f.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".obj", StringComparison.OrdinalIgnoreCase));
    }

    // 今の場所から、行き先の中のフォルダ名を決める
    private static string Category(string p, string file)
    {
        string[] parts = p.Split('/');
        List<string> segs = new List<string>();
        for (int i = 2; i < parts.Length - 1; i++)
        {
            string s = parts[i];
            if (Generic.Contains(s.ToLower())) continue;
            if (s.Contains("Meshy") || s.EndsWith("_fbx") || Regex.IsMatch(s, @"\d{8}")) continue;   // 自動でついた名前
            if (s == "TutorialInfo") continue;
            if (segs.Count > 0 && segs[segs.Count - 1] == s) continue;   // Horror/Horror → Horror
            segs.Add(s);
        }
        if (segs.Count > 0) return string.Join("/", segs);
        return Lookup(Keywords, file.ToLower()) ?? "";
    }

    private static string Lookup(string[,] table, string name)
    {
        for (int i = 0; i < table.GetLength(0); i++)
            if (name.Contains(table[i, 0])) return table[i, 1];
        return null;
    }

    private static string Join(string a, string b) { return string.IsNullOrEmpty(a) ? b : a + "/" + b; }

    // 「KeyItem 1」 のようなコピーのフォルダ名
    private static string FixCopiedFolderName(string dir, string p)
    {
        string[] parts = dir.Split('/');
        for (int i = 2; i < parts.Length; i++)
        {
            Match m = Regex.Match(parts[i], @"^(.+?)( \d+| \(\d+\))$");
            if (!m.Success) continue;
            string folder = string.Join("/", parts.Take(i + 1));
            string[] inside = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories);
            string name = inside.Length > 0 && inside.All(f => Path.GetFileName(f).ToLower().Contains("keycard")) ? "KeyCard" : m.Groups[1].Value;
            string fixedFolder = string.Join("/", parts.Take(i)) + "/" + name;
            // 元の名前のフォルダがあって、中身がちがう種類ならやめる(KeyItem 1 → KeyItem に混ぜない)
            if (name == m.Groups[1].Value && Directory.Exists(fixedFolder)) return dir;
            parts[i] = name;
            return string.Join("/", parts);
        }
        return dir;
    }

    // 「TitleMonsterWalk (1).cs」 → クラス名と同じなら 「TitleMonsterWalk.cs」
    private static string FixCopiedFileName(string p)
    {
        string file = Path.GetFileName(p);
        Match m = Regex.Match(Path.GetFileNameWithoutExtension(p), @"^(.+?) ?\(\d+\)$");
        if (!m.Success) return file;
        string cls = m.Groups[1].Value;
        string text = SafeRead(p);
        if (!Regex.IsMatch(text, @"\b(class|struct|enum|interface)\s+" + Regex.Escape(cls) + @"\b")) return file;
        return cls + ".cs";
    }

    private static bool IsEditorOnly(string p)
    {
        string text = SafeRead(p);
        if (!Regex.IsMatch(text, @"^\s*using\s+UnityEditor", RegexOptions.Multiline)) return false;
        if (text.Contains("#if UNITY_EDITOR")) return false;
        // シーンに付ける物は Editor に入れると外れてしまうので、動かさない
        if (Regex.IsMatch(text, @":\s*(MonoBehaviour|ScriptableObject|StateMachineBehaviour)\b")) return false;
        return true;
    }

    private static bool HasAsmdefAbove(string p)
    {
        string dir = Path.GetDirectoryName(p);
        while (!string.IsNullOrEmpty(dir) && dir.Replace('\\', '/') != "Assets")
        {
            if (Directory.GetFiles(dir, "*.asmdef").Length > 0) return true;
            dir = Path.GetDirectoryName(dir);
        }
        return false;
    }

    // スクリプトの中に書いてある "Assets/..." を集める
    private static void ReadPathsInCode(out HashSet<string> lockFiles, out HashSet<string> lockFolders)
    {
        lockFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        lockFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
        {
            string p = raw.Replace('\\', '/');
            if (p.StartsWith("Assets/TextMesh Pro/") || p.EndsWith("/FolderTidyWindow.cs")) continue;
            foreach (Match m in Regex.Matches(SafeRead(p), "\"(Assets/[^\"]+)\""))
            {
                string s = m.Groups[1].Value.TrimEnd('/');
                if (Path.HasExtension(s)) lockFiles.Add(s);
                else if (s.Split('/').Length >= 3) lockFolders.Add(s);   // Assets/Material のような大きいフォルダはのぞく
            }
        }
    }

    private static bool IsLocked(string p, HashSet<string> lockFiles, HashSet<string> lockFolders)
    {
        if (lockFiles.Contains(p)) return true;
        string dir = Path.GetDirectoryName(p).Replace('\\', '/');
        return lockFolders.Contains(dir);
    }

    private static string SafeRead(string p) { try { return File.ReadAllText(p); } catch { return ""; } }

    // ---------------------------------------------------------------------
    // 画面
    // ---------------------------------------------------------------------
    private void OnGUI()
    {
        if (groups == null) { if (GUILayout.Button("調べる")) Scan(); return; }

        EditorGUILayout.HelpBox(
            "チェックした物を動かします。シーンやプレハブとのつながりは切れません。\n" +
            "先に GitHub にコミットしておくと安心です。動かした物は「元に戻す」でも戻せます。", MessageType.Info);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (Group g in groups)
        {
            int onCount = g.items.Count(i => i.on);
            using (new EditorGUILayout.HorizontalScope())
            {
                g.open = EditorGUILayout.Foldout(g.open, g.title + "　(" + onCount + " / " + g.items.Count + ")", true, EditorStyles.foldoutHeader);
                using (new EditorGUI.DisabledScope(g.items.Count == 0))
                {
                    if (GUILayout.Button("全部", EditorStyles.miniButtonLeft, GUILayout.Width(44))) g.items.ForEach(i => i.on = true);
                    if (GUILayout.Button("なし", EditorStyles.miniButtonRight, GUILayout.Width(44))) g.items.ForEach(i => i.on = false);
                }
            }
            if (!g.open) continue;
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField(g.note, EditorStyles.miniLabel);
            if (g.items.Count == 0) EditorGUILayout.LabelField("ありません", EditorStyles.miniLabel);
            foreach (Item it in g.items)
            {
                string label = it.src.Replace("Assets/", "") + (g.del ? "　(消す)" : "\n　→ " + it.dst.Replace("Assets/", ""));
                using (new EditorGUILayout.HorizontalScope())
                {
                    it.on = EditorGUILayout.Toggle(it.on, GUILayout.Width(30));
                    EditorGUILayout.LabelField(label, EditorStyles.wordWrappedMiniLabel);
                }
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(6);
        }

        showReport = EditorGUILayout.Foldout(showReport, "動かさなかった物・確かめてほしい物 (" + (locked.Count + problems.Count + notes.Count) + ")", true, EditorStyles.foldoutHeader);
        if (showReport)
        {
            EditorGUI.indentLevel++;
            if (locked.Count > 0)
            {
                EditorGUILayout.LabelField("スクリプトに場所が書いてあるので、そのままにした物", EditorStyles.boldLabel);
                foreach (string s in locked) EditorGUILayout.LabelField(s.Replace("Assets/", ""), EditorStyles.miniLabel);
            }
            if (problems.Count > 0)
            {
                EditorGUILayout.LabelField("行き先に同じ名前があった物", EditorStyles.boldLabel);
                foreach (string s in problems) EditorGUILayout.LabelField(s.Replace("Assets/", ""), EditorStyles.wordWrappedMiniLabel);
            }
            if (notes.Count > 0)
            {
                EditorGUILayout.LabelField("名前に (1) が付いている物 (自分で確かめてください)", EditorStyles.boldLabel);
                foreach (string s in notes) EditorGUILayout.LabelField(s.Replace("Assets/", ""), EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUI.indentLevel--;
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        removeEmpty = EditorGUILayout.ToggleLeft("空になったフォルダを消す", removeEmpty);
        int total = groups.Sum(g => g.items.Count(i => i.on));
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("調べ直す", GUILayout.Height(30))) Scan();
            using (new EditorGUI.DisabledScope(!File.Exists(LogPath)))
            {
                if (GUILayout.Button("元に戻す", GUILayout.Height(30))) RestoreLast();
            }
            using (new EditorGUI.DisabledScope(total == 0))
            {
                if (GUILayout.Button("整理する (" + total + " 個)", GUILayout.Height(30))) Run();
            }
        }
    }

    // ---------------------------------------------------------------------
    // 動かす
    // ---------------------------------------------------------------------
    private void Run()
    {
        List<Item> moves = groups.Where(g => !g.del).SelectMany(g => g.items).Where(i => i.on).ToList();
        List<Item> dels = groups.Where(g => g.del).SelectMany(g => g.items).Where(i => i.on).ToList();
        string msg = moves.Count + " 個を動かして、" + dels.Count + " 個を消します。\n(消した物は「元に戻す」では戻りません)\n\nよろしいですか？";
        if (!EditorUtility.DisplayDialog("フォルダの整理整頓", msg, "整理する", "やめる")) return;

        // 行き先のフォルダを先に作る
        foreach (Item it in moves) EnsureFolder(Path.GetDirectoryName(it.dst).Replace('\\', '/'));

        List<string> log = new List<string>();
        List<string> failed = new List<string>();
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (Item it in moves)
            {
                string err = AssetDatabase.MoveAsset(it.src, it.dst);
                if (string.IsNullOrEmpty(err)) log.Add(it.src + "|" + it.dst);
                else failed.Add(it.src + " : " + err);
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }

        foreach (Item it in dels)
        {
            try
            {
                if (Directory.Exists(it.src)) Directory.Delete(it.src, true);
                else if (File.Exists(it.src)) File.Delete(it.src);
                if (File.Exists(it.src + ".meta")) File.Delete(it.src + ".meta");
            }
            catch (Exception e) { failed.Add(it.src + " : " + e.Message); }
        }

        AssetDatabase.Refresh();
        int emptied = removeEmpty ? RemoveEmptyFolders() : 0;

        if (log.Count > 0)
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllLines(LogPath, log, Encoding.UTF8);
        }
        if (failed.Count > 0) Debug.LogWarning("[整理整頓] うまくいかなかった物:\n" + string.Join("\n", failed));
        Debug.Log("[整理整頓] 動かした物:\n" + string.Join("\n", log));

        EditorUtility.DisplayDialog("フォルダの整理整頓",
            log.Count + " 個を動かしました。" + (dels.Count > 0 ? "\n" + dels.Count + " 個を消しました。" : "") +
            (emptied > 0 ? "\n空のフォルダを " + emptied + " 個消しました。" : "") +
            (failed.Count > 0 ? "\n\n" + failed.Count + " 個はうまくいきませんでした。Console を見てください。" : "") +
            "\n\nゲームを一度再生して、問題がないか確かめてください。", "OK");
        Scan();
        Repaint();
    }

    private void RestoreLast()
    {
        string[] lines = File.ReadAllLines(LogPath);
        if (!EditorUtility.DisplayDialog("フォルダの整理整頓", "前回動かした " + lines.Length + " 個を、元の場所に戻します。", "戻す", "やめる")) return;

        List<string> failed = new List<string>();
        foreach (string line in lines)
        {
            string[] a = line.Split('|');
            if (a.Length == 2) EnsureFolder(Path.GetDirectoryName(a[0]).Replace('\\', '/'));
        }
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string line in Enumerable.Reverse(lines))
            {
                string[] a = line.Split('|');
                if (a.Length != 2) continue;
                string err = AssetDatabase.MoveAsset(a[1], a[0]);
                if (!string.IsNullOrEmpty(err)) failed.Add(a[1] + " : " + err);
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }

        AssetDatabase.Refresh();
        RemoveEmptyFolders();
        File.Delete(LogPath);
        if (failed.Count > 0) Debug.LogWarning("[整理整頓] 戻せなかった物:\n" + string.Join("\n", failed));
        EditorUtility.DisplayDialog("フォルダの整理整頓", "元に戻しました。" + (failed.Count > 0 ? "\n" + failed.Count + " 個は戻せませんでした。Console を見てください。" : ""), "OK");
        Scan();
        Repaint();
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    // 自分のフォルダの中の、空のフォルダを消す(深い所から)
    private static int RemoveEmptyFolders()
    {
        List<string> tops = OwnTops.Select(t => "Assets/" + t).ToList();
        tops.Add("Assets/TutorialInfo");
        tops.Add("Assets/Sound");

        int count = 0;
        foreach (string top in tops)
        {
            if (!Directory.Exists(top)) continue;
            List<string> dirs = Directory.GetDirectories(top, "*", SearchOption.AllDirectories)
                .Select(d => d.Replace('\\', '/'))
                .OrderByDescending(d => d.Length).ToList();
            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) continue;
                bool empty = Directory.GetDirectories(d).Length == 0 &&
                             Directory.GetFiles(d).All(f => f.EndsWith(".meta") || Path.GetFileName(f).StartsWith("."));
                if (empty && AssetDatabase.DeleteAsset(d)) count++;
            }
        }
        return count;
    }
}

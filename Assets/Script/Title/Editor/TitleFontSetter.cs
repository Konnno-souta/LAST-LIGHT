using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// タイトル画面とロード画面の文字を、インベントリと同じフォント(07鉄瓶ゴシック SDF)にする。
///  ・インベントリのプレハブ(LeftPanel_A など)が使っているフォントをさがす
///  ・Titlle シーンの TextMeshPro の文字を、全部そのフォントにする(保存まで自動)
///  ・Resources/UIFontSettings を作る(ロード画面は、これを見てフォントを決める)
/// </summary>
public static class TitleFontSetter
{
    private const string SettingsPath = "Assets/Resources/UIFontSettings.asset";
    private static readonly string[] InventoryPrefabs =
    {
        "Assets/Prefab/LeftPanel_A.prefab", "Assets/Prefab/RightPanel_A.prefab", "Assets/Prefab/InventoryChrome_A.prefab"
    };

    [MenuItem("Tools/Font/タイトルとロードの文字を、インベントリと同じフォントにする", false, 1)]
    public static void Apply()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("フォント", "プレイ中は使えません。", "OK"); return; }

        TMP_FontAsset font = FindInventoryFont();
        if (font == null)
        {
            EditorUtility.DisplayDialog("フォント", "インベントリのフォントが見つかりませんでした。", "OK");
            return;
        }

        // ロード画面用の設定
        UIFontSettings settings = AssetDatabase.LoadAssetAtPath<UIFontSettings>(SettingsPath);
        if (settings == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            settings = ScriptableObject.CreateInstance<UIFontSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        settings.font = font;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();

        // タイトルのシーン
        string titlePath = FindTitleScenePath();
        int changed = 0;
        int legacy = 0;
        if (titlePath != null)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string backPath = SceneManager.GetActiveScene().path;

            Scene title = EditorSceneManager.OpenScene(titlePath, OpenSceneMode.Single);
            foreach (GameObject root in title.GetRootGameObjects())
            {
                foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t.font == font) continue;
                    Undo.RecordObject(t, "Font");
                    t.font = font;
                    t.fontSharedMaterial = font.material;
                    EditorUtility.SetDirty(t);
                    changed++;
                }
                // 古い Text(Tap to Start など)は、同じフォントの元のファイル(.ttf/.otf)にする
                Font source = font.sourceFontFile;
                foreach (UnityEngine.UI.Text t in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                {
                    if (source == null) { legacy++; continue; }
                    if (t.font == source) continue;
                    Undo.RecordObject(t, "Font");
                    t.font = source;
                    EditorUtility.SetDirty(t);
                    changed++;
                }
            }
            EditorSceneManager.MarkSceneDirty(title);
            EditorSceneManager.SaveScene(title);

            if (!string.IsNullOrEmpty(backPath) && backPath != titlePath) EditorSceneManager.OpenScene(backPath, OpenSceneMode.Single);
        }

        EditorUtility.DisplayDialog("フォント",
            "フォント: " + font.name + "\n\n" +
            "・タイトルの文字 " + changed + " 個を、このフォントにしました(保存ずみ)\n" +
            "・ロード画面も、このフォントを使います(" + SettingsPath + ")\n" +
            (titlePath == null ? "\nタイトルのシーンが見つかりませんでした。\n" : "") +
            (legacy > 0 ? "\n古い Text の文字が " + legacy + " 個、元のフォントファイルが見つからず変えられませんでした。\n" : "") +
            "\n文字の大きさが合わない時は、Font Size を少し直してください。", "OK");
    }

    private static TMP_FontAsset FindInventoryFont()
    {
        Dictionary<TMP_FontAsset, int> count = new Dictionary<TMP_FontAsset, int>();
        foreach (string p in InventoryPrefabs)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.font == null) continue;
                count[t.font] = count.TryGetValue(t.font, out int n) ? n + 1 : 1;
            }
        }
        if (count.Count > 0) return count.OrderByDescending(kv => kv.Value).First().Key;

        // 見つからない時は、名前でさがす
        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("鉄瓶")) return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        }
        return null;
    }

    private static string FindTitleScenePath()
    {
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (System.IO.Path.GetFileNameWithoutExtension(s.path).StartsWith("Tit")) return s.path;
        }
        return AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Titlle.unity") != null ? "Assets/Scenes/Titlle.unity" : null;
    }
}

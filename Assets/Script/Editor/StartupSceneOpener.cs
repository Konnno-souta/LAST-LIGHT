using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Unity を開いた時に、空っぽのシーン(Untitled)になっていたら、
/// 最後に開いていたシーンを自動で開きなおす。
///
///  Tools/Start/起動時のシーン/最後に開いたシーン   (はじめはこれ)
///  Tools/Start/起動時のシーン/いつも MainScene
///  Tools/Start/起動時のシーン/いつも タイトル
///  Tools/Start/起動時のシーン/使わない
///
/// 空っぽになる理由:
///   Unity は「最後に開いていたシーン」を Library フォルダに覚えています。
///   Unity が落ちた時、GitHub から取ってきた時(Library は GitHub に上がらない)、
///   保存していない新しいシーンのまま閉じた時などに、それが消えて Untitled になります。
///   このスクリプトは、覚える場所を別に持っているので、その時でも開きなおせます。
/// </summary>
[InitializeOnLoad]
public static class StartupSceneOpener
{
    private const string SessionKey = "StartupSceneOpener_Done";
    private const string TitleScene = "Assets/Scenes/Titlle.unity";
    private const string MainScene = "Assets/Scenes/MainScene.unity";

    // プロジェクトごとに別々に覚える
    private static string Key(string name) { return "StartupSceneOpener_" + Application.dataPath.GetHashCode() + "_" + name; }

    private static int Mode
    {
        get { return EditorPrefs.GetInt(Key("Mode"), 0); }   // 0 最後, 1 Main, 2 タイトル, 3 使わない
        set { EditorPrefs.SetInt(Key("Mode"), value); }
    }

    private static string LastScene
    {
        get { return EditorPrefs.GetString(Key("Last"), ""); }
        set { EditorPrefs.SetString(Key("Last"), value); }
    }

    static StartupSceneOpener()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorSceneManager.sceneSaved += OnSceneSaved;

        // Unity を起動した時に1回だけ(スクリプトの読み直しでは動かない)
        if (SessionState.GetBool(SessionKey, false)) return;
        SessionState.SetBool(SessionKey, true);
        EditorApplication.delayCall += OpenIfEmpty;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (!string.IsNullOrEmpty(scene.path)) LastScene = scene.path;
    }

    private static void OnSceneSaved(Scene scene)
    {
        if (!string.IsNullOrEmpty(scene.path)) LastScene = scene.path;
    }

    private static void OpenIfEmpty()
    {
        if (Mode == 3 || EditorApplication.isPlayingOrWillChangePlaymode) return;

        // 今のシーンが「保存していない空っぽのシーン」の時だけ
        if (SceneManager.sceneCount != 1) return;
        Scene now = SceneManager.GetActiveScene();
        if (!string.IsNullOrEmpty(now.path) || now.isDirty) return;
        if (now.rootCount > 2) return;   // 新しいシーンには、カメラと光の2つしかない

        string target = Pick();
        if (string.IsNullOrEmpty(target)) return;

        EditorSceneManager.OpenScene(target, OpenSceneMode.Single);
        Debug.Log("[起動時のシーン] 空っぽのシーンだったので " + Path.GetFileNameWithoutExtension(target) + " を開きました。(Tools/Start/起動時のシーン で変えられます)");
    }

    private static string Pick()
    {
        string[] order;
        switch (Mode)
        {
            case 1: order = new[] { MainScene, LastScene }; break;
            case 2: order = new[] { TitleScene, LastScene }; break;
            default: order = new[] { LastScene, MainScene }; break;
        }
        foreach (string p in order)
            if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;

        // Build に入っている最初のシーン
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.enabled && File.Exists(s.path)) return s.path;
        return null;
    }

    // ---------------------------------------------------------------------
    // メニュー
    // ---------------------------------------------------------------------
    private const string MenuRoot = "Tools/Start/起動時のシーン/";

    [MenuItem(MenuRoot + "最後に開いたシーン", false, 1)] private static void SetLast() { Mode = 0; }
    [MenuItem(MenuRoot + "いつも MainScene", false, 2)] private static void SetMain() { Mode = 1; }
    [MenuItem(MenuRoot + "いつも タイトル", false, 3)] private static void SetTitle() { Mode = 2; }
    [MenuItem(MenuRoot + "使わない", false, 4)] private static void SetOff() { Mode = 3; }

    [MenuItem(MenuRoot + "最後に開いたシーン", true)] private static bool CheckLast() { Menu_Checked(MenuRoot + "最後に開いたシーン", Mode == 0); return true; }
    [MenuItem(MenuRoot + "いつも MainScene", true)] private static bool CheckMain() { Menu_Checked(MenuRoot + "いつも MainScene", Mode == 1); return true; }
    [MenuItem(MenuRoot + "いつも タイトル", true)] private static bool CheckTitle() { Menu_Checked(MenuRoot + "いつも タイトル", Mode == 2); return true; }
    [MenuItem(MenuRoot + "使わない", true)] private static bool CheckOff() { Menu_Checked(MenuRoot + "使わない", Mode == 3); return true; }

    private static void Menu_Checked(string path, bool on) { UnityEditor.Menu.SetChecked(path, on); }
}

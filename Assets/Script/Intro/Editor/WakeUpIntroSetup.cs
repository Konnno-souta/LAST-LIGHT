using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 目覚めの演出(WakeUpIntro)を、今のシーンに置く / 消す。
/// </summary>
public static class WakeUpIntroSetup
{
    [MenuItem("Tools/Intro/目覚めの演出をシーンに置く", false, 1)]
    public static void Add()
    {
        if (EditorApplication.isPlaying) return;
        WakeUpIntro old = Object.FindFirstObjectByType<WakeUpIntro>(FindObjectsInactive.Include);
        if (old != null)
        {
            Selection.activeGameObject = old.gameObject;
            EditorUtility.DisplayDialog("目覚めの演出", "もう置いてあります。(選んでおきました)", "OK");
            return;
        }
        GameObject go = new GameObject("WakeUpIntro");
        Undo.RegisterCreatedObjectUndo(go, "Wake up intro");
        go.AddComponent<WakeUpIntro>();
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorUtility.DisplayDialog("目覚めの演出",
            "置きました。シーンを保存してください。\n\n" +
            "・再生すると、倒れた所から目を覚まして、起き上がってから操作できます\n" +
            "・Esc で飛ばせます\n" +
            "・時間や文字は、WakeUpIntro の Inspector で変えられます\n" +
            "・使わない時は、WakeUpIntro を非表示にしてください", "OK");
    }

    [MenuItem("Tools/Intro/目覚めの演出を消す", false, 2)]
    public static void Remove()
    {
        if (EditorApplication.isPlaying) return;
        WakeUpIntro old = Object.FindFirstObjectByType<WakeUpIntro>(FindObjectsInactive.Include);
        if (old == null) { EditorUtility.DisplayDialog("目覚めの演出", "置いてありません。", "OK"); return; }
        Undo.DestroyObjectImmediate(old.gameObject);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }
}

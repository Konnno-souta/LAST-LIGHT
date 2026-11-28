using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 「透明の床」を直す。SciFi Warehouse Kit の床は、レイヤー9に入っていて、カメラに映らない(当たり判定だけある)。
/// シーンの中の、レイヤー9の物を全部 Default(0) にする。
/// メニュー: Tools/Scene/透明の床を直す (レイヤー9を0に)
/// </summary>
public static class InvisibleFloorFixer
{
    [MenuItem("Tools/Scene/透明の床を直す (レイヤー9を0に)", false, 210)]
    public static void Fix()
    {
        int n = 0;
        string names = "";
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.layer != 9) continue;
            Undo.RecordObject(t.gameObject, "Layer fix");
            t.gameObject.layer = 0;
            if (n < 15) names += "\n - " + t.root.name + " / " + t.name;
            n++;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("透明の床", n == 0 ? "レイヤー9の物はありませんでした。" : "レイヤー9の物を " + n + " 個、Default にしました。" + names + (n > 15 ? "\n ほか" : ""), "OK");
    }
}

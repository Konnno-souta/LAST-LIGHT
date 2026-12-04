using UnityEditor;
using UnityEngine;

/// <summary>
/// ヒエラルキーの「--- 名前 ---」のフォルダを、色付きの見出しにする。
/// (HierarchyTidyWindow で作ったフォルダ用。ゲームには入らない)
/// </summary>
[InitializeOnLoad]
public static class HierarchyFolderDrawer
{
    private static GUIStyle style;

    static HierarchyFolderDrawer()
    {
        EditorApplication.hierarchyWindowItemOnGUI += Draw;
    }

    private static void Draw(int id, Rect rect)
    {
        GameObject g = EditorUtility.InstanceIDToObject(id) as GameObject;
        if (!HierarchyTidyWindow.IsFolder(g)) return;

        if (style == null)
        {
            style = new GUIStyle(EditorStyles.boldLabel);
            style.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
        }

        Rect bg = new Rect(rect.x, rect.y + 1, rect.width, rect.height - 2);
        bool selected = Selection.Contains(g);
        EditorGUI.DrawRect(bg, selected ? new Color(0.24f, 0.37f, 0.59f) : new Color(0.20f, 0.20f, 0.23f));
        EditorGUI.DrawRect(new Rect(bg.x, bg.y, 3, bg.height), new Color(0.85f, 0.25f, 0.2f));

        string label = g.name.Substring(HierarchyTidyWindow.FolderHead.Length,
            g.name.Length - HierarchyTidyWindow.FolderHead.Length - HierarchyTidyWindow.FolderTail.Length);
        GUI.Label(new Rect(bg.x + 8, bg.y, bg.width - 8, bg.height), label + "　(" + g.transform.childCount + ")", style);
    }
}

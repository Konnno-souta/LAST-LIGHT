using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 使っていないスクリプトを消すツール(1回使ったら、このファイルも消してよい)。
///  Tools/Cleanup/不要なスクリプトを消す
/// ・どのシーンやプレハブにも付いておらず、ほかのスクリプトからも呼ばれていない物だけを消す
/// ・エディター用なのにゲーム側に置かれていて、ビルドのじゃまになる物を消す / Editor フォルダへ移す
/// .meta もいっしょに消える。Git に入っているので、まちがえても元に戻せる。
/// </summary>
public static class ProjectCleanup
{
    // どこからも使われていない
    private static readonly string[] Unused =
    {
        "Assets/Script/CorridorMapGenerator.cs",
        "Assets/Script/HorrorFlicker.cs",
        "Assets/Script/HorrorLoopEffect.cs",
        "Assets/Script/HorrorVideoLoop.cs",
        "Assets/Script/WaveText.cs",
        "Assets/Script/Title/TitleMonsterPeek.cs",
        "Assets/Script/Player/LockedDoor.cs",
        // Unity の新しいプロジェクトに最初から入っている説明書き
        "Assets/TutorialInfo/Scripts/Readme.cs",
        "Assets/TutorialInfo/Scripts/Editor/ReadmeEditor.cs",
        "Assets/Readme.asset",
    };

    // エディター用なのにゲーム側にあり、ビルド(exe を作る)でエラーになる。もう使わない修理ツール
    private static readonly string[] EditorInRuntime =
    {
        "Assets/Script/FindBadSubmeshes.cs",
        "Assets/TutorialInfo/Scripts/CRoomLookFixer.cs",
    };

    // エディター用なのにゲーム側にある。ほかのツールが使っているので、消さずに Editor フォルダへ移す
    private const string MoveSrc = "Assets/Script/PinkMaterialFixer.cs";
    private const string MoveDstFolder = "Assets/Script/Editor";
    private const string MoveDst = "Assets/Script/Editor/PinkMaterialFixer.cs";

    [MenuItem("Tools/Cleanup/不要なスクリプトを消す", false, 1)]
    public static void Run()
    {
        if (EditorApplication.isPlaying) return;

        List<string> del = new List<string>();
        foreach (string p in Unused) if (Exists(p)) del.Add(p);
        foreach (string p in EditorInRuntime) if (Exists(p)) del.Add(p);
        bool move = Exists(MoveSrc) && !Exists(MoveDst);

        if (del.Count == 0 && !move)
        {
            EditorUtility.DisplayDialog("お片づけ", "消す物はもうありません。", "OK");
            return;
        }

        string list = "";
        foreach (string p in del) list += "・" + p.Replace("Assets/", "") + "\n";
        if (move) list += "\n移す: Script/PinkMaterialFixer.cs → Script/Editor/\n";
        if (!EditorUtility.DisplayDialog("お片づけ",
            "次のファイルを消します(" + del.Count + " 個)。\n\n" + list +
            "\n先に GitHub にコミットしておくと、いつでも元に戻せます。\n消しますか？", "消す", "やめる")) return;

        int n = 0;
        foreach (string p in del) if (AssetDatabase.DeleteAsset(p)) n++;

        if (move)
        {
            if (!AssetDatabase.IsValidFolder(MoveDstFolder)) AssetDatabase.CreateFolder("Assets/Script", "Editor");
            string err = AssetDatabase.MoveAsset(MoveSrc, MoveDst);
            if (!string.IsNullOrEmpty(err)) Debug.LogWarning("[お片づけ] 移せませんでした: " + err);
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("お片づけ",
            n + " 個のファイルを消しました。\n\n" +
            "コンパイルが終わったら、エラーが出ていないか Console を見てください。\n" +
            "問題なければ、このツール(Script/Cleanup フォルダ)も消してかまいません。", "OK");
    }

    private static bool Exists(string p)
    {
        return !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(p, AssetPathToGUIDOptions.OnlyExistingAssets));
    }
}

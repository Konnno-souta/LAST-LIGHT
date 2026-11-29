// Unity Recorder（ゲーム画面を動画で保存する公式の道具）を入れるメニュー
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

public static class RecorderInstaller
{
    static AddRequest request;

    [MenuItem("Tools/Video/1 録画の道具（Recorder）を入れる", false, 1)]
    static void Install()
    {
        if (request != null && !request.IsCompleted)
        {
            Debug.Log("[録画] いま入れている最中です。少し待ってください。");
            return;
        }
        Debug.Log("[録画] Unity Recorder を入れています……（1分くらいかかります）");
        request = Client.Add("com.unity.recorder");
        EditorApplication.update += Watch;
    }

    static void Watch()
    {
        if (request == null || !request.IsCompleted) return;
        EditorApplication.update -= Watch;

        if (request.Status == StatusCode.Success)
        {
            Debug.Log("[録画] 入りました：" + request.Result.displayName + " " + request.Result.version +
                      "\nメニュー Tools/Video/2 が出てきます。");
            EditorUtility.DisplayDialog("録画の準備",
                "Unity Recorder が入りました。\n\n" +
                "1. Game ビューの大きさを 1920x1080 にします\n" +
                "2. 再生ボタンを押します\n" +
                "3. F9 で録画開始、もう一度 F9 で停止\n\n" +
                "動画はプロジェクトの Recordings フォルダに入ります。",
                "OK");
        }
        else
        {
            Debug.LogError("[録画] 入れられませんでした：" + request.Error.message +
                           "\nWindow > Package Manager で「Recorder」を探して Install してください。");
        }
        request = null;
    }
}

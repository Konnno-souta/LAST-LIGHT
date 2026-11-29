// ゲーム画面を MP4 で録画するメニュー（Unity Recorder が入っているときだけ使えます）
// F9 : 録画開始 / 停止（再生中だけ）
// 動画は プロジェクトのフォルダ/Recordings に入ります。
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

public static class GameplayRecorder
{
    const string PrefFps = "GameplayRecorder.Fps";
    const string PrefWidth = "GameplayRecorder.Width";

    static RecorderController controller;
    static RecorderControllerSettings controllerSettings;
    static string lastFile;
    static double startTime;

    static string Folder
    {
        get { return Path.Combine(Path.GetDirectoryName(Application.dataPath), "Recordings"); }
    }

    static bool IsRecording
    {
        get { return controller != null && controller.IsRecording(); }
    }

    [InitializeOnLoadMethod]
    static void Init()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingPlayMode && IsRecording) Stop();
        };
    }

    [MenuItem("Tools/Video/2 録画 開始・停止 _F9", false, 20)]
    static void Toggle()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("録画", "先に再生ボタンを押してください。\n再生中に F9 で録画が始まります。", "OK");
            return;
        }
        if (IsRecording) Stop();
        else Begin();
    }

    static void Begin()
    {
        int fps = EditorPrefs.GetInt(PrefFps, 60);
        int width = EditorPrefs.GetInt(PrefWidth, 1920);
        int height = width * 9 / 16;

        Directory.CreateDirectory(Folder);
        string name = "Play_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        lastFile = Path.Combine(Folder, name);

        controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        controllerSettings.SetRecordModeToManual();
        controllerSettings.FrameRatePlayback = FrameRatePlayback.Constant;
        controllerSettings.FrameRate = fps;
        controllerSettings.CapFrameRate = true;

        MovieRecorderSettings movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "Gameplay";
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
        };
        movie.ImageInputSettings = new GameViewInputSettings
        {
            OutputWidth = width,
            OutputHeight = height
        };
        movie.CaptureAudio = true;
        movie.OutputFile = lastFile;

        controllerSettings.AddRecorderSettings(movie);

        controller = new RecorderController(controllerSettings);
        controller.PrepareRecording();
        if (!controller.StartRecording())
        {
            Debug.LogError("[録画] 録画を始められませんでした。Window > General > Recorder を一度開いてから、もう一度ためしてください。");
            controller = null;
            return;
        }
        startTime = EditorApplication.timeSinceStartup;
        Debug.Log("[録画] ● 録画開始（" + width + "x" + height + " " + fps + "fps）　F9 で停止");
    }

    static void Stop()
    {
        if (controller == null) return;
        controller.StopRecording();
        controller = null;
        if (controllerSettings != null) UnityEngine.Object.DestroyImmediate(controllerSettings);
        controllerSettings = null;

        double sec = EditorApplication.timeSinceStartup - startTime;
        Debug.Log("[録画] ■ 録画停止（約 " + sec.ToString("0") + " 秒）\n保存先：" + lastFile + ".mp4");
    }

    [MenuItem("Tools/Video/3 録画フォルダを開く", false, 21)]
    static void OpenFolder()
    {
        Directory.CreateDirectory(Folder);
        EditorUtility.RevealInFinder(Folder + Path.DirectorySeparatorChar);
    }

    [MenuItem("Tools/Video/画質/1920x1080 60fps（おすすめ）", false, 40)]
    static void Q1080p60() { SetQuality(1920, 60); }

    [MenuItem("Tools/Video/画質/1920x1080 30fps（PCが重いとき）", false, 41)]
    static void Q1080p30() { SetQuality(1920, 30); }

    [MenuItem("Tools/Video/画質/1280x720 30fps（もっと軽く）", false, 42)]
    static void Q720p30() { SetQuality(1280, 30); }

    static void SetQuality(int width, int fps)
    {
        EditorPrefs.SetInt(PrefWidth, width);
        EditorPrefs.SetInt(PrefFps, fps);
        Debug.Log("[録画] 画質：" + width + "x" + (width * 9 / 16) + " " + fps + "fps");
    }
}

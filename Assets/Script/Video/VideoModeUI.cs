// 動画を撮るときの手助け（Unity エディターの中だけで動きます）
// F10 : 画面の UI（文字やゲージ）を全部かくす / もとに戻す
// シーンに置く必要はありません。再生すると自動で出てきます。
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

public class VideoModeUI : MonoBehaviour
{
    public static VideoModeUI Instance;

    public KeyCode hideUIKey = KeyCode.F10;

    bool uiHidden;
    readonly Dictionary<Canvas, bool> savedStates = new Dictionary<Canvas, bool>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("VideoModeUI (録画用)");
        go.hideFlags = HideFlags.DontSave;
        Instance = go.AddComponent<VideoModeUI>();
        DontDestroyOnLoad(go);
    }

    void Update()
    {
        if (Input.GetKeyDown(hideUIKey)) SetUIHidden(!uiHidden);

        // UI をかくしている間に新しく出てきた画面（ゲームオーバーなど）は、そのまま見せます
    }

    public void SetUIHidden(bool hide)
    {
        if (hide == uiHidden) return;
        uiHidden = hide;

        if (hide)
        {
            savedStates.Clear();
            Canvas[] all = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Canvas c in all)
            {
                if (c == null || !c.isRootCanvas) continue;
                savedStates[c] = c.enabled;
                c.enabled = false;
            }
            Debug.Log("[録画] UI をかくしました（もう一度 F10 で戻ります）");
        }
        else
        {
            foreach (KeyValuePair<Canvas, bool> pair in savedStates)
            {
                if (pair.Key != null) pair.Key.enabled = pair.Value;
            }
            savedStates.Clear();
            Debug.Log("[録画] UI をもとに戻しました");
        }
    }
}
#endif

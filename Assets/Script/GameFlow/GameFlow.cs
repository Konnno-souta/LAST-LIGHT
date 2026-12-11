using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// ゲームの今の状態。
/// </summary>
public enum GamePhase
{
    Playing,    // ふつうに遊んでいる
    Caught,     // モンスターに捕まった演出の途中
    GameOver,   // ゲームオーバー画面
    Escaping,   // 脱出の演出の途中
}

/// <summary>
/// ゲームの状態を、1か所でまとめて持つ。
///
/// これまでは「捕まった」「電池が切れた」「所持品を開いた」などを、それぞれのスクリプトが
/// 別々に判断して、時間(Time.timeScale)やカーソルを書き換えていた。
/// そのため、捕まっている最中に所持品を開けたり、終わりの処理が2回起きる心配があった。
///
/// きまり:
///  ・入力を受け付けてよいのは IsPlaying の時だけ。(プレイヤー、所持品、ドア、アイテム)
///  ・終わり(GameOver / Escaping)になったら、もう他の状態には変わらない。
///    → 捕獲と電池切れが同時に起きても、ゲームオーバーは1回だけになる。
///  ・シーンを読みこみなおすと(リトライ)、Playing にもどる。
/// </summary>
public static class GameFlow
{
    public static GamePhase Phase { get; private set; } = GamePhase.Playing;

    /// <summary>ふつうに遊んでいる(入力を受け付けてよい)</summary>
    public static bool IsPlaying
    {
        get { return Phase == GamePhase.Playing; }
    }

    /// <summary>ゲームオーバーか脱出で、もう終わっている</summary>
    public static bool IsEnded
    {
        get { return Phase == GamePhase.GameOver || Phase == GamePhase.Escaping; }
    }

    /// <summary>状態が変わった時に呼ばれる</summary>
    public static event Action<GamePhase> PhaseChanged;

    private static bool hooked;

    // 「ドメインの再読みこみ」をOFFにしていても、再生のたびに最初の状態にもどす
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Phase = GamePhase.Playing;
        PhaseChanged = null;
        hooked = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (hooked)
        {
            return;
        }
        hooked = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
        {
            SetPhase(GamePhase.Playing);
        }
    }

    /// <summary>
    /// 状態を変える。変えられなかった時は false。
    ///  ・終わった後(GameOver / Escaping)は、もう変えられない
    ///  ・捕まっている途中に、脱出はできない
    /// </summary>
    public static bool TryChange(GamePhase next)
    {
        if (next == Phase || next == GamePhase.Playing)
        {
            return false;
        }
        if (IsEnded)
        {
            return false;
        }
        if (Phase == GamePhase.Caught && next == GamePhase.Escaping)
        {
            return false;
        }

        SetPhase(next);
        return true;
    }

    /// <summary>
    /// 捕まったけれど、倒されずに済んだ時(ダメージだけの設定の時)に、遊びにもどす。
    /// </summary>
    public static void ReleaseCaught()
    {
        if (Phase == GamePhase.Caught)
        {
            SetPhase(GamePhase.Playing);
        }
    }

    /// <summary>
    /// ゲームオーバーにして、ゲームオーバー画面を出す。
    /// 2回目以降(すでに終わっている時)は何もしないで false を返す。
    /// </summary>
    public static bool TriggerGameOver(string reason)
    {
        if (!TryChange(GamePhase.GameOver))
        {
            return false;
        }

        Debug.Log("[GameFlow] ゲームオーバー: " + reason);

        // 隠れている GameOverPanel も探す
        GameOverScreen screen = UnityEngine.Object.FindFirstObjectByType<GameOverScreen>(FindObjectsInactive.Include);
        if (screen != null)
        {
            screen.gameObject.SetActive(true);
        }
        else
        {
            Debug.LogWarning("[GameFlow] GameOverScreen がシーンに見つかりません。");
        }
        return true;
    }

    private static void SetPhase(GamePhase next)
    {
        if (Phase == next)
        {
            return;
        }
        Phase = next;
        if (PhaseChanged != null)
        {
            PhaseChanged(next);
        }
    }
}

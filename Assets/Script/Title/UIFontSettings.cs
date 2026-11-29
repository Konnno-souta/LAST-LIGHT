using TMPro;
using UnityEngine;

/// <summary>
/// ゲーム全体で使う文字のフォント。
/// Assets/Resources/UIFontSettings.asset に置くと、ロード画面などがこのフォントを使う。
/// Tools/Font/タイトルとロードの文字を、インベントリと同じフォントにする で自動で作られる。
/// </summary>
public class UIFontSettings : ScriptableObject
{
    [Tooltip("使うフォント(インベントリと同じ 07鉄瓶ゴシック SDF など)")]
    public TMP_FontAsset font;

    private static UIFontSettings cached;
    private static bool loaded;

    /// <summary>設定されたフォント。無ければ null</summary>
    public static TMP_FontAsset Font
    {
        get
        {
            if (!loaded)
            {
                loaded = true;
                cached = Resources.Load<UIFontSettings>("UIFontSettings");
            }
            return cached != null ? cached.font : null;
        }
    }
}

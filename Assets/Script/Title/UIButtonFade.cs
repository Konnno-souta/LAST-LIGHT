using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 「Tap to Start」の文字を、ゆっくり点めつさせる。
/// 文字(TextMeshPro / Text)だけを点めつさせる。ボタンの背景の画像は、さわらない。
/// (前は、ボタンの黒い背景の画像まで点めつして、黒い四角が見えていた)
/// </summary>
public class UIButtonFade : MonoBehaviour
{
    [Tooltip("いちばんうすい時の濃さ")]
    [Range(0f, 1f)][SerializeField] private float minAlpha = 0.15f;

    [Tooltip("1回の点めつの秒数")]
    [SerializeField] private float period = 2f;

    [Tooltip("ボタンの背景の画像を、見えなくするか")]
    [SerializeField] private bool hideBackground = true;

    private Graphic target;

    private void Start()
    {
        // 文字をさがす(自分か子ども)
        target = GetComponentInChildren<TMP_Text>(true);
        if (target == null) target = GetComponentInChildren<Text>(true);

        // ボタンの背景の画像は、透明にする(押せるのはそのまま)
        if (hideBackground)
        {
            Image bg = GetComponent<Image>();
            if (bg != null && bg != target)
            {
                Color c = bg.color;
                c.a = 0f;
                bg.color = c;
            }
            Button b = GetComponent<Button>();
            if (b != null && b.transition == Selectable.Transition.ColorTint)
            {
                b.transition = Selectable.Transition.None;
            }
        }
    }

    private void Update()
    {
        if (target == null) return;
        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(0.1f, period));
        Color c = target.color;
        c.a = Mathf.Lerp(minAlpha, 1f, k);
        target.color = c;
    }
}

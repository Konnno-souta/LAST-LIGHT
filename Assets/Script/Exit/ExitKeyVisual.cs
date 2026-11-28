using UnityEngine;

/// <summary>
/// 床に置いた「非常口の鍵」を、ゆっくり回して上下に揺らし、光を明滅させる(見つけやすくするため)。
/// </summary>
public class ExitKeyVisual : MonoBehaviour
{
    [SerializeField] private float spinSpeed = 45f;
    [SerializeField] private float bobHeight = 0.06f;
    [SerializeField] private float bobSpeed = 1.6f;
    [SerializeField] private Light glow;
    [SerializeField] private float glowMin = 0.6f;
    [SerializeField] private float glowMax = 1.8f;

    private Vector3 basePos;

    private void Start()
    {
        basePos = transform.localPosition;
        if (glow == null) glow = GetComponentInChildren<Light>();
    }

    private void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        float t = Mathf.Sin(Time.time * bobSpeed);
        transform.localPosition = basePos + Vector3.up * (t * bobHeight);
        if (glow != null) glow.intensity = Mathf.Lerp(glowMin, glowMax, (t + 1f) * 0.5f);
    }
}

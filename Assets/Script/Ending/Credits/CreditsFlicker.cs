using UnityEngine;

/// <summary>
/// エンドロールの廊下の、ちらつくライト。
/// ふだんは少しゆらぎ、ときどき、パチパチと消えかける。
/// </summary>
[RequireComponent(typeof(Light))]
public class CreditsFlicker : MonoBehaviour
{
    [Tooltip("ふだんの明るさ")]
    public float baseIntensity = 1.6f;

    [Tooltip("ゆらぎの大きさ(0 でゆらがない)")]
    [Range(0f, 1f)] public float wobble = 0.12f;

    [Tooltip("パチパチする間かく(秒)")]
    public Vector2 burstEvery = new Vector2(3f, 9f);

    [Tooltip("オフなら、パチパチしない")]
    public bool bursts = true;

    private Light lightComp;
    private float seed;
    private float nextBurst;
    private float burstLeft;

    private void Awake()
    {
        lightComp = GetComponent<Light>();
        seed = Random.value * 100f;
        nextBurst = Time.time + Random.Range(burstEvery.x, burstEvery.y);
    }

    private void Update()
    {
        float k = 1f + (Mathf.PerlinNoise(seed, Time.time * 3f) - 0.5f) * 2f * wobble;

        if (bursts)
        {
            if (burstLeft > 0f)
            {
                burstLeft -= Time.deltaTime;
                k *= Random.value < 0.45f ? 0.05f : Random.Range(0.6f, 1.2f);
            }
            else if (Time.time >= nextBurst)
            {
                burstLeft = Random.Range(0.15f, 0.7f);
                nextBurst = Time.time + Random.Range(burstEvery.x, burstEvery.y);
            }
        }

        lightComp.intensity = baseIntensity * k;
    }
}

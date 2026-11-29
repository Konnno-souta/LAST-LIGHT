using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 「暗さの調整」ツールが、もとの明るさを覚えておく所。シーンに1つだけ置かれる(_DarknessSettings)。
/// ゲーム中は何もしない。消すと「もとに戻す」ができなくなる。
/// </summary>
public class DarknessBaseline : MonoBehaviour
{
    [Header("いまの設定(ツールのスライダーの値)")]
    public float lightScale = 1f;
    public float sunScale = 1f;
    public float ambientScale = 1f;
    public float fogScale = 1f;
    public float exposure = 0f;
    public bool blackFog;

    [Header("もとの値")]
    public List<Light> lights = new List<Light>();
    public List<float> intensities = new List<float>();
    public Color ambientSky, ambientEquator, ambientGround, ambientLight;
    public float ambientIntensity;
    public float reflectionIntensity;
    public Color fogColor;
    public float fogDensity;
    public float fogStart, fogEnd;
    public bool saved;
}

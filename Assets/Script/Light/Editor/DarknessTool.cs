using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// ゲーム中(今開いているシーン)の暗さを、スライダーで調整するウィンドウ。
///  Tools/Light/暗さの調整
/// ・部屋のライト、外の光(Directional)、まわりの光(環境光)、霧、画面全体の明るさ を変えられる
/// ・懐中電灯、アイテムを見せる画面のライト、カードキーの光などは変えない
/// ・もとの明るさを覚えているので、何回動かしても、いつでも「もとに戻す」ができる
/// </summary>
public class DarknessTool : EditorWindow
{
    private const string HolderName = "_DarknessSettings";
    private const string VolumeName = "_Darkness_Volume";
    private const string ProfilePath = "Assets/Settings/DarknessProfile.asset";

    private float lightScale = 0.55f;
    private float sunScale = 0.3f;
    private float ambientScale = 0.4f;
    private float fogScale = 1.3f;
    private float exposure = 0f;
    private bool blackFog = false;

    [MenuItem("Tools/Light/暗さの調整", false, 1)]
    public static void Open()
    {
        DarknessTool w = GetWindow<DarknessTool>("暗さの調整");
        w.minSize = new Vector2(380, 380);
        DarknessBaseline b = FindBaseline();
        if (b != null && b.saved)
        {
            w.lightScale = b.lightScale; w.sunScale = b.sunScale; w.ambientScale = b.ambientScale;
            w.fogScale = b.fogScale; w.exposure = b.exposure; w.blackFog = b.blackFog;
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("今のシーン: " + EditorSceneManager.GetActiveScene().name, EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("1 が、もとの明るさです。小さくするほど暗くなります。\n懐中電灯の明るさは変わりません。", MessageType.Info);

        lightScale = EditorGUILayout.Slider("部屋のライト", lightScale, 0f, 1.5f);
        sunScale = EditorGUILayout.Slider("外の光(太陽)", sunScale, 0f, 1.5f);
        ambientScale = EditorGUILayout.Slider("まわりの光(環境光)", ambientScale, 0f, 1.5f);
        fogScale = EditorGUILayout.Slider("霧の濃さ", fogScale, 0.5f, 3f);
        exposure = EditorGUILayout.Slider("画面全体(露出)", exposure, -2.5f, 0.5f);
        blackFog = EditorGUILayout.Toggle("霧を黒にする", blackFog);
        if (exposure != 0f) EditorGUILayout.HelpBox("画面全体を変えると、懐中電灯の明かりも暗くなります。", MessageType.None);

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("少し暗く")) { lightScale = 0.7f; sunScale = 0.5f; ambientScale = 0.6f; fogScale = 1.15f; exposure = 0f; blackFog = false; }
            if (GUILayout.Button("暗く(おすすめ)")) { lightScale = 0.55f; sunScale = 0.3f; ambientScale = 0.4f; fogScale = 1.3f; exposure = 0f; blackFog = false; }
            if (GUILayout.Button("かなり暗く")) { lightScale = 0.35f; sunScale = 0.1f; ambientScale = 0.2f; fogScale = 1.6f; exposure = -0.3f; blackFog = false; }
        }
        if (GUILayout.Button("記事のやり方(太陽なし・環境光0・黒い霧。見えるのは懐中電灯と部屋のライトだけ)"))
        {
            lightScale = 0.45f; sunScale = 0f; ambientScale = 0f; fogScale = 1.4f; exposure = 0f; blackFog = true;
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("この明るさにする", GUILayout.Height(32))) Apply(lightScale, sunScale, ambientScale, fogScale, exposure, blackFog);
        if (GUILayout.Button("もとに戻す")) { Apply(1f, 1f, 1f, 1f, 0f, false); lightScale = sunScale = ambientScale = fogScale = 1f; exposure = 0f; blackFog = false; }

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("「この明るさにする」のあと、シーンを保存してください。\nプレイ中に動かした時は、止めると元に戻ります。", MessageType.None);
    }

    // ---------------------------------------------------------------------

    private static void Apply(float lights, float sun, float ambient, float fog, float exp, bool black)
    {
        DarknessBaseline b = FindBaseline();
        if (b == null)
        {
            GameObject go = new GameObject(HolderName);
            Undo.RegisterCreatedObjectUndo(go, "Darkness");
            b = go.AddComponent<DarknessBaseline>();
        }
        Undo.RecordObject(b, "Darkness");

        // 1回目は、もとの空気を覚える
        if (!b.saved)
        {
            b.ambientSky = RenderSettings.ambientSkyColor;
            b.ambientEquator = RenderSettings.ambientEquatorColor;
            b.ambientGround = RenderSettings.ambientGroundColor;
            b.ambientLight = RenderSettings.ambientLight;
            b.ambientIntensity = RenderSettings.ambientIntensity;
            b.reflectionIntensity = RenderSettings.reflectionIntensity;
            b.fogColor = RenderSettings.fogColor;
            b.fogDensity = RenderSettings.fogDensity;
            b.fogStart = RenderSettings.fogStartDistance;
            b.fogEnd = RenderSettings.fogEndDistance;
            b.saved = true;
        }

        // 新しく増えたライトは、今の明るさを「もと」として覚える
        HashSet<Light> known = new HashSet<Light>();
        for (int i = b.lights.Count - 1; i >= 0; i--)
        {
            if (b.lights[i] == null) { b.lights.RemoveAt(i); b.intensities.RemoveAt(i); continue; }
            known.Add(b.lights[i]);
        }
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (known.Contains(l) || Skip(l)) continue;
            b.lights.Add(l);
            b.intensities.Add(l.intensity);
        }

        // ライト
        int changed = 0;
        for (int i = 0; i < b.lights.Count; i++)
        {
            Light l = b.lights[i];
            Undo.RecordObject(l, "Darkness");
            float k = l.type == LightType.Directional ? sun : lights;
            l.intensity = b.intensities[i] * k;
            EditorUtility.SetDirty(l);
            changed++;
        }

        // まわりの光と霧
        RenderSettings.ambientSkyColor = b.ambientSky * ambient;
        RenderSettings.ambientEquatorColor = b.ambientEquator * ambient;
        RenderSettings.ambientGroundColor = b.ambientGround * ambient;
        RenderSettings.ambientLight = b.ambientLight * ambient;
        RenderSettings.ambientIntensity = b.ambientIntensity * ambient;
        RenderSettings.reflectionIntensity = b.reflectionIntensity * Mathf.Clamp01(ambient);
        RenderSettings.fogDensity = b.fogDensity * fog;
        Color fc = black ? new Color(0.01f, 0.01f, 0.012f) : b.fogColor * Mathf.Clamp(1f / fog, 0.3f, 1.2f);
        fc.a = 1f;
        RenderSettings.fogColor = fc;
        RenderSettings.fogEndDistance = b.fogEnd / Mathf.Max(0.5f, fog);

        SetExposure(exp);

        b.lightScale = lights; b.sunScale = sun; b.ambientScale = ambient; b.fogScale = fog; b.exposure = exp; b.blackFog = black;
        EditorUtility.SetDirty(b);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        SceneView.RepaintAll();
        Debug.Log("[暗さ] ライト " + changed + " 個 x" + lights.ToString("0.00") + " / 太陽 x" + sun.ToString("0.00") +
                  " / 環境光 x" + ambient.ToString("0.00") + " / 霧 x" + fog.ToString("0.00") + " / 露出 " + exp.ToString("0.0"));
    }

    /// <summary>変えないライト: 懐中電灯(カメラやプレイヤーの中)、アイテムを見せる画面、カードキーの光など</summary>
    private static bool Skip(Light l)
    {
        if (l == null) return true;
        if (l.GetComponentInParent<Camera>(true) != null) return true;
        Transform t = l.transform;
        while (t != null)
        {
            if (t.CompareTag("Player")) return true;
            string n = t.name;
            if (n.Contains("Flashlight") || n.Contains("KeyCard") || n.Contains("ExitKey") || n.Contains("ItemDisplay") || n.Contains("Reader")) return true;
            t = t.parent;
        }
        int itemLayer = LayerMask.NameToLayer("ItemDisplay");
        if (itemLayer >= 0 && l.cullingMask == (1 << itemLayer)) return true;
        foreach (MonoBehaviour mb in l.GetComponentsInParent<MonoBehaviour>(true))
        {
            string tn = mb.GetType().Name;
            if (tn == "HorrorCameraFollow" || tn == "ItemDisplayLighting" || tn == "KeyCardVisual" || tn == "KeyCardReader" || tn == "ItemPickup") return true;
        }
        return false;
    }

    private static void SetExposure(float exp)
    {
        GameObject vgo = GameObject.Find(VolumeName);
        if (Mathf.Abs(exp) < 0.001f)
        {
            if (vgo != null) Undo.DestroyObjectImmediate(vgo);
            return;
        }

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }
        ColorAdjustments ca;
        if (!profile.TryGet(out ca))
        {
            ca = profile.Add<ColorAdjustments>(true);
            AssetDatabase.AddObjectToAsset(ca, profile);
        }
        ca.postExposure.overrideState = true;
        ca.postExposure.value = exp;
        EditorUtility.SetDirty(ca);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        if (vgo == null)
        {
            vgo = new GameObject(VolumeName);
            Undo.RegisterCreatedObjectUndo(vgo, "Darkness");
        }
        Volume v = vgo.GetComponent<Volume>();
        if (v == null) v = vgo.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 50f;
        v.sharedProfile = profile;

        // カメラで「ポストプロセス」をオンにしないと、露出が効かない
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!c.CompareTag("MainCamera")) continue;
            UniversalAdditionalCameraData d = c.GetUniversalAdditionalCameraData();
            if (d != null && !d.renderPostProcessing)
            {
                Undo.RecordObject(d, "Darkness");
                d.renderPostProcessing = true;
                EditorUtility.SetDirty(d);
                Debug.Log("[暗さ] メインカメラの Post Processing をオンにしました。");
            }
        }
    }

    private static DarknessBaseline FindBaseline()
    {
        return Object.FindFirstObjectByType<DarknessBaseline>(FindObjectsInactive.Include);
    }
}

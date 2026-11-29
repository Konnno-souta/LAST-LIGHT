using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 操作説明のポスター(Assets/Material/Poster/Controls_Poster.png)を、壁に貼るツール。
///  Tools/Start/操作説明のポスターを貼る/スタート地点の横の壁
///  Tools/Start/操作説明のポスターを貼る/Sceneビューで見ている壁
///  Tools/Start/操作説明のポスターを消す
/// 暗くても読めるように、ポスターは少し光らせ、上に小さな明かりを付ける。
/// </summary>
public static class ControlsPosterPlacer
{
    private const string TexPath = "Assets/Material/Poster/Controls_Poster.png";
    private const string MatPath = "Assets/Material/Poster/Controls_Poster.mat";
    private const string PosterName = "ControlsPoster";

    private const float Width = 2.8f;              // m (Player は 1.5倍なので、少し大きめ)
    private const float Height = Width * 9f / 16f;
    private const float CenterHeight = 2.4f;       // 床からの高さ(m)

    [MenuItem("Tools/Start/操作説明のポスターを貼る/スタート地点の横の壁", false, 1)]
    public static void PlaceAtStart()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) { EditorUtility.DisplayDialog("ポスター", "Player が見つかりません。", "OK"); return; }

        Physics.SyncTransforms();
        Transform p = player.transform;
        float floorY = p.position.y;
        RaycastHit floorHit;
        if (Physics.Raycast(p.position + Vector3.up * 0.5f, Vector3.down, out floorHit, 5f, ~0, QueryTriggerInteraction.Ignore)) floorY = floorHit.point.y;

        Vector3 origin = new Vector3(p.position.x, floorY + CenterHeight, p.position.z);
        Vector3 fwd = p.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd);

        // 横の壁(左右)を先にさがす。なければ前の壁
        RaycastHit best = new RaycastHit();
        bool found = false;
        foreach (Vector3 dir in new[] { -right, right, fwd })
        {
            RaycastHit h;
            if (!Physics.Raycast(origin, dir, out h, 12f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Mathf.Abs(h.normal.y) > 0.3f) continue;
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue;
            if (!found || (dir != fwd && h.distance < best.distance) || (best.distance > 11f))
            {
                best = h;
                found = true;
            }
            if (found && dir != fwd) break;   // 横の壁が見つかったら、それにする
        }
        if (!found) { EditorUtility.DisplayDialog("ポスター", "近くに壁が見つかりませんでした。\nSceneビューで壁を見て、もう一つのメニューを使ってください。", "OK"); return; }

        Place(best.point, best.normal, floorY);
    }

    [MenuItem("Tools/Start/操作説明のポスターを貼る/Sceneビューで見ている壁", false, 2)]
    public static void PlaceAtSceneView()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv == null || sv.camera == null) { EditorUtility.DisplayDialog("ポスター", "Sceneビューを開いてください。", "OK"); return; }
        Physics.SyncTransforms();
        Transform c = sv.camera.transform;
        RaycastHit h;
        if (!Physics.Raycast(c.position, c.forward, out h, 200f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.normal.y) > 0.3f)
        {
            EditorUtility.DisplayDialog("ポスター", "Sceneビューの真ん中に、壁が見えていません。\n貼りたい壁を、画面の真ん中に映してから押してください。", "OK");
            return;
        }
        float floorY = h.point.y - CenterHeight;
        RaycastHit fh;
        if (Physics.Raycast(h.point + h.normal * 0.5f, Vector3.down, out fh, 20f, ~0, QueryTriggerInteraction.Ignore)) floorY = fh.point.y;
        Place(h.point, h.normal, floorY);
    }

    [MenuItem("Tools/Start/操作説明のポスターを消す", false, 20)]
    public static void Remove()
    {
        GameObject old = GameObject.Find(PosterName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private static void Place(Vector3 point, Vector3 normal, float floorY)
    {
        Material mat = GetMaterial();
        if (mat == null) return;

        GameObject old = GameObject.Find(PosterName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        normal.y = 0f;
        normal.Normalize();
        GameObject root = new GameObject(PosterName);
        Undo.RegisterCreatedObjectUndo(root, "Poster");
        root.transform.position = new Vector3(point.x, floorY + CenterHeight, point.z) + normal * 0.03f;
        root.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);   // 前(+Z)が壁の中、表が部屋の方

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Poster";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        quad.transform.localScale = new Vector3(Width, Height, 1f);
        MeshRenderer r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 上から照らす、小さな明かり
        GameObject lg = new GameObject("PosterLight");
        lg.transform.SetParent(root.transform, false);
        lg.transform.localPosition = new Vector3(0f, Height * 0.5f + 0.4f, -0.8f);
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.86f, 0.7f);
        l.intensity = 0.7f;
        l.range = 3.5f;
        l.shadows = LightShadows.None;

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        SceneView.lastActiveSceneView?.FrameSelected();
        EditorUtility.DisplayDialog("ポスター",
            "操作説明のポスターを貼りました。\n\n" +
            "・場所や向きは、ControlsPoster を動かして直せます\n" +
            "・大きさは、子どもの Poster の Scale で変えられます\n" +
            "・シーンを保存してください", "OK");
    }

    private static Material GetMaterial()
    {
        TextureImporter imp = AssetImporter.GetAtPath(TexPath) as TextureImporter;
        if (imp == null) { EditorUtility.DisplayDialog("ポスター", "ポスターの絵が見つかりません。\n" + TexPath, "OK"); return null; }
        if (imp.maxTextureSize < 2048 || imp.wrapMode != TextureWrapMode.Clamp)
        {
            imp.maxTextureSize = 2048;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);

        Material m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, MatPath);
        }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.15f);
        m.SetFloat("_Metallic", 0f);
        // 暗い所でも、うっすら読めるように光らせる
        m.EnableKeyword("_EMISSION");
        m.SetTexture("_EmissionMap", tex);
        m.SetColor("_EmissionColor", Color.white * 0.35f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }
}

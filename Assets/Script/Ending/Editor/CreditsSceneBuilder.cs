using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// エンドロールのシーン(Assets/Scenes/EndCredits.unity)を作るツール。
///  Tools/Exit/4. エンドロールのシーンを作る … 終わりのない廊下、歩く化け物、カメラ8台、スタッフロール
///  Tools/Exit/5. エンドロールだけ見る       … EndCredits を開いて再生する
/// 何回押しても、作り直すだけ(前のシーンは上書き)。
/// </summary>
public static class CreditsSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/EndCredits.unity";
    private const string ControllerPath = "Assets/Scenes/EndCredits_Monster.controller";

    private const string CorridorPath = "Assets/Aseets_iroiro/SciFi Warehouse Kit/Prefabs/Structures/Corridors/Corridor Passthrough.prefab";
    private const string CorridorLightsPath = "Assets/Aseets_iroiro/SciFi Warehouse Kit/Prefabs/Structures/Corridors/Corridor Passthrough Lights.prefab";
    private const string MonsterPath = "Assets/Aseets_iroiro/Shadowlop/_Prefabs/Shadowlop_Mesh.prefab";
    private const string WalkClipName = "Shadowlop_WALK";
    private const string IdleClipName = "Shadowlop_IDLE";
    private const string MusicFolder = "Assets/Sound/SE/06_BGM/Title";
    private const string MonsterMatPath = "Assets/Material/Fixed/Shadowlop_MAT_URP.mat";   // タイトルの化け物と同じ(ピンクにならない)

    private const float SegmentLength = 6f;
    private const int SegmentCount = 16;
    private const float KeepBehind = 30f;
    private const float MonsterScale = 1.4644276f;   // タイトルの化け物と同じ大きさ

    [MenuItem("Tools/Exit/4. エンドロールのシーンを作る", false, 60)]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("エンドロール", "プレイ中は使えません。", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        GameObject corridorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorridorPath) ?? FindPrefab("Corridor Passthrough");
        GameObject corridorLightsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorridorLightsPath) ?? corridorPrefab;
        GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPath) ?? FindPrefab("Shadowlop_Mesh");
        if (corridorPrefab == null || monsterPrefab == null)
        {
            EditorUtility.DisplayDialog("エンドロール", "廊下(Corridor Passthrough)か、化け物(Shadowlop_Mesh)のプレハブが見つかりません。", "OK");
            return;
        }

        string backPath = SceneManager.GetActiveScene().path;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------------- 空気(暗くて、霧が濃い) ----------------
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.035f, 0.04f, 0.045f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.025f, 0.028f, 0.032f);
        RenderSettings.fogDensity = 0.06f;
        RenderSettings.reflectionIntensity = 0.3f;

        // ---------------- 廊下 ----------------
        GameObject corridorRoot = new GameObject("EndlessCorridor");
        EndlessCorridor endless = corridorRoot.AddComponent<EndlessCorridor>();
        endless.segmentLength = SegmentLength;
        endless.keepBehind = KeepBehind;

        for (int i = 0; i < SegmentCount; i++)
        {
            bool lit = i % 3 == 1;
            GameObject seg = (GameObject)PrefabUtility.InstantiatePrefab(lit ? corridorLightsPrefab : corridorPrefab, corridorRoot.transform);
            seg.name = "Segment_" + i.ToString("00");
            seg.transform.localPosition = new Vector3(0f, 0f, -KeepBehind + i * SegmentLength);
            seg.transform.localRotation = Quaternion.identity;
            endless.segments.Add(seg.transform);
        }

        // 廊下の「中」の場所(真ん中・はば・床・天井)を、当たり判定で調べる
        float centerX, halfWidth, floorY, ceiling;
        MeasureInterior(endless.segments, out centerX, out halfWidth, out floorY, out ceiling);
        Debug.Log("[エンドロール] 廊下の中: 真ん中 x=" + centerX.ToString("0.00") + " はば=" + (halfWidth * 2f).ToString("0.0") +
                  "m 床 y=" + floorY.ToString("0.00") + " 天井の高さ=" + ceiling.ToString("0.0") + "m");

        for (int i = 0; i < SegmentCount; i++)
        {
            if (i % 2 != 0) continue;
            Transform seg = endless.segments[i];
            bool red = i % 8 == 4;
            GameObject lg = new GameObject(red ? "RedLight" : "CeilingLight");
            lg.transform.SetParent(seg, false);
            lg.transform.position = new Vector3(centerX, floorY + ceiling - 0.4f, seg.position.z + SegmentLength * 0.5f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = red ? new Color(1f, 0.1f, 0.07f) : new Color(0.82f, 0.88f, 0.95f);
            l.range = red ? 7f : 9f;
            l.intensity = red ? 1.3f : 1.7f;
            l.shadows = LightShadows.None;
            CreditsFlicker fl = lg.AddComponent<CreditsFlicker>();
            fl.baseIntensity = l.intensity;
            fl.bursts = i % 4 == 2 || red;
        }

        // ---------------- 化け物 ----------------
        GameObject monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab);
        monster.name = "Monster";
        monster.transform.position = new Vector3(centerX, floorY + 0.01f, 0f);
        monster.transform.rotation = Quaternion.identity;
        monster.transform.localScale = Vector3.one * MonsterScale;
        foreach (MonoBehaviour mb in monster.GetComponentsInChildren<MonoBehaviour>(true))
        {
            // 敵のAIなどが付いていたら外す(ただ歩くだけにする)
            if (mb != null && mb.GetType().Name.Contains("Enemy")) Object.DestroyImmediate(mb);
        }
        foreach (UnityEngine.AI.NavMeshAgent ag in monster.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) Object.DestroyImmediate(ag);

        // 化け物がピンクにならないように、タイトルと同じ URP のマテリアルにする
        FixMonsterMaterial(monster);

        Animator anim = monster.GetComponentInChildren<Animator>();
        if (anim == null) anim = monster.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.runtimeAnimatorController = MakeController();

        Bounds mbnds = GetBounds(monster);
        float monsterHeight = Mathf.Max(1.5f, mbnds.max.y - monster.transform.position.y);

        CreditsMonster cm = monster.AddComponent<CreditsMonster>();
        cm.animator = anim;
        cm.lookHeight = monsterHeight * 0.86f;
        cm.walkDirection = Vector3.forward;

        // 目のあたりの、赤い小さな光
        GameObject eye = new GameObject("EyeGlow");
        eye.transform.SetParent(monster.transform, false);
        eye.transform.position = monster.transform.position + Vector3.up * cm.lookHeight + Vector3.forward * 0.4f;
        Light el = eye.AddComponent<Light>();
        el.type = LightType.Point;
        el.color = new Color(1f, 0.05f, 0.02f);
        el.range = 1.8f;
        el.intensity = 0.9f;
        el.shadows = LightShadows.None;

        endless.follow = monster.transform;

        // ---------------- カメラ ----------------
        GameObject camRoot = new GameObject("CreditsCameras");
        CreditsCameraDirector director = camRoot.AddComponent<CreditsCameraDirector>();
        director.monster = cm;

        // 8台(多すぎると落ち着かないので、見やすいものだけ)
        AddShot(camRoot, director, "01_FollowBehind", CreditsShot.ShotType.FollowBehind, 9f, 50f, 5.5f, 2.6f, 0.6f, 1f, 0f, 0f, ceiling, halfWidth);
        AddShot(camRoot, director, "02_LeadFront", CreditsShot.ShotType.LeadFront, 9f, 45f, 5f, 2.3f, -0.3f, 1f, 0f, 0f, ceiling, halfWidth);
        AddShot(camRoot, director, "03_Orbit", CreditsShot.ShotType.Orbit, 10f, 50f, 4.2f, 2.2f, 0f, 12f, 0f, 0f, ceiling, halfWidth);
        AddShot(camRoot, director, "04_PassBy", CreditsShot.ShotType.PassBy, 10f, 42f, 0f, 1.4f, 2f, 1f, 0f, 0f, ceiling, halfWidth);
        AddShot(camRoot, director, "05_SideTrack", CreditsShot.ShotType.SideTrack, 8f, 45f, 0.5f, 2f, 9f, 1f, 0f, 0f, ceiling, halfWidth);
        AddShot(camRoot, director, "06_Handheld", CreditsShot.ShotType.Handheld, 9f, 55f, 3.8f, 2.7f, -0.4f, 1f, 0.8f, 0f, ceiling, halfWidth);
        AddShot(camRoot, director, "07_FaceCloseUp", CreditsShot.ShotType.FaceCloseUp, 7f, 32f, 2.6f, -0.1f, 0.2f, 1f, 0.1f, 0f, ceiling, halfWidth);
        AddShot(camRoot, director, "08_CraneUp", CreditsShot.ShotType.CraneUp, 9f, 50f, 4.5f, 0.5f, 0f, 1f, 0f, 0f, ceiling, halfWidth);

        // ---------------- スタッフロール ----------------
        GameObject rollGo = new GameObject("CreditsRoll");
        CreditsRoll roll = rollGo.AddComponent<CreditsRoll>();
        roll.font = FindFont();
        roll.music = FindMusic();
        roll.titleSceneName = FindTitleSceneName();

        // ---------------- 保存 ----------------
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuild(ScenePath);
        AssetDatabase.SaveAssets();

        string msg =
            "エンドロールのシーンを作りました。\n" + ScenePath + "\n\n" +
            "・終わりのない廊下(" + SegmentCount + " パーツを使い回し)\n" +
            "・歩く化け物(ときどき立ち止まって、カメラを見る)\n" +
            "・カメラ8台(CreditsCameras の子ども)\n" +
            "・スタッフロール(CreditsRoll の Credits 欄で文字を変えられる)\n" +
            "・Build Settings に追加しました\n\n" +
            "フォント: " + (roll.font != null ? roll.font.name : "見つからない") + "\n" +
            "音楽: " + (roll.music != null ? roll.music.name : "なし") + "\n\n" +
            "Tools/Exit/5 で、エンドロールだけ見られます。";

        if (!string.IsNullOrEmpty(backPath) && backPath != ScenePath &&
            EditorUtility.DisplayDialog("エンドロール", msg + "\n\nもとのシーンに戻りますか？", "戻る", "このまま"))
        {
            EditorSceneManager.OpenScene(backPath);
        }
        else if (string.IsNullOrEmpty(backPath) || backPath == ScenePath)
        {
            EditorUtility.DisplayDialog("エンドロール", msg, "OK");
        }
    }

    [MenuItem("Tools/Exit/5. エンドロールだけ見る", false, 61)]
    public static void PlayCredits()
    {
        if (EditorApplication.isPlaying) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog("エンドロール", "先に Tools/Exit/4 を押してください。", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
        EditorApplication.isPlaying = true;
    }

    // =====================================================================
    // 道具
    // =====================================================================
    private static void AddShot(GameObject root, CreditsCameraDirector director, string name, CreditsShot.ShotType type,
        float duration, float fov, float distance, float height, float side, float speed, float shake, float dutch,
        float ceiling, float halfWidth)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.position = new Vector3(0f, 2f, -distance);

        Camera c = go.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = Color.black;
        c.nearClipPlane = 0.05f;
        c.farClipPlane = 80f;
        c.fieldOfView = fov;
        c.enabled = director.shots.Count == 0;   // 編集中の Game ビュー用に、1台目だけオン(再生すると自動で切りかわる)

        CreditsShot s = go.AddComponent<CreditsShot>();
        s.type = type;
        s.duration = duration;
        s.fov = fov;
        s.distance = distance;
        s.height = height;
        s.side = side;
        s.speed = speed;
        s.shake = shake;
        s.dutch = dutch;
        s.ceilingHeight = ceiling;
        s.halfWidth = halfWidth;
        director.shots.Add(s);
    }

    private static void FixMonsterMaterial(GameObject monster)
    {
        Material urp = AssetDatabase.LoadAssetAtPath<Material>(MonsterMatPath);
        if (urp == null)
        {
            foreach (string guid in AssetDatabase.FindAssets("Shadowlop_MAT_URP t:Material"))
            {
                urp = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (urp != null) break;
            }
        }
        if (urp == null) { Debug.LogWarning("[エンドロール] Shadowlop_MAT_URP が見つかりません。化け物がピンクになるかもしれません。"); return; }

        foreach (Renderer r in monster.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = urp;
            r.sharedMaterials = mats;
        }
    }

    /// <summary>
    /// 廊下の中を調べる。廊下の横をいろいろな x で、左右・上下に当たり判定のレイを飛ばして、
    /// 「下に床、上に天井、左右に壁」がある、いちばん広いすき間を廊下の中とする。
    /// 見つからない時は、見た目の大きさ(Bounds)から決める。
    /// </summary>
    private static void MeasureInterior(List<Transform> segments, out float centerX, out float halfWidth, out float floorY, out float ceiling)
    {
        Bounds all = GetBounds(segments[0].gameObject);
        foreach (Transform t in segments) all.Encapsulate(GetBounds(t.gameObject));

        // 見つからない時の値: このキットの廊下は 6m 角で、置いた位置(左下の角)から +3m が真ん中
        centerX = segments[0].position.x + 3f;
        halfWidth = 2.2f;
        floorY = 0f;
        ceiling = 4.5f;

        Physics.SyncTransforms();
        float z = 3f;   // 化け物が立つあたり(Segment の z=0 から 6 の真ん中)
        float bestWidth = 0f;
        for (float x = all.min.x + 0.25f; x <= all.max.x - 0.25f; x += 0.25f)
        {
            Vector3 top = new Vector3(x, all.max.y + 1f, z);
            RaycastHit floorHit;
            // 上から下へ: 床をさがす(天井や屋根に当たったら、その下からもう一度)
            Vector3 start = top;
            bool gotFloor = false;
            float fy = 0f;
            float ceilY = 0f;
            for (int k = 0; k < 4; k++)
            {
                if (!Physics.Raycast(start, Vector3.down, out floorHit, 50f, ~0, QueryTriggerInteraction.Ignore)) break;
                Vector3 p = floorHit.point;
                // そこから上に、人が立てるくらい何もない空間があるか
                if (!Physics.CheckSphere(p + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore) &&
                    !Physics.Raycast(p + Vector3.up * 0.1f, Vector3.up, 2.2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    RaycastHit ch;
                    ceilY = Physics.Raycast(p + Vector3.up * 0.1f, Vector3.up, out ch, 20f, ~0, QueryTriggerInteraction.Ignore)
                        ? ch.point.y : Mathf.Min(all.max.y, p.y + 6f);
                    fy = p.y;
                    gotFloor = true;
                    break;
                }
                start = floorHit.point + Vector3.down * 0.05f;
            }
            if (!gotFloor) continue;

            // 左右の壁
            Vector3 mid = new Vector3(x, fy + 1.5f, z);
            RaycastHit l, r;
            if (!Physics.Raycast(mid, Vector3.left, out l, 15f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(mid, Vector3.right, out r, 15f, ~0, QueryTriggerInteraction.Ignore)) continue;
            float width = r.point.x - l.point.x;
            if (width < 2.2f || width > 12f || width <= bestWidth) continue;

            bestWidth = width;
            centerX = (l.point.x + r.point.x) * 0.5f;
            halfWidth = Mathf.Max(0.8f, width * 0.5f - 0.45f);
            floorY = fy;
            ceiling = Mathf.Clamp(ceilY - fy, 3f, 12f);
        }

        if (bestWidth <= 0f)
            Debug.LogWarning("[エンドロール] 当たり判定で廊下の中が見つかりませんでした。見た目の大きさから決めました。化け物が外にいたら、Monster の x を直してください。");
    }

    private static RuntimeAnimatorController MakeController()
    {
        AnimationClip walk = FindClip(WalkClipName);
        AnimationClip idle = FindClip(IdleClipName);
        if (walk == null) Debug.LogWarning("[エンドロール] 歩きのアニメーション(" + WalkClipName + ")が見つかりません。");

        if (AssetDatabase.LoadAssetAtPath<Object>(ControllerPath) != null) AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState ws = sm.AddState("Walk");
        ws.motion = walk;
        AnimatorState iss = sm.AddState("Idle");
        iss.motion = idle != null ? idle : walk;
        sm.defaultState = ws;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static AnimationClip FindClip(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                AnimationClip c = o as AnimationClip;
                if (c != null && !c.name.StartsWith("__preview__")) return c;
            }
        }
        return null;
    }

    private static TMP_FontAsset FindFont()
    {
        List<TMP_FontAsset> all = AssetDatabase.FindAssets("t:TMP_FontAsset")
            .Select(g => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(f => f != null).ToList();
        TMP_FontAsset pick = all.FirstOrDefault(f => f.name.Contains("鉄瓶"));
        if (pick == null) pick = all.FirstOrDefault(f => f.atlasPopulationMode == AtlasPopulationMode.Dynamic && !f.name.Contains("Liberation"));
        return pick != null ? pick : TMP_Settings.defaultFontAsset;
    }

    private static AudioClip FindMusic()
    {
        // 1. エンディング用の曲(eternal darkness など)  2. なければタイトルの曲
        AudioClip c = FindClipNamed("eternal darkness");
        if (c != null) return c;
        foreach (string folder in new[] { "Assets/Sound/SE/06_BGM/Ending", MusicFolder })
        {
            if (!AssetDatabase.IsValidFolder(folder)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            {
                c = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (c != null) return c;
            }
        }
        return null;
    }

    private static AudioClip FindClipNamed(string words)
    {
        string key = words.Replace(" ", "").ToLower();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path).Replace(" ", "").Replace("_", "").ToLower();
            if (name.Contains(key)) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }

    private static string FindTitleSceneName()
    {
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(s.path);
            if (n.StartsWith("Tit")) return n;
        }
        return "Titlle";
    }

    private static void AddToBuild(string path)
    {
        List<EditorBuildSettingsScene> list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => s.path == path)) return;
        list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    private static GameObject FindPrefab(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(p);
        }
        return null;
    }

    private static Bounds GetBounds(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool has = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }
}

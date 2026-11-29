using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

/// <summary>
/// MainScene から消えたモンスターを、前の設定(GitHub の 1つ前のシーンと同じ)で置き直す。
/// そして、スタート位置の扉(KeyDoor_BayDoor)が開くまで止めておく仕組み(MonsterWakeOnDoor)を付ける。
///  Tools/Enemy/モンスターを戻す(扉が開くまで止める)
///  Tools/Enemy/選んだモンスターに「扉が開くまで止める」を付ける
/// </summary>
public static class MonsterRestore
{
    private const string MonsterPrefabPath = "Assets/Aseets_iroiro/Shadowlop/_Prefabs/Shadowlop_Mesh.prefab";
    private const string ControllerGuid = "9b11e2c7f3af4274fb1c508c571b3e51";   // Assets/Scenes/Shadowlop_AC.controller
    private const string MaterialGuid = "a67736106b1f11d4b92a27f41a3b22b5";     // Shadowlop_DirtColor.mat (前のシーンで使っていた物)
    private static readonly Vector3 OldPosition = new Vector3(32.93367f, 0.11f, -105.11393f);
    private static readonly Quaternion OldRotation = new Quaternion(0f, -0.04134317f, 0f, 0.99914503f);

    [MenuItem("Tools/Enemy/モンスターを戻す(扉が開くまで止める)", false, 1)]
    public static void Restore()
    {
        if (EditorApplication.isPlaying) return;

        MonoBehaviour existing = FindAI();
        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog("モンスター", "シーンに、もうモンスター(" + existing.name + ")がいます。\nこのモンスターに、止める仕組みだけを付けますか？", "付ける", "やめる")) return;
            AddWake(existing.gameObject, true);
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath);
        if (prefab == null) { EditorUtility.DisplayDialog("モンスター", "化け物のプレハブが見つかりません。\n" + MonsterPrefabPath, "OK"); return; }
        System.Type aiType = FindType("ShadowlopEnemyAI");
        if (aiType == null) { EditorUtility.DisplayDialog("モンスター", "ShadowlopEnemyAI のスクリプトが見つかりません。", "OK"); return; }

        GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(m, "Monster");
        m.name = "Shadowlop_Mesh";
        m.transform.SetPositionAndRotation(OldPosition, OldRotation);
        m.transform.localScale = Vector3.one * 1.5f;

        // 見た目
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(MaterialGuid));
        if (mat != null)
        {
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                if (ms.Length > 0) { ms[0] = mat; r.sharedMaterials = ms; }
            }
        }

        // アニメーション
        Animator anim = m.GetComponent<Animator>();
        if (anim == null) anim = m.AddComponent<Animator>();
        RuntimeAnimatorController ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AssetDatabase.GUIDToAssetPath(ControllerGuid));
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;

        // NavMeshAgent(前と同じ設定)
        NavMeshAgent agent = m.GetComponent<NavMeshAgent>();
        if (agent == null) agent = m.AddComponent<NavMeshAgent>();
        int typeId = FindAgentTypeId();
        if (typeId != int.MinValue) agent.agentTypeID = typeId;
        agent.radius = 0.5f;
        agent.speed = 1f;
        agent.acceleration = 8f;
        agent.angularSpeed = 120f;
        agent.stoppingDistance = 0f;
        agent.height = 2f;
        agent.baseOffset = 0.1f;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

        // AI(前と同じ数字)
        Component ai = m.AddComponent(aiType);
        SerializedObject so = new SerializedObject(ai);
        SetF(so, "patrolWaitTime", 3f); SetF(so, "patrolSpeed", 1.5f); SetF(so, "sightRange", 12f); SetF(so, "sightAngle", 90f);
        SetF(so, "loseSightRange", 18f); SetF(so, "chaseSpeed", 5f); SetF(so, "attackRange", 1.9f); SetF(so, "attackCooldown", 1.5f);
        SetI(so, "attackDamage", 10); SetB(so, "useCatchSequence", true); SetF(so, "freezeDuration", 0.4f); SetF(so, "slowMotionScale", 0.15f);
        SetF(so, "slowMotionDuration", 3f); SetB(so, "syncToAttackAnimation", true); SetF(so, "gameOverAtNormalizedTime", 0.7f);
        SetF(so, "gameOverExtraDelay", 0.2f); SetF(so, "focusHeight", 1.1f); SetB(so, "killPlayerOnCatch", true); SetI(so, "maxHealth", 0);
        SerializedProperty mask = so.FindProperty("obstacleMask");
        if (mask != null) mask.intValue = 3;
        // 巡回ルート
        GameObject route = GameObject.Find("PatrolRoute_Auto");
        SerializedProperty pts = so.FindProperty("patrolPoints");
        if (route != null && pts != null)
        {
            pts.arraySize = route.transform.childCount;
            for (int i = 0; i < route.transform.childCount; i++) pts.GetArrayElementAtIndex(i).objectReferenceValue = route.transform.GetChild(i);
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        // 捕まったあと、ゲームオーバーの画面を出す(前と同じ)
        GameObject panel = FindInScene("GameOverPanel");
        FieldInfoEvent(ai, panel);

        // 足音やうなり声
        System.Type seType = FindType("EnemySE");
        if (seType != null)
        {
            Component se = m.AddComponent(seType);
            SerializedObject sso = new SerializedObject(se);
            SetF(sso, "stepLength", 1.6f); SetF(sso, "minMoveSpeed", 0.3f); SetB(sso, "playStinger", true);
            SetF(sso, "stingerCooldown", 15f); SetF(sso, "hearDistance", 30f);
            SerializedProperty iv = sso.FindProperty("idleInterval"); if (iv != null) iv.vector2Value = new Vector2(6f, 14f);
            SerializedProperty cv = sso.FindProperty("chaseInterval"); if (cv != null) cv.vector2Value = new Vector2(3f, 6f);
            sso.ApplyModifiedPropertiesWithoutUndo();
        }

        AddWake(m, false);
        Selection.activeGameObject = m;
        EditorSceneManager.MarkSceneDirty(m.scene);

        EditorUtility.DisplayDialog("モンスター",
            "モンスターを、前と同じ場所・設定で戻しました。\n" +
            "スタート位置の扉が開くまで、止まっています。\n\n" +
            "・巡回ルート: " + (route != null ? route.transform.childCount + " か所" : "なし(Tools/Enemy/巡回ルートを作り直す を押してください)") + "\n" +
            "・ゲームオーバーの画面: " + (panel != null ? "つないだ" : "見つからない") + "\n" +
            "・見張る扉: " + WatchedDoorName(m) + "\n\n" +
            "このあと:\n1. Tools/Enemy/巡回ルートを作り直す\n2. シーンを保存", "OK");
    }

    [MenuItem("Tools/Enemy/選んだモンスターに「扉が開くまで止める」を付ける", false, 2)]
    public static void AddWakeToSelected()
    {
        GameObject go = Selection.activeGameObject;
        if (go == null || go.GetComponent(FindType("ShadowlopEnemyAI")) == null)
        {
            MonoBehaviour ai = FindAI();
            if (ai == null) { EditorUtility.DisplayDialog("モンスター", "モンスター(ShadowlopEnemyAI)が見つかりません。", "OK"); return; }
            go = ai.gameObject;
        }
        AddWake(go, true);
    }

    private static void AddWake(GameObject m, bool showDialog)
    {
        MonsterWakeOnDoor w = m.GetComponent<MonsterWakeOnDoor>();
        if (w == null) w = Undo.AddComponent<MonsterWakeOnDoor>(m);
        Undo.RecordObject(w, "Monster wake");
        w.door = FindStartDoor();
        EditorUtility.SetDirty(w);
        EditorSceneManager.MarkSceneDirty(m.scene);
        if (showDialog)
        {
            Selection.activeGameObject = m;
            EditorUtility.DisplayDialog("モンスター", "「扉が開くまで止める」を付けました。\n見張る扉: " + WatchedDoorName(m) + "\n\nちがう扉にしたい時は、MonsterWakeOnDoor の Door に入れ直してください。\nシーンを保存してください。", "OK");
        }
    }

    private static string WatchedDoorName(GameObject m)
    {
        MonsterWakeOnDoor w = m.GetComponent<MonsterWakeOnDoor>();
        return w != null && w.door != null ? w.door.name : "見つからない(Door に入れてください)";
    }

    /// <summary>プレイヤーにいちばん近い KeyDoor_BayDoor(なければ、いちばん近い KeyDoor)</summary>
    private static KeyDoor FindStartDoor()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        Vector3 p = player != null ? player.transform.position : Vector3.zero;
        KeyDoor[] doors = Object.FindObjectsByType<KeyDoor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        KeyDoor best = doors.Where(d => d.name.Contains("BayDoor")).OrderBy(d => (d.transform.position - p).sqrMagnitude).FirstOrDefault();
        if (best == null) best = doors.OrderBy(d => (d.transform.position - p).sqrMagnitude).FirstOrDefault();
        return best;
    }

    private static void FieldInfoEvent(Component ai, GameObject panel)
    {
        if (panel == null) return;
        System.Reflection.FieldInfo f = ai.GetType().GetField("onCatchFinished",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        if (f == null) return;
        UnityEvent ev = f.GetValue(ai) as UnityEvent;
        if (ev == null) { ev = new UnityEvent(); f.SetValue(ai, ev); }
        UnityEventTools.AddBoolPersistentListener(ev, panel.SetActive, true);
        EditorUtility.SetDirty(ai);
    }

    private static int FindAgentTypeId()
    {
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null || mb.GetType().Name != "NavMeshSurface") continue;
            SerializedProperty p = new SerializedObject(mb).FindProperty("m_AgentTypeID");
            if (p != null) return p.intValue;
        }
        return int.MinValue;
    }

    private static MonoBehaviour FindAI()
    {
        return Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(mb => mb != null && mb.GetType().Name == "ShadowlopEnemyAI");
    }

    private static GameObject FindInScene(string name)
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t.gameObject;
            }
        }
        return null;
    }

    private static System.Type FindType(string name)
    {
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            System.Type t = asm.GetType(name);
            if (t != null) return t;
        }
        return null;
    }

    private static void SetF(SerializedObject so, string n, float v) { SerializedProperty p = so.FindProperty(n); if (p != null) p.floatValue = v; }
    private static void SetI(SerializedObject so, string n, int v) { SerializedProperty p = so.FindProperty(n); if (p != null) p.intValue = v; }
    private static void SetB(SerializedObject so, string n, bool v) { SerializedProperty p = so.FindProperty(n); if (p != null) p.boolValue = v; }
}

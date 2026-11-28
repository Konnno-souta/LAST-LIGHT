using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Cの建物(2階建てに改修)と、別館(崩れかけた研究棟)を、SciFi Warehouse Kit で組み立てるツール。
///
/// メニュー:
///   Tools/Scene/C と別館/1. Cの建物を作り直す (2階建て)
///   Tools/Scene/C と別館/2. 別館を作る (崩れかけた研究棟)
///   Tools/Scene/C と別館/3. 両方まとめて作る
///   Tools/Scene/C と別館/4. 古いCと別館を表示する (元に戻す)
///
/// ・古いCの中身と別館は、消さずに「非表示」にするだけ(4 で元に戻せる)
/// ・作った物は、シーンの一番上に「C_Building_v2」「Annex_Lab」としてできる
/// ・ほかの部屋や廊下は動かさない
/// ・作ったあと: NavMesh を焼き直す、Occlusion Culling を Clear する、シーンを保存
/// </summary>
public static class CAnnexBuilder
{
    // ---------------- キットの規格 ----------------
    private const float M = 6f;                 // 1マス
    private const float H = 9f;                 // 1階分の高さ(壁の高さ)
    private const float CeilUnder1F = 8.8f;     // 1階の天井の下面
    private const float CeilUnder2F = 17.8f;    // 2階の天井の下面
    // しゃがみで通るすき間の高さ。Player は大きさ1.5倍なので、しゃがむと 1.5m。立つと 3m
    private const float CrawlH = 1.75f;
    private const float VentH = 1.65f;
    // Player の体の太さは 1.5m(半径0.5 x 1.5倍)。すき間の幅は 2.2m 以上にする
    private const string KitKeyword = "SciFi Warehouse Kit/Prefabs";
    private const string KeyDoorPath = "Assets/Prefab/KeyDoor_BayDoor.prefab";
    private const string BrokenLightPath = "Assets/Prefab/BrokenLight.prefab";
    private const string YellowCardPath = "Assets/Prefab/KeyCard/KeyCard_Yellow.prefab";
    private const string ExitKeyPath = "Assets/Prefab/ExitKey/ExitKey_World.prefab";
    private const string MatFolder = "Assets/Material/CAnnex";

    // ---------------- 場所 ----------------
    // Cの建物: x 0..42, z(world) -5.53..24.47 。設計図の z は rz = world z + 5.53
    private const float CZ = -5.53f;
    // 別館: x 48..78, z(world) -41.53..12.47 。設計図の v は world z + 41.53
    private const float AZ = -41.53f;

    private const string CRootName = "C_Building_v2";
    private const string ARootName = "Annex_Lab";

    private static readonly Dictionary<string, GameObject> kitCache = new Dictionary<string, GameObject>();
    private static readonly List<string> missing = new List<string>();
    private static readonly List<string> log = new List<string>();

    private static Transform gStructure, gDoors, gProps, gLights, gBlood, gItems;
    private static Material matConcrete, matMetal, matShutter, matRubble;

    private enum Anchor { Center, Min, Max }
    private enum LightState { Steady, Flicker, Broken, Dead }

    // =====================================================================
    // メニュー
    // =====================================================================

    [MenuItem("Tools/Scene/C と別館/1. Cの建物を作り直す (2階建て)", false, 1)]
    public static void MenuC()
    {
        if (!Begin("Cの建物を作り直す")) return;
        HideOldC();
        BuildC();
        End("Cの建物を作り直しました。");
    }

    [MenuItem("Tools/Scene/C と別館/2. 別館を作る (崩れかけた研究棟)", false, 2)]
    public static void MenuAnnex()
    {
        if (!Begin("別館を作る")) return;
        HideOldAnnex();
        BuildAnnex();
        End("別館(崩れかけた研究棟)を作りました。");
    }

    [MenuItem("Tools/Scene/C と別館/3. 両方まとめて作る", false, 3)]
    public static void MenuBoth()
    {
        if (!Begin("Cの建物と別館を作る")) return;
        HideOldC();
        HideOldAnnex();
        BuildC();
        BuildAnnex();
        End("Cの建物と別館を作りました。");
    }

    [MenuItem("Tools/Scene/C と別館/4. 古いCと別館を表示する (元に戻す)", false, 20)]
    public static void MenuRestore()
    {
        if (EditorApplication.isPlaying) return;
        GameObject holder = FindRoot("_Hidden_by_CAnnexBuilder");
        int n = 0;
        if (holder != null)
        {
            CAnnexHiddenList list = holder.GetComponent<CAnnexHiddenList>();
            if (list != null)
            {
                foreach (GameObject g in list.objects)
                {
                    if (g == null) continue;
                    Undo.RecordObject(g, "Restore");
                    g.SetActive(true);
                    n++;
                }
            }
            Undo.DestroyObjectImmediate(holder);
        }
        foreach (string r in new[] { CRootName, ARootName })
        {
            GameObject g = FindRoot(r);
            if (g != null) { Undo.RecordObject(g, "Restore"); g.SetActive(false); }
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("C と別館", "古いCと別館を表示しました。(" + n + "個)\n新しく作った物は非表示にしました(消してはいません)。", "OK");
    }

    // =====================================================================
    // 開始・終了
    // =====================================================================

    private static bool Begin(string title)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("C と別館", "再生を止めてから実行してください。", "OK");
            return false;
        }
        kitCache.Clear();
        missing.Clear();
        log.Clear();
        Undo.SetCurrentGroupName(title);
        Random.InitState(1234);
        MakeMaterials();
        return true;
    }

    private static void End(string headline)
    {
        Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        string msg = headline + "\n\n" + string.Join("\n", log) +
                     "\n\nこのあとやること:\n" +
                     "・NavMesh Surface を選んで Bake\n" +
                     "・Occlusion Culling を使っていたら Clear\n" +
                     "・シーンを保存\n" +
                     "・黄色の目印(ItemSpot)は、アイテムを置く予定の場所です";
        if (missing.Count > 0) msg += "\n\n見つからなかったPrefab(飛ばしました):\n - " + string.Join("\n - ", missing);
        Debug.Log("[CAnnexBuilder]\n" + msg);
        EditorUtility.DisplayDialog("C と別館", msg, "OK");
    }

    // =====================================================================
    // 古い物をかくす
    // =====================================================================

    private static CAnnexHiddenList GetCAnnexHiddenList()
    {
        GameObject holder = FindRoot("_Hidden_by_CAnnexBuilder");
        if (holder == null)
        {
            holder = new GameObject("_Hidden_by_CAnnexBuilder");
            Undo.RegisterCreatedObjectUndo(holder, "Hidden list");
            holder.AddComponent<CAnnexHiddenList>();
        }
        CAnnexHiddenList l = holder.GetComponent<CAnnexHiddenList>();
        if (l == null) l = holder.AddComponent<CAnnexHiddenList>();
        return l;
    }

    private static void Hide(GameObject g)
    {
        if (g == null || !g.activeSelf) return;
        CAnnexHiddenList l = GetCAnnexHiddenList();
        Undo.RecordObject(l, "Hide");
        if (!l.objects.Contains(g)) l.objects.Add(g);
        Undo.RecordObject(g, "Hide");
        g.SetActive(false);
    }

    private static void HideOldC()
    {
        GameObject old = FindRoot(CRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        GameObject roomC = FindRoot("Room_C");
        int n = 0;
        if (roomC != null)
        {
            foreach (string child in new[] { "Floors_C", "Wall_C", "Ceiling_C", "Structure_C", "C_Old_Interior", "C_Interior_New" })
            {
                Transform t = roomC.transform.Find(child);
                if (t != null && t.gameObject.activeSelf) { Hide(t.gameObject); n++; }
            }
        }
        log.Add("古いCの中身をかくした: " + n + "グループ");

        // 黄色のカードキーのドアを、6x3のホールへの廊下の所へ動かす
        bool movedYellow = false;
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (!root.name.StartsWith("KeyDoor_BayDoor")) continue;
            System.Type kdType = FindType("KeyDoor");
            if (kdType == null) continue;
            Component kd = root.GetComponentInChildren(kdType, true);
            if (kd == null) continue;
            SerializedProperty tag = new SerializedObject(kd).FindProperty("requiredKeyTag");
            if (tag == null || tag.stringValue != "YellowCard") continue;
            Vector3 p = root.transform.position;
            if (Mathf.Abs(p.x) > 1.5f || p.z > 20f || p.z < -6f) continue;
            Undo.RecordObject(root.transform, "Move yellow door");
            root.transform.position = new Vector3(0f, 0f, 18f + CZ);
            root.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            log.Add("黄色のドアを、西の壁の6x3への廊下の所へ動かした");
            movedYellow = true;
        }
        if (!movedYellow)
        {
            log.Add("※黄色のドアが見つからなかったので、西の壁の6x3への口(rz18..24)は、あいたままです。\n  KeyDoor_BayDoor を置いて Tools/Key/3 で黄色にしてください");
        }
    }

    private static void HideOldAnnex()
    {
        GameObject old = FindRoot(ARootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        int n = 0;
        GameObject roomC = FindRoot("Room_C");
        if (roomC != null)
        {
            Transform corr = roomC.transform.Find("Corridors_C");
            if (corr != null)
            {
                foreach (Transform t in corr)
                {
                    Vector3 p = t.position;
                    if (p.y > 3f || p.x >= 41.9f) { Hide(t.gameObject); n++; }
                }
            }
            // Cの中に入っている、別館の床や壁(x が 42 より東)
            foreach (string child in new[] { "Floors_C", "Wall_C", "Ceiling_C", "Structure_C" })
            {
                Transform g = roomC.transform.Find(child);
                if (g == null) continue;
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                {
                    if (t == g || t.parent != g && t.parent.parent != g) continue;
                    if (t.position.x > 42.5f) { Hide(t.gameObject); n++; }
                }
            }
        }
        // 別館のあたりに、そのまま置いてある物(壊れた電灯など)
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == CRootName || root.name == ARootName || root.name.StartsWith("_Hidden")) continue;
            if (root.GetComponentInChildren<Camera>(true) != null) continue;
            Vector3 p = root.transform.position;
            if (p.x > 42.5f && p.x < 82f && p.z > -45f && p.z < 16f && p != Vector3.zero) { Hide(root); n++; }
        }
        log.Add("古い別館の通路などをかくした: " + n + "個");
    }

    // =====================================================================
    // Cの建物
    // =====================================================================

    private static Vector3 C(float x, float y, float rz) { return new Vector3(x, y, rz + CZ); }

    private static void BuildC()
    {
        GameObject root = new GameObject(CRootName);
        Undo.RegisterCreatedObjectUndo(root, "C");
        MakeGroups(root.transform);

        // ---- 床と天井 ----
        for (int ix = 0; ix < 7; ix++)
        {
            for (int iz = 0; iz < 5; iz++)
            {
                float x = ix * M, rz = iz * M;
                Spawn(FloorName(ix, iz), gStructure, C(x, 0f, rz), 0f);
                Spawn("Ceiling Closed", gStructure, C(x, 2f * H, rz), 0f);   // 一番上の天井(高さ18)
                bool atrium = x >= 18f && x < 30f;
                if (!atrium)
                {
                    Spawn(FloorName(ix + 3, iz), gStructure, C(x, H, rz), 0f); // 2階の床
                    Spawn("Ceiling Closed", gStructure, C(x, H, rz), 0f);       // 1階の天井
                }
            }
        }

        // ---- 外の壁 ----
        for (int lv = 0; lv < 2; lv++)
        {
            float y = lv * H;
            Spawn("Wall Corner", gStructure, C(0f, y, 0f), 0f);
            Spawn("Wall Corner", gStructure, C(0f, y, 30f), 90f);
            Spawn("Wall Corner", gStructure, C(42f, y, 0f), 270f);
            Spawn("Wall Corner", gStructure, C(42f, y, 30f), 180f);

            // 南(1階は、西の廊下の口 x6..12 と、青のドア x30..36 をあける)
            for (int i = 1; i <= 5; i++)
            {
                if (lv == 0 && (i == 1 || i == 5)) continue;
                string k = (lv == 0 && i == 3) ? "Wall Fan" : (lv == 1 && i == 2) ? "Wall Window" : "Wall Plain";
                WallX(i * M, 0f, y, k, true, false);
            }
            // 北
            for (int i = 1; i <= 5; i++)
            {
                string k = (lv == 0 && i == 2) ? "Wall Fan" : (lv == 1 && (i == 1 || i == 4)) ? "Wall Window" : "Wall Plain";
                WallX(i * M, 30f, y, k, false, false);
            }
            // 西(1階 rz18..24 は、黄色のドア)
            for (int k = 1; k <= 3; k++)
            {
                if (lv == 0 && k == 3) continue;
                WallZ(0f, k * M, y, "Wall Plain", true, false);
            }
            // 東(2階 rz12..18 は、別館への通路の口)
            for (int k = 1; k <= 3; k++)
            {
                string name = (lv == 1 && k == 2) ? "Wall Corridor" : "Wall Plain";
                WallZ(42f, k * M, y, name, false, false);
            }
        }

        // ---- 1階の仕切り ----
        string[] x18 = { "Wall Plain", "Wall Corridor", "Wall Plain", "Wall Corridor", "Wall Plain" };
        for (int k = 0; k < 5; k++) WallZ(18f, k * M, 0f, x18[k], true, true);
        string[] z12w = { "Wall Plain", "Wall Corridor", "Wall Plain" };
        for (int i = 0; i < 3; i++) WallX(i * M, 12f, 0f, z12w[i], true, true);
        string[] x30 = { "Wall Corridor", "Wall Plain", "Wall Plain", "Wall Plain", "Wall Corridor" };
        for (int k = 0; k < 5; k++) WallZ(30f, k * M, 0f, x30[k], false, true);
        WallX(30f, 12f, 0f, "Wall Plain", true, true);
        WallX(36f, 12f, 0f, "Wall Corridor", true, true);

        // ---- 2階の仕切り ----
        string[] x18b = { "Wall Plain", "Wall Plain", "Wall Plain", "Wall Corridor", "Wall Plain" };
        for (int k = 0; k < 5; k++) WallZ(18f, k * M, H, x18b[k], true, true);
        string[] z18 = { "Wall Plain", "Wall Corridor", "Wall Plain" };
        for (int i = 0; i < 3; i++) WallX(i * M, 18f, H, z18[i], true, true);
        string[] x30b = { "Wall Plain", "Wall Window", "Wall Window", "Wall Corridor", "Wall Window" };
        for (int k = 0; k < 5; k++) WallZ(30f, k * M, H, x30b[k], false, true);
        WallX(30f, 6f, H, "Wall Plain", true, true);
        WallX(36f, 6f, H, "Wall Plain", true, true);

        // ---- 吹き抜けの階段とつり橋 ----
        // 階段: x24.5..28.5、rz2.5 から rz19.5 へ、0m から 9m まで上る
        Stairs("C_Stairs", 24.5f, 28.5f, C(0, 0, 2.5f).z, C(0, 0, 19.5f).z, 0f, H, gStructure);
        // つり橋: x18..30、rz19.5..22.5、高さ9m
        Slab("C_Bridge", new Vector3(24f, H - 0.15f, C(0, 0, 21f).z), new Vector3(12f, 0.3f, 3f), matMetal, gStructure);
        Rail(new Vector3(18f, H, C(0, 0, 22.4f).z), new Vector3(30f, H, C(0, 0, 22.4f).z));
        Rail(new Vector3(18f, H, C(0, 0, 19.6f).z), new Vector3(24.4f, H, C(0, 0, 19.6f).z));
        Rail(new Vector3(28.6f, H, C(0, 0, 19.6f).z), new Vector3(30f, H, C(0, 0, 19.6f).z));

        // ---- 家具など ----
        BuildCProps();
        BuildCLights();
        BuildCBlood();
        BuildCItems();

        Finish(root);
        log.Add("Cの建物: 1階 5部屋 / 2階 3部屋 + 吹き抜け・階段・つり橋");
    }

    private static void BuildCProps()
    {
        // A エントランス: 受付カウンター、待合のベンチ
        PlaceOnFloor("Crate Long", gProps, 6f, C(0, 0, 4.6f).z, 90f, Anchor.Center, Anchor.Center, 0f);
        PlaceOnFloor("Crate Long", gProps, 10.5f, C(0, 0, 4.6f).z, 90f, Anchor.Center, Anchor.Center, 0f);
        PlaceOnFloor("Pallet", gProps, 15f, C(0, 0, 8f).z, 0f, Anchor.Center, Anchor.Center, 0f);
        PlaceOnFloor("Pallet", gProps, 3f, C(0, 0, 8f).z, 0f, Anchor.Center, Anchor.Center, 0f);
        PlaceOnFloor("Garbage Bin", gProps, 16.5f, C(0, 0, 1.2f).z, 0f, Anchor.Center, Anchor.Center, 0f);

        // B 倉庫: 棚の列(東西向き)。入口(南 x6..12、東 rz18..24、西 rz18..24)と、
        //         真ん中の十字の通路(x6.5..11.5 / rz16.5..24.5)は空けておく
        RowX(new[] { "Shelf Variation 01", "Shelf Variation 03" }, C(0, 0, 14.6f).z, 0.6f, 6.3f, 0f, 0f);
        RowX(new[] { "Shelf Variation 05", "Shelves Empty" }, C(0, 0, 14.6f).z, 11.7f, 17.4f, 0f, 0f);
        RowX(new[] { "Shelf Variation 02", "Shelf Variation 04" }, C(0, 0, 26f).z, 0.6f, 6.3f, 0f, 0f);
        RowX(new[] { "Shelf Variation 06", "Shelf Variation 01" }, C(0, 0, 26f).z, 11.7f, 17.4f, 0f, 0f);
        RowX(new[] { "Shelf Variation 03", "Shelves Empty", "Shelf Variation 05" }, C(0, 0, 29.2f).z, 0.6f, 17.4f, 0f, 0f);
        PlaceOnFloor("Crate Short", gProps, 1.6f, C(0, 0, 17.6f).z, 0f, Anchor.Center, Anchor.Center, 0f);
        // 少しだけ障害物(通路は2m以上残す。Player の体は 1.5m)
        PlaceRotated("Crate Long", 10.6f, C(0, 0, 21.2f).z, Tipped(25f, 90f));
        PlaceOnFloor("Cart", gProps, 7.6f, C(0, 0, 17.6f).z, 30f, Anchor.Center, Anchor.Center, 0f);
        PlaceOnFloor("Pallet", gProps, 7.4f, C(0, 0, 23.9f).z, 15f, Anchor.Center, Anchor.Center, 0f);
        PlaceOnFloor("Barrel", gProps, 14.4f, C(0, 0, 17.2f).z, 0f, Anchor.Center, Anchor.Center, 0f);
        PlaceRotated("Barrel", 15.6f, C(0, 0, 16.8f).z, Tipped(60f, 90f));
        GameObject bStack = PlaceOnFloor("Crate Short", gProps, 4.9f, C(0, 0, 17.3f).z, 20f, Anchor.Center, Anchor.Center, 0f);
        StackOn(bStack, "Crate Short", 55f);
        PlaceOnFloor("Garbage Bin", gProps, 13.8f, C(0, 0, 24.6f).z, 0f, Anchor.Center, Anchor.Center, 0f);

        // C 吹き抜け: 木箱、倒れた棚
        PlaceOnFloor("Crate Long", gProps, 20.8f, C(0, 0, 3.5f).z, 15f, Anchor.Center, Anchor.Center, 0f);
        PlaceRotated("Shelf Variation 04", 21f, C(0, 0, 14.5f).z, Tipped(0f, 85f));
        PlaceOnFloor("Barrel", gProps, 19.5f, C(0, 0, 28.5f).z, 0f, Anchor.Center, Anchor.Center, 0f);
        PlaceRotated("Barrel", 21f, C(0, 0, 27.5f).z, Tipped(40f, 90f));
        PlaceOnFloor("Pallet Variation 03", gProps, 21f, C(0, 0, 25f).z, 20f, Anchor.Center, Anchor.Center, 0f);

        // D 発電機室: 大きな機械(木箱を積んだ台)、配管、配電盤
        GameObject g1 = PlaceOnFloor("Crate Long", gProps, 35f, C(0, 0, 6f).z, 0f, Anchor.Center, Anchor.Center, 0f);
        StackOn(g1, "Crate Short", 0f);
        GameObject g2 = PlaceOnFloor("Crate Long", gProps, 39.6f, C(0, 0, 6f).z, 0f, Anchor.Center, Anchor.Center, 0f);
        StackOn(g2, "Barrel", 0f);
        WallDecor("Fusebox 01", new Vector3(41.7f, 1.6f, C(0, 0, 9f).z), 180f);
        WallDecor("Fusebox 02", new Vector3(41.7f, 1.6f, C(0, 0, 3f).z), 180f);
        WallDecor("Pipes 03", new Vector3(30.3f, 0.4f, C(0, 0, 8f).z), 0f);

        // E ロッカー室: ロッカー(空の棚)、ベンチ
        Row(new[] { "Shelves Empty" }, 31.2f, C(0, 0, 13.5f).z, C(0, 0, 23.2f).z, true, 90f, 0f);
        Row(new[] { "Shelves Empty" }, 41.0f, C(0, 0, 15f).z, C(0, 0, 29f).z, true, 270f, 0f);
        PlaceOnFloor("Pallet", gProps, 36f, C(0, 0, 17.5f).z, 90f, Anchor.Center, Anchor.Center, 0f);
        PlaceOnFloor("Pallet", gProps, 36f, C(0, 0, 22.5f).z, 90f, Anchor.Center, Anchor.Center, 0f);

        // ---- 2階 ----
        // F 資料室: 棚と机
        Row(new[] { "Shelf Variation 01", "Shelf Variation 05" }, 2.6f, C(0, 0, 8f).z, C(0, 0, 16f).z, true, 0f, H);
        Row(new[] { "Shelf Variation 03", "Shelves Empty" }, 6.6f, C(0, 0, 8f).z, C(0, 0, 16f).z, true, 0f, H);
        Row(new[] { "Shelf Variation 06", "Shelf Variation 02" }, 10.6f, C(0, 0, 8f).z, C(0, 0, 16f).z, true, 0f, H);
        Desk(4f, C(0, 0, 3f).z, H);
        Desk(10f, C(0, 0, 3f).z, H);
        PlaceRotated("Crate Short", 15f, C(0, 0, 6.5f).z, Tipped(30f, 90f), H);

        // G 警備室: モニター(配電盤)、机、カメラ
        Desk(5f, C(0, 0, 25.5f).z, H);
        WallDecor("Fusebox 02", new Vector3(3f, H + 1.6f, C(0, 0, 29.7f).z), 270f);
        WallDecor("Fusebox 01", new Vector3(7f, H + 1.6f, C(0, 0, 29.7f).z), 270f);
        WallDecor("Security Cam", new Vector3(17.6f, H + 6.5f, C(0, 0, 28.5f).z), 225f);
        PlaceOnFloor("Shelves Empty", gProps, 15f, C(0, 0, 28.6f).z, 0f, Anchor.Center, Anchor.Center, H);

        // I 制御室: 操作台(長い木箱)、地図
        PlaceOnFloor("Crate Long", gProps, 37.5f, C(0, 0, 27.4f).z, 90f, Anchor.Center, Anchor.Center, H);
        PlaceOnFloor("Crate Long", gProps, 35f, C(0, 0, 14f).z, 0f, Anchor.Center, Anchor.Center, H);
        WallDecor("Fusebox 02", new Vector3(41.7f, H + 1.6f, C(0, 0, 25f).z), 180f);
        PlaceOnFloor("Crate Short", gProps, 40f, C(0, 0, 9f).z, 0f, Anchor.Center, Anchor.Center, H);
    }

    private static void BuildCLights()
    {
        CeilingLight(9f, C(0, 0, 6f).z, CeilUnder1F, LightState.Steady, 0f);      // A
        CeilingLight(4f, C(0, 0, 20f).z, CeilUnder1F, LightState.Broken, 0f);     // B
        CeilingLight(12.5f, C(0, 0, 27f).z, CeilUnder1F, LightState.Dead, 12f);   // B
        CeilingLight(24f, C(0, 0, 9f).z, CeilUnder2F, LightState.Flicker, 0f);    // 吹き抜け
        CeilingLight(24f, C(0, 0, 26f).z, CeilUnder2F, LightState.Dead, -10f);
        CeilingLight(36f, C(0, 0, 6f).z, CeilUnder1F, LightState.Flicker, 0f);    // D
        CeilingLight(36f, C(0, 0, 21f).z, CeilUnder1F, LightState.Steady, 0f);    // E
        CeilingLight(9f, C(0, 0, 9f).z, CeilUnder2F, LightState.Dead, 8f);        // F
        CeilingLight(12f, C(0, 0, 5f).z, CeilUnder2F, LightState.Flicker, 0f);    // F
        CeilingLight(9f, C(0, 0, 24f).z, CeilUnder2F, LightState.Steady, 0f);     // G
        CeilingLight(36f, C(0, 0, 18f).z, CeilUnder2F, LightState.Broken, 0f);    // I
        RedLight(new Vector3(33f, 6.2f, C(0, 0, 1.2f).z));
        RedLight(new Vector3(1.2f, 5.5f, C(0, 0, 21f).z));
        RedLight(new Vector3(40.8f, H + 6f, C(0, 0, 15f).z));
    }

    private static void BuildCBlood()
    {
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Splat_03", 15f, C(0, 0, 9.5f).z, 0f, 20f, 2.6f, 2.6f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Smear_01", 20f, C(0, 0, 9f).z, 0.006f, 100f, 8f, 1.8f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Splat_01", 26.5f, C(0, 0, 24.5f).z, 0f, 0f, 2f, 2f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Splat_02", 8f, C(0, 0, 22f).z, 0f, 45f, 2f, 2f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Splat_01", 6f, C(0, 0, 24f).z, H, 0f, 2.2f, 2.2f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Splat_02", 35f, C(0, 0, 2.5f).z, 0f, 70f, 1.8f, 1.8f);
    }

    private static void BuildCItems()
    {
        PlaceItemPrefab(YellowCardPath, new Vector3(5f, H + 0.9f, C(0, 0, 25.5f).z), "黄色のカードキー", true);
        PlaceBattery("BatteryAA", new Vector3(2.5f, 0.1f, C(0, 0, 27.6f).z), "電池(小)");
        PlaceBattery("BatteryC", new Vector3(40f, 0.1f, C(0, 0, 2f).z), "電池(大)");
        PlaceBattery("BatteryAA", new Vector3(15.5f, H + 0.1f, C(0, 0, 2.5f).z), "電池(小)");
        Spot("メモ: 黄色のカードは2階の警備室", new Vector3(40.5f, 0.1f, C(0, 0, 27.5f).z), new Color(0.75f, 0.6f, 0.45f));
        Spot("メモ: 別館の地図", new Vector3(39.5f, H + 1.1f, C(0, 0, 21f).z), new Color(0.75f, 0.6f, 0.45f));
    }

    // =====================================================================
    // 別館
    // =====================================================================

    private static Vector3 A(float x, float y, float v) { return new Vector3(x, y, v + AZ); }
    private static float AZv(float v) { return v + AZ; }

    private static void BuildAnnex()
    {
        GameObject root = new GameObject(ARootName);
        Undo.RegisterCreatedObjectUndo(root, "Annex");
        MakeGroups(root.transform);

        // ---- 床と天井 ----
        for (int ix = 0; ix < 5; ix++)
        {
            for (int iv = 0; iv < 9; iv++)
            {
                float x = 48f + ix * M, v = iv * M;
                Spawn(FloorName(ix, iv), gStructure, A(x, 0f, v), 0f);
                Spawn("Ceiling Closed", gStructure, A(x, 2f * H, v), 0f);

                bool hole = x == 60f && v == 24f;                 // 2階の廊下の床の穴
                bool stairVoid = x == 72f && v < 12f;             // 階段の吹き抜け
                if (hole || stairVoid) continue;
                Spawn(FloorName(ix + 2, iv), gStructure, A(x, H, v), 0f);
                Spawn("Ceiling Closed", gStructure, A(x, H, v), 0f);
            }
        }

        // ---- 外の壁 ----
        for (int lv = 0; lv < 2; lv++)
        {
            float y = lv * H;
            // 角
            if (lv == 1) Spawn("Wall Corner", gStructure, A(48f, y, 0f), 0f);
            Spawn("Wall Corner", gStructure, A(78f, y, 0f), 270f);
            Spawn("Wall Corner", gStructure, A(78f, y, 54f), 180f);
            if (lv == 0) Spawn("Wall Corner", gStructure, A(48f, y, 54f), 90f);

            // 南 (1階は、西の角が、半分だけ開いたシャッターなので、角の代わりに壁を置く)
            for (int i = 0; i <= 3; i++)
            {
                if (i == 0 && lv == 1) continue;
                WallX(48f + i * M, AZv(0f) - CZ, y, i == 2 ? "Wall Fan" : "Wall Plain", true, false, true);
            }
            // 北
            for (int i = 0; i <= 3; i++)
            {
                if (i == 0 && lv == 0) continue;
                WallX(48f + i * M, AZv(54f) - CZ, y, (lv == 1 && i == 2) ? "Wall Window" : "Wall Plain", false, false, true);
            }
            // 西
            for (int k = 0; k <= 8; k++)
            {
                if (lv == 1 && k == 0) continue;          // 2階の南西は、角が受け持つ
                if (lv == 0 && k == 8) continue;          // 1階の北西は、角が受け持つ
                if (lv == 0 && k == 0)
                {
                    // 半分だけ開いたシャッター(しゃがんで通る)
                    Crawl("Shutter_Crawl", new Vector3(48f, 0f, AZv(0f)), Vector3.forward, 0.6f, 4.8f, CrawlH, matShutter, true);
                    continue;
                }
                string name = (lv == 1 && k == 8) ? "Wall Corridor" : (lv == 0 && (k == 3 || k == 6)) ? "Wall Window" : "Wall Plain";
                WallZ(48f, AZv(k * M) - CZ, y, name, true, false, true);
            }
            // 東
            for (int k = 1; k <= 7; k++)
            {
                WallZ(78f, AZv(k * M) - CZ, y, (k == 4) ? "Wall Fan" : "Wall Plain", false, false, true);
            }
        }

        BuildAnnexPartitions();
        BuildAnnexRuins();
        BuildAnnexStairs();
        BuildAnnexProps();
        BuildAnnexLights();
        BuildAnnexBlood();
        BuildAnnexItems();
        BuildAnnexLinks();

        Finish(root);
        log.Add("別館: 1階 4部屋 + 配管室 / 2階 8部屋 + 隠し部屋。しゃがみの所 5か所");
    }

    private static void BuildAnnexPartitions()
    {
        // ---------------- 2階 ----------------
        float y = H;
        // 研究室側(x=60)の壁: 廊下の方を向く
        for (int k = 0; k < 9; k++)
        {
            string n = (k == 8 || k == 6 || k == 2) ? "Wall Corridor" : "Wall Plain";
            WallZ(60f, AZv(k * M) - CZ, y, n, true, true, true);
        }
        // 所長室側(x=66)の壁
        for (int k = 0; k < 9; k++)
        {
            string n = (k == 7 || k == 5 || k == 2 || k == 0) ? "Wall Corridor" : "Wall Plain";
            WallZ(66f, AZv(k * M) - CZ, y, n, false, true, true);
        }
        // 入口|実験室 (v42)
        WallX(48f, AZv(42f) - CZ, y, "Wall Plain", true, true, true);
        WallX(54f, AZv(42f) - CZ, y, "Wall Plain", true, true, true);
        // 実験室|標本保管庫 (v24): 西のマスは、天井が落ちて低いすき間
        Crawl("Lab_Collapse_Crawl", A(48f, y, 24f), Vector3.right, 1.8f, 2.4f, CrawlH, matConcrete, false);
        WallX(54f, AZv(24f) - CZ, y, "Wall Plain", true, true, true);
        // 所長室|監視室 (v42): 西は壁、東は通気口(隠し部屋へ)
        WallX(66f, AZv(42f) - CZ, y, "Wall Plain", false, true, true);
        Crawl("Vent_Crawl", A(72f, y, 42f), Vector3.right, 1.8f, 2.4f, VentH, matMetal, false);
        // 隠し部屋の壁 (x=72 v36..42、v36 x72..78)
        WallZ(72f, AZv(36f) - CZ, y, "Wall Plain", false, true, true);
        WallX(72f, AZv(36f) - CZ, y, "Wall Plain", false, true, true);
        // 監視室|休憩室 (v24): 西は壁の穴(しゃがみ)、東は壁
        Crawl("WallHole_Crawl", A(66f, y, 24f), Vector3.right, 2.6f, 2.2f, CrawlH, matConcrete, false);
        WallX(72f, AZv(24f) - CZ, y, "Wall Plain", false, true, true);
        // 休憩室|階段室 (v12)
        WallX(66f, AZv(12f) - CZ, y, "Wall Plain", false, true, true);
        WallX(72f, AZv(12f) - CZ, y, "Wall Plain", false, true, true);

        // ---------------- 1階 ----------------
        y = 0f;
        // 隔離病棟・焼却炉 | 搬出ホール (v30)
        string[] v30 = { "Wall Plain", "Wall Corridor", "Wall Plain", "Wall Corridor", "Wall Plain" };
        for (int i = 0; i < 5; i++) WallX(48f + i * M, AZv(30f) - CZ, y, v30[i], false, true, true);
        // 隔離病棟 | 焼却炉 (x=66)
        for (int k = 5; k < 9; k++) WallZ(66f, AZv(k * M) - CZ, y, "Wall Plain", true, true, true);
        // 病室の入口(x=60)。4番(v30..36)はつぶれている
        for (int k = 5; k < 9; k++) WallZ(60f, AZv(k * M) - CZ, y, k == 5 ? "Wall Plain" : "Wall Corridor", false, true, true);
        // 病室どうしの仕切り
        foreach (float v in new[] { 36f, 42f, 48f }) WallX(60f, AZv(v) - CZ, y, "Wall Plain", true, true, true);
        // 配管室 (x66..78、v12..18。天井 1.25m)
        WallX(66f, AZv(12f) - CZ, y, "Wall Plain", false, true, true);
        WallX(72f, AZv(12f) - CZ, y, "Wall Plain", false, true, true);
        WallX(66f, AZv(18f) - CZ, y, "Wall Plain", true, true, true);
        WallX(72f, AZv(18f) - CZ, y, "Wall Plain", true, true, true);
        Crawl("PipeRoom_Hatch", A(66f, 0f, 12f), Vector3.forward, 1.8f, 2.4f, VentH, matMetal, false);
        Slab("PipeRoom_LowCeiling", A(72f, CrawlH + 0.15f, 15f), new Vector3(12f, 0.3f, 6f), matMetal, gStructure);
    }

    private static void BuildAnnexRuins()
    {
        // ---- 2階の廊下の床の穴(x60..66、v24..30) ----
        for (int i = 0; i < 6; i++)
        {
            // ふちの、割れた床の板(下へ垂れ下がる)
            float x = 60.5f + i;
            Slab("BrokenEdge", new Vector3(x, H - 0.6f, AZv(24.4f)), new Vector3(0.9f, 0.25f, 1.4f), matConcrete, gStructure).transform.rotation = Quaternion.Euler(-35f + Random.Range(-10f, 10f), Random.Range(-15f, 15f), 0f);
            Slab("BrokenEdge", new Vector3(x, H - 0.6f, AZv(29.6f)), new Vector3(0.9f, 0.25f, 1.4f), matConcrete, gStructure).transform.rotation = Quaternion.Euler(35f + Random.Range(-10f, 10f), Random.Range(-15f, 15f), 0f);
        }
        // 穴の手前と奥の、バリケード(木箱を横に並べる。落ちないように)
        foreach (float v in new[] { 22.8f, 31.2f })
        {
            PlaceOnFloor("Crate Long", gProps, 61.7f, AZv(v), 90f, Anchor.Center, Anchor.Center, H);
            PlaceOnFloor("Crate Long", gProps, 64.3f, AZv(v), 90f, Anchor.Center, Anchor.Center, H);
        }

        // ---- 1階の搬出ホールの、落ちてきたがれき ----
        Rubble(new Vector3(63f, 0f, AZv(25f)), 4.5f, 26, 2.4f);
        PlaceRotated("Crate Long", 60f, AZv(24f), Tipped(30f, 70f));
        PlaceRotated("Pallet", 65.5f, AZv(27.5f), Tipped(100f, 60f));

        // ---- 4番の病室(つぶれている) ----
        Rubble(new Vector3(63f, 0f, AZv(33f)), 2.6f, 14, 2.8f);
        Slab("FallenCeiling", new Vector3(63f, 2.2f, AZv(33f)), new Vector3(5.5f, 0.4f, 5f), matConcrete, gStructure).transform.rotation = Quaternion.Euler(18f, 10f, -24f);

        // ---- 実験室と標本保管庫の境目の、落ちた天井板 ----
        // (すき間の先で立てなくならないよう、実験室がわだけに、高めに置く)
        // すき間の横に、床へ落ちて割れた天井板(通り道はふさがない)
        Slab("FallenCeiling", new Vector3(55.6f, H + 0.45f, AZv(26.8f)), new Vector3(3.6f, 0.3f, 2.6f), matConcrete, gStructure).transform.rotation = Quaternion.Euler(9f, 25f, 14f);
        Slab("FallenCeiling", new Vector3(53.2f, H + 0.25f, AZv(28.6f)), new Vector3(1.8f, 0.25f, 1.4f), matConcrete, gStructure).transform.rotation = Quaternion.Euler(-6f, 60f, 8f);
        Rubble(new Vector3(56.5f, H, AZv(21.5f)), 1.2f, 8, 1.0f);

        // ---- 休憩室の、壁の穴のまわり ----
        Rubble(new Vector3(74f, H, AZv(21.5f)), 1.2f, 7, 1.0f);
        Rubble(new Vector3(74f, H, AZv(26.5f)), 1.2f, 7, 1.0f);

        // ---- シャッターの前のがれき ----
        Rubble(new Vector3(51f, 0f, AZv(8.5f)), 1.0f, 6, 0.8f);
    }

    private static void BuildAnnexStairs()
    {
        // 1階 v10 から南へ、2階 v1.5 まで上る(x73..77)。上の踊り場 v0..1.5 は 2階の床(x66..72)につながる
        // 1階の上り口は、北がわ(v10..12)。ホールから西を回って入る
        Stairs("Annex_Stairs", 73f, 77f, AZv(10f), AZv(1.5f), 0f, H, gStructure);
        Slab("Annex_StairLanding", new Vector3(75f, H - 0.15f, AZv(0.75f)), new Vector3(6f, 0.3f, 1.5f), matMetal, gStructure);
        // 吹き抜けのまわりの手すり(2階から落ちないように)
        // 階段の上り口の横に、小さな足場を足して、2階の床から踊り場への通り道を広くする(幅 約3.3m)
        Slab("Annex_StairLedgeW", new Vector3(72.5f, H - 0.15f, AZv(2.5f)), new Vector3(1f, 0.3f, 2f), matMetal, gStructure);
        Slab("Annex_StairLedgeE", new Vector3(77.5f, H - 0.15f, AZv(2.5f)), new Vector3(1f, 0.3f, 2f), matMetal, gStructure);
        Rail(new Vector3(72.05f, H, AZv(3.6f)), new Vector3(72.05f, H, AZv(12f)));
        Rail(new Vector3(72.05f, H, AZv(3.6f)), new Vector3(72.95f, H, AZv(3.6f)));
        Rail(new Vector3(77.05f, H, AZv(3.6f)), new Vector3(77.9f, H, AZv(3.6f)));
    }

    private static void BuildAnnexProps()
    {
        float y = H;
        // 入口・消毒室
        PlaceOnFloor("Shelves Empty", gProps, 59f, AZv(46f), 270f, Anchor.Center, Anchor.Center, y);
        PlaceOnFloor("Garbage Bin", gProps, 50f, AZv(43.5f), 0f, Anchor.Center, Anchor.Center, y);
        // 実験室: 手術台、薬品棚
        PlaceOnFloor("Crate Long", gProps, 54f, AZv(31f), 0f, Anchor.Center, Anchor.Center, y);
        Row(new[] { "Shelf Variation 05", "Shelf Variation 03" }, 49.2f, AZv(34f), AZv(41f), true, 90f, y);
        PlaceRotated("Cart", 53.5f, AZv(40f), Tipped(20f, 85f), y);
        // 標本保管庫: ガラスケースの代わりに棚の列
        Row(new[] { "Shelf Variation 06", "Shelves Empty", "Shelf Variation 01" }, 54f, AZv(3f), AZv(20f), true, 0f, y);
        Row(new[] { "Shelf Variation 02", "Shelf Variation 04" }, 57.6f, AZv(2.5f), AZv(10.5f), true, 0f, y);
        // 所長室: 机、本棚
        Desk(72f, AZv(48f), y);
        Row(new[] { "Shelf Variation 01", "Shelf Variation 05" }, 77f, AZv(43.5f), AZv(53f), true, 270f, y);
        // 隠し部屋
        PlaceOnFloor("Crate Short", gProps, 76.6f, AZv(37f), 15f, Anchor.Center, Anchor.Center, y);
        // 監視室: モニター
        WallDecor("Fusebox 02", new Vector3(77.7f, y + 1.6f, AZv(30f)), 180f);
        WallDecor("Fusebox 01", new Vector3(77.7f, y + 1.6f, AZv(27f)), 180f);
        PlaceOnFloor("Crate Long", gProps, 74f, AZv(28.6f), 90f, Anchor.Center, Anchor.Center, y);
        // 休憩室: 倒れた家具
        PlaceRotated("Shelves Empty", 73f, AZv(15f), Tipped(20f, 80f), y);
        PlaceOnFloor("Pallet", gProps, 70f, AZv(20f), 0f, Anchor.Center, Anchor.Center, y);

        y = 0f;
        // 隔離病棟: 病室にベッド(パレット)
        foreach (float v in new[] { 51f, 45f, 39f }) PlaceOnFloor("Pallet", gProps, 63.5f, AZv(v), 0f, Anchor.Center, Anchor.Center, y);
        PlaceOnFloor("Cart", gProps, 52f, AZv(40f), 0f, Anchor.Center, Anchor.Center, y);
        // 焼却炉室: 炉(木箱を積む)と配電盤
        GameObject f = PlaceOnFloor("Crate Long", gProps, 73f, AZv(47f), 0f, Anchor.Center, Anchor.Center, y);
        StackOn(f, "Crate Long", 0f);
        WallDecor("Fusebox 01", new Vector3(77.7f, 1.6f, AZv(40f)), 180f);
        WallDecor("Pipes 04", new Vector3(77.7f, 0.4f, AZv(36f)), 180f);
        // 搬出ホール: コンテナ、パレット
        PlaceOnFloor("Crate Long", gProps, 55f, AZv(13.5f), 0f, Anchor.Center, Anchor.Center, y);
        PlaceOnFloor("Crate Short", gProps, 53.5f, AZv(23.5f), 0f, Anchor.Center, Anchor.Center, y);
        PlaceOnFloor("Crate Long", gProps, 73f, AZv(23.5f), 90f, Anchor.Center, Anchor.Center, y);
        PlaceRotated("Crate Long", 60f, AZv(5.5f), Tipped(-12f, 90f));
        PlaceOnFloor("Pallet Variation 06", gProps, 57f, AZv(19f), 0f, Anchor.Center, Anchor.Center, y);
        // 配管室の中(低い天井の下)
        WallDecor("Pipes 02", new Vector3(77.7f, 0.2f, AZv(15f)), 180f);
    }

    private static void BuildAnnexLights()
    {
        CeilingLight(54f, AZv(48f), CeilUnder2F, LightState.Flicker, 0f);
        CeilingLight(54f, AZv(33f), CeilUnder2F, LightState.Broken, 0f);
        CeilingLight(54f, AZv(10f), CeilUnder2F, LightState.Dead, 10f);
        CeilingLight(63f, AZv(42f), CeilUnder2F, LightState.Steady, 0f);
        CeilingLight(63f, AZv(12f), CeilUnder2F, LightState.Flicker, 0f);
        CeilingLight(72f, AZv(48f), CeilUnder2F, LightState.Steady, 0f);
        CeilingLight(72f, AZv(33f), CeilUnder2F, LightState.Flicker, 0f);
        CeilingLight(72f, AZv(18f), CeilUnder2F, LightState.Dead, -12f);
        CeilingLight(57f, AZv(42f), CeilUnder1F, LightState.Flicker, 0f);
        CeilingLight(54f, AZv(15f), CeilUnder1F, LightState.Broken, 0f);
        CeilingLight(68f, AZv(6f), CeilUnder1F, LightState.Dead, 9f);
        RedLight(new Vector3(75f, H + 2.2f, AZv(39f)));        // 隠し部屋の赤い光
        RedLight(new Vector3(49.5f, 3.5f, AZv(3f)));            // シャッター
        // 焼却炉の火
        GameObject fire = new GameObject("FurnaceGlow");
        fire.transform.SetParent(gLights, false);
        fire.transform.position = new Vector3(73f, 1.6f, AZv(44.5f));
        Light l = fire.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.45f, 0.15f); l.intensity = 2.2f; l.range = 9f; l.shadows = LightShadows.None;
        AddFlicker(fire, 0.5f, 8f, false);
        // 配管室の中の、小さな明かり
        GameObject pipe = new GameObject("PipeRoomLight");
        pipe.transform.SetParent(gLights, false);
        pipe.transform.position = new Vector3(74f, 1.0f, AZv(15f));
        Light pl = pipe.AddComponent<Light>();
        pl.type = LightType.Point; pl.color = new Color(0.6f, 0.9f, 0.7f); pl.intensity = 0.8f; pl.range = 5f; pl.shadows = LightShadows.None;
        AddFlicker(pipe, 0.6f, 18f, true);
    }

    private static void BuildAnnexBlood()
    {
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Splat_03", 55f, AZv(37f), H, 0f, 2.6f, 2.6f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Smear_01", 63f, AZv(16f), H + 0.006f, 0f, 7f, 1.6f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Splat_01", 60f, AZv(10f), 0f, 0f, 3f, 3f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Splat_02", 63f, AZv(39f), 0f, 30f, 2f, 2f);
        HorrorDecor.SpawnBloodFloor(gBlood, "Blood_Smear_01", 51f, AZv(3f), 0.006f, 80f, 5f, 1.4f);
    }

    private static void BuildAnnexItems()
    {
        if (!PlaceItemPrefab(ExitKeyPath, new Vector3(75f, H + 0.05f, AZv(37.8f)), "非常口の鍵", false))
        {
            Spot("非常口の鍵 (Tools/Exit/1 を押してから、ここに置く)", new Vector3(75f, H + 0.05f, AZv(37.8f)), new Color(0.8f, 0.3f, 1f));
        }
        PlaceBattery("BatteryAA", new Vector3(51f, H + 0.1f, AZv(31f)), "電池(小)");
        PlaceBattery("BatteryAA", new Vector3(63.5f, 0.1f, AZv(37.5f)), "電池(小) 3番の病室");
        PlaceBattery("BatteryC", new Vector3(72f, 0.1f, AZv(14f)), "電池(大) 配管室");
        Spot("メモ: 通気口の奥にかくした", new Vector3(69f, H + 0.1f, AZv(50f)), new Color(0.75f, 0.6f, 0.45f));
        Spot("メモ: 病室の番号", new Vector3(74f, H + 0.1f, AZv(28f)), new Color(0.75f, 0.6f, 0.45f));
        Spot("メモ: 所長の日記", new Vector3(68f, 0.1f, AZv(40f)), new Color(0.75f, 0.6f, 0.45f));
    }

    private static void BuildAnnexLinks()
    {
        // Cの2階から別館の2階へ: ガラスの渡り廊下 (x42..48、world z 6.47..12.47、高さ9)
        Spawn("Corridor Passthrough Windows", gStructure, new Vector3(42f, H, AZv(54f)), 90f);
        // 1階: 南の廊下から、別館のシャッターへ (足りなかった角のマスも埋める)
        // 角のマスは、キットの4方向の廊下だと横に壁が出たので、壁のない「十字路」を自分で作る
        OpenJunction(30f, AZv(0f));
        Spawn("Corridor Passthrough", gStructure, new Vector3(36f, 0f, AZv(6f)), 90f);
        Spawn("Corridor Passthrough", gStructure, new Vector3(42f, 0f, AZv(6f)), 90f);
        log.Add("つなぎ: Cの2階から渡り廊下 / 南の廊下の角を4方向の廊下で埋めて、別館の1階へ");
    }

    /// <summary>
    /// 壁のない十字路(x0..x0+6、z0..z0+6)。床・天井・四すみの柱だけ。
    /// 天井の高さは、近くの廊下の部品から測る。
    /// </summary>
    private static void OpenJunction(float x0, float z0)
    {
        GameObject g = new GameObject("Junction_Cross");
        g.transform.SetParent(gStructure, false);

        float top = 4.5f;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("Corridor Passthrough") || t.root.name == ARootName) continue;
            Bounds b;
            if (TryGetBounds(t.gameObject, out b) && b.min.y > -1f && b.min.y < 1f)
            {
                top = b.max.y;
                break;
            }
        }

        GameObject floor = Spawn("Floor Tile 01", g.transform, new Vector3(x0, 0f, z0), 0f);
        if (floor == null) Box("Floor", new Vector3(x0 + 3f, -0.1f, z0 + 3f), new Vector3(6f, 0.2f, 6f), matConcrete, g.transform);
        Box("Ceiling", new Vector3(x0 + 3f, top - 0.2f, z0 + 3f), new Vector3(6.4f, 0.4f, 6.4f), matMetal, g.transform);
        foreach (Vector2 c in new[] { new Vector2(x0, z0), new Vector2(x0 + 6f, z0), new Vector2(x0, z0 + 6f), new Vector2(x0 + 6f, z0 + 6f) })
        {
            Box("Post", new Vector3(c.x, top * 0.5f, c.y), new Vector3(0.9f, top, 0.9f), matMetal, g.transform);
        }
        GameObject l = new GameObject("JunctionLight");
        l.transform.SetParent(g.transform, false);
        l.transform.position = new Vector3(x0 + 3f, top - 0.8f, z0 + 3f);
        Light li = l.AddComponent<Light>();
        li.type = LightType.Point; li.color = new Color(0.85f, 0.9f, 1f); li.intensity = 1.0f; li.range = 8f; li.shadows = LightShadows.None;
        AddFlicker(l, 0.5f, 12f, true);
    }

    // =====================================================================
    // 壁を置く道具
    // =====================================================================

    /// <summary>
    /// x が一定の線(南北の向き)に、1マスの壁を置く。rz0 から rz0+6 まで。
    /// faceEast = true なら東側が表、false なら西側が表。
    /// isAnnex = true のとき、rz は「world z - CZ」として渡す(C() でそのまま world に戻る)。
    /// </summary>
    private static void WallZ(float x, float rz0, float y, string kitName, bool faceEast, bool inner, bool isAnnex = false)
    {
        Transform parent = gStructure;
        if (faceEast) Spawn(kitName, parent, C(x, y, rz0), 0f);
        else Spawn(kitName, parent, C(x, y, rz0 + M), 180f);
    }

    /// <summary>
    /// z が一定の線(東西の向き)に、1マスの壁を置く。x0 から x0+6 まで。
    /// faceNorth = true なら北側が表。
    /// </summary>
    private static void WallX(float x0, float rz, float y, string kitName, bool faceNorth, bool inner, bool isAnnex = false)
    {
        Transform parent = gStructure;
        if (faceNorth) Spawn(kitName, parent, C(x0 + M, y, rz), 270f);
        else Spawn(kitName, parent, C(x0, y, rz), 90f);
    }

    /// <summary>
    /// しゃがまないと通れない壁(1マス 6m)。下に、幅 width・高さ height のすき間をあける。
    /// start は壁の始まり、dir は壁の向き(+X か +Z)。gapStart は始まりから、すき間までの距離。
    /// </summary>
    private static void Crawl(string objName, Vector3 start, Vector3 dir, float gapStart, float width, float height, Material mat, bool slats)
    {
        GameObject g = new GameObject(objName);
        g.transform.SetParent(gStructure, false);
        float t = 0.4f;
        bool alongZ = Mathf.Abs(dir.z) > 0.5f;

        System.Action<float, float, float, float> block = (a, b, y0, y1) =>
        {
            if (b - a < 0.01f || y1 - y0 < 0.01f) return;
            Vector3 c = start + dir * ((a + b) * 0.5f) + Vector3.up * ((y0 + y1) * 0.5f);
            Vector3 s = alongZ ? new Vector3(t, y1 - y0, b - a) : new Vector3(b - a, y1 - y0, t);
            Box("Block", c, s, mat, g.transform);
        };
        block(0f, gapStart, 0f, H);
        block(gapStart + width, M, 0f, H);
        block(gapStart, gapStart + width, height, H);

        // しゃがみの目印: すき間の上に、黄色と黒のテープ
        Vector3 tc = start + dir * (gapStart + width * 0.5f) + Vector3.up * (height + 0.08f);
        Vector3 ts = alongZ ? new Vector3(t + 0.04f, 0.16f, width) : new Vector3(width, 0.16f, t + 0.04f);
        GameObject tape = Box("Tape", tc, ts, matShutter, g.transform);
        Object.DestroyImmediate(tape.GetComponent<Collider>());

        if (slats)
        {
            // シャッターの横じま
            for (float yy = height + 0.4f; yy < 4.6f; yy += 0.4f)
            {
                Vector3 sc = start + dir * (gapStart + width * 0.5f) + Vector3.up * yy;
                Vector3 ss = alongZ ? new Vector3(t + 0.08f, 0.06f, width) : new Vector3(width, 0.06f, t + 0.08f);
                GameObject s = Box("Slat", sc, ss, matMetal, g.transform);
                Object.DestroyImmediate(s.GetComponent<Collider>());
            }
        }
    }

    private static GameObject Box(string objName, Vector3 center, Vector3 size, Material mat, Transform parent)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = objName;
        b.transform.SetParent(parent, false);
        b.transform.position = center;
        b.transform.localScale = size;
        if (mat != null) b.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return b;
    }

    private static GameObject Slab(string objName, Vector3 center, Vector3 size, Material mat, Transform parent)
    {
        return Box(objName, center, size, mat, parent);
    }

    /// <summary>階段(段の箱を並べる)。z0 から z1 へ、y0 から y1 まで上る。</summary>
    private static void Stairs(string objName, float x0, float x1, float z0, float z1, float y0, float y1, Transform parent)
    {
        GameObject g = new GameObject(objName);
        g.transform.SetParent(parent, false);
        float rise = y1 - y0;
        int steps = Mathf.CeilToInt(rise / 0.25f);
        float run = (z1 - z0) / steps;
        float stepH = rise / steps;
        for (int i = 0; i < steps; i++)
        {
            float top = y0 + stepH * (i + 1);
            float za = z0 + run * i, zb = z0 + run * (i + 1);
            Box("Step", new Vector3((x0 + x1) * 0.5f, (y0 + top) * 0.5f, (za + zb) * 0.5f),
                new Vector3(x1 - x0, top - y0, Mathf.Abs(zb - za) + 0.01f), matMetal, g.transform);
        }
        // 両がわの手すり(ななめ)
        foreach (float x in new[] { x0, x1 })
        {
            Vector3 a = new Vector3(x, y0 + 1.0f, z0);
            Vector3 b = new Vector3(x, y1 + 1.0f, z1);
            GameObject r = Box("Handrail", (a + b) * 0.5f, new Vector3(0.06f, 0.06f, (b - a).magnitude), matMetal, g.transform);
            r.transform.rotation = Quaternion.LookRotation(b - a, Vector3.up);
            Object.DestroyImmediate(r.GetComponent<Collider>());
        }
    }

    /// <summary>手すり(腰の高さの棒 + 落ちないための見えない壁)</summary>
    private static void Rail(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.05f) return;
        Quaternion rot = Quaternion.LookRotation(d.normalized, Vector3.up);
        GameObject top = Box("Rail", (a + b) * 0.5f + Vector3.up * 1.05f, new Vector3(0.06f, 0.06f, len), matShutter, gStructure);
        top.transform.rotation = rot;
        Object.DestroyImmediate(top.GetComponent<Collider>());
        GameObject mid = Box("Rail", (a + b) * 0.5f + Vector3.up * 0.55f, new Vector3(0.04f, 0.04f, len), matMetal, gStructure);
        mid.transform.rotation = rot;
        Object.DestroyImmediate(mid.GetComponent<Collider>());
        GameObject wall = Box("RailCollider", (a + b) * 0.5f + Vector3.up * 0.6f, new Vector3(0.1f, 1.2f, len), null, gStructure);
        wall.transform.rotation = rot;
        Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
        for (float t = 0f; t <= len; t += 1.5f)
        {
            Vector3 p = a + d.normalized * t;
            GameObject post = Box("RailPost", p + Vector3.up * 0.55f, new Vector3(0.06f, 1.1f, 0.06f), matMetal, gStructure);
            Object.DestroyImmediate(post.GetComponent<Collider>());
        }
    }

    /// <summary>がれきの山</summary>
    private static void Rubble(Vector3 center, float radius, int count, float maxHeight)
    {
        GameObject g = new GameObject("Rubble");
        g.transform.SetParent(gProps, false);
        for (int i = 0; i < count; i++)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            float fall = 1f - r.magnitude / radius;
            float s = Random.Range(0.35f, 1.1f) * (0.6f + fall);
            float h = Random.Range(0.2f, maxHeight * 0.5f) * fall;
            GameObject b = Box("Chunk", center + new Vector3(r.x, h + s * 0.3f, r.y),
                new Vector3(s, s * Random.Range(0.3f, 0.7f), s * Random.Range(0.6f, 1.2f)), matConcrete, g.transform);
            b.transform.rotation = Random.rotation;
        }
    }

    // =====================================================================
    // 物を置く道具
    // =====================================================================

    private static string FloorName(int a, int b)
    {
        string[] p = { "Floor Tile 01", "Floor Tile 01", "Floor Tile 03", "Floor Tile 01", "Floor Tile 02", "Floor Tile 01", "Floor Tile 04" };
        return p[(a * 3 + b * 5) % p.Length];
    }

    private static void Row(string[] names, float x, float zStart, float zEnd, bool alongZ, float yaw, float floorY)
    {
        float z = Mathf.Min(zStart, zEnd);
        float zMax = Mathf.Max(zStart, zEnd);
        int i = 0;
        int guard = 0;
        while (z < zMax && guard++ < 30)
        {
            GameObject g = Spawn(names[i % names.Length], gProps, Vector3.zero, yaw);
            i++;
            if (g == null) break;
            Bounds b;
            if (!TryGetBounds(g, out b)) break;
            // 棚の長い辺を、列の向き(z)にそろえる(横向きのままだと、列が壁のようにつながってしまう)
            if (alongZ && b.size.x > b.size.z * 1.15f)
            {
                g.transform.rotation = Quaternion.Euler(0f, yaw + 90f, 0f);
                if (!TryGetBounds(g, out b)) break;
            }
            float len = b.size.z;
            if (z + len > zMax + 0.2f) { Object.DestroyImmediate(g); break; }
            g.transform.position += new Vector3(x - b.center.x, floorY - b.min.y, z - b.min.z);
            z += len + 0.05f;
        }
    }

    /// <summary>東西(X方向)に、物を並べる</summary>
    private static void RowX(string[] names, float z, float xStart, float xEnd, float yaw, float floorY)
    {
        float x = Mathf.Min(xStart, xEnd);
        float xMax = Mathf.Max(xStart, xEnd);
        int i = 0, guard = 0;
        while (x < xMax && guard++ < 30)
        {
            GameObject g = Spawn(names[i % names.Length], gProps, Vector3.zero, yaw);
            i++;
            if (g == null) break;
            Bounds b;
            if (!TryGetBounds(g, out b)) break;
            float len = b.size.x;
            if (x + len > xMax + 0.2f) { Object.DestroyImmediate(g); break; }
            g.transform.position += new Vector3(x - b.min.x, floorY - b.min.y, z - b.center.z);
            x += len + 0.05f;
        }
    }

    private static void Desk(float x, float z, float floorY)
    {
        GameObject d = PlaceOnFloor("Crate Long", gProps, x, z, 90f, Anchor.Center, Anchor.Center, floorY);
        if (d != null) d.name = "Desk";
    }

    private static GameObject Spawn(string kitName, Transform parent, Vector3 worldPos, float yaw)
    {
        GameObject prefab = LoadKit(kitName);
        if (prefab == null) return null;
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        g.transform.position = worldPos;
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return g;
    }

    private static GameObject LoadKit(string kitName)
    {
        GameObject cached;
        if (kitCache.TryGetValue(kitName, out cached)) return cached;
        GameObject found = null;
        foreach (string guid in AssetDatabase.FindAssets(kitName + " t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.Contains(KitKeyword)) continue;
            if (Path.GetFileNameWithoutExtension(path) != kitName) continue;
            found = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            break;
        }
        if (found == null && !missing.Contains(kitName)) missing.Add(kitName);
        kitCache[kitName] = found;
        return found;
    }

    private static GameObject PlaceOnFloor(string kitName, Transform parent, float x, float z, float yaw, Anchor ax, Anchor az, float bottomY)
    {
        GameObject g = Spawn(kitName, parent, Vector3.zero, yaw);
        if (g == null) return null;
        Bounds b;
        if (!TryGetBounds(g, out b)) return g;
        g.transform.position += new Vector3(x - Pick(b.min.x, b.center.x, b.max.x, ax), bottomY - b.min.y, z - Pick(b.min.z, b.center.z, b.max.z, az));
        return g;
    }

    private static float Pick(float a, float c, float b, Anchor k)
    {
        return k == Anchor.Min ? a : (k == Anchor.Max ? b : c);
    }

    private static Quaternion Tipped(float yaw, float roll)
    {
        return Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, roll);
    }

    private static GameObject PlaceRotated(string kitName, float x, float z, Quaternion rot, float floorY = 0f)
    {
        GameObject g = Spawn(kitName, gProps, Vector3.zero, 0f);
        if (g == null) return null;
        g.transform.rotation = rot;
        Bounds b;
        if (!TryGetBounds(g, out b)) return g;
        g.transform.position += new Vector3(x - b.center.x, floorY - b.min.y, z - b.center.z);
        return g;
    }

    private static GameObject StackOn(GameObject below, string kitName, float yaw)
    {
        if (below == null) return null;
        Bounds bb;
        if (!TryGetBounds(below, out bb)) return null;
        return PlaceOnFloor(kitName, gProps, bb.center.x, bb.center.z, yaw, Anchor.Center, Anchor.Center, bb.max.y);
    }

    private static void WallDecor(string kitName, Vector3 pos, float yaw)
    {
        Spawn(kitName, gProps, pos, yaw);
    }

    // =====================================================================
    // 電灯
    // =====================================================================

    private static void CeilingLight(float x, float z, float ceilY, LightState state, float tilt)
    {
        if (state == LightState.Broken)
        {
            GameObject bp = AssetDatabase.LoadAssetAtPath<GameObject>(BrokenLightPath);
            if (bp != null)
            {
                GameObject b = (GameObject)PrefabUtility.InstantiatePrefab(bp, gLights);
                b.transform.position = new Vector3(x, ceilY, z);
                b.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                return;
            }
            state = LightState.Flicker;
        }

        GameObject fixture = Spawn("Hanging Light", gProps, new Vector3(x, ceilY, z), 0f);
        if (state == LightState.Dead)
        {
            if (fixture != null)
            {
                fixture.name = "Hanging Light (Dead)";
                fixture.transform.rotation = Quaternion.Euler(tilt, 20f, tilt * 0.5f);
            }
            return;
        }

        float ly = ceilY - 1f;
        Bounds fb;
        if (fixture != null && TryGetBounds(fixture, out fb)) ly = fb.min.y + 0.3f;

        GameObject lo = new GameObject("RoomLight_" + state);
        lo.transform.SetParent(gLights, false);
        lo.transform.position = new Vector3(x, ly, z);
        Light l = lo.AddComponent<Light>();
        l.type = LightType.Point;
        l.shadows = LightShadows.None;
        if (state == LightState.Steady)
        {
            l.color = new Color(0.85f, 0.92f, 1f); l.intensity = 1.4f; l.range = 11f;
            AddFlicker(lo, 0.08f, 6f, false);
        }
        else
        {
            l.color = new Color(0.8f, 0.88f, 0.95f); l.intensity = 1.3f; l.range = 10f;
            AddFlicker(lo, 0.45f, 14f, true);
        }
    }

    private static void AddFlicker(GameObject lo, float noise, float speed, bool blackouts)
    {
        System.Type t = FindType("RoomLightFlicker");
        if (t == null) return;
        SerializedObject so = new SerializedObject(lo.AddComponent(t));
        SetF(so, "noiseAmount", noise);
        SetF(so, "noiseSpeed", speed);
        SerializedProperty b = so.FindProperty("blackouts");
        if (b != null) b.boolValue = blackouts;
        SerializedProperty bi = so.FindProperty("blackoutInterval");
        if (bi != null) bi.vector2Value = new Vector2(1.5f, 5f);
        SerializedProperty bd = so.FindProperty("blackoutDuration");
        if (bd != null) bd.vector2Value = new Vector2(0.05f, 0.4f);
        SetF(so, "blackoutChance", 0.85f);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetF(SerializedObject so, string n, float v)
    {
        SerializedProperty p = so.FindProperty(n);
        if (p != null) p.floatValue = v;
    }

    private static void RedLight(Vector3 pos)
    {
        GameObject g = new GameObject("EmergencyLight_Red");
        g.transform.SetParent(gLights, false);
        g.transform.position = pos;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.15f, 0.1f);
        l.intensity = 1.6f;
        l.range = 8f;
        l.shadows = LightShadows.None;
    }

    // =====================================================================
    // アイテム
    // =====================================================================

    private static bool PlaceItemPrefab(string path, Vector3 pos, string label, bool hasOwnPickup)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Spot(label, pos, new Color(1f, 0.85f, 0.2f));
            return false;
        }
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gItems);
        g.transform.position = pos;
        CopyPrompt(g);
        return true;
    }

    private static void PlaceItemPrefabByName(string prefabName, Vector3 pos, string label)
    {
        foreach (string guid in AssetDatabase.FindAssets(prefabName + " t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) != prefabName) continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gItems);
            g.transform.position = pos;
            CopyPrompt(g);
            return;
        }
        Spot(label, pos, new Color(0.3f, 0.9f, 0.4f));
    }

    // 電池の見た目の大きさ(一番長い辺, m)。Player が 1.5倍なので、少し大きめ
    private const float BatterySizeAA = 0.45f;
    private const float BatterySizeC = 0.6f;

    /// <summary>
    /// 電池を置く。シーンにすでにある、拾える電池(Tag や ItemPickup の設定ずみ)を写して使う。
    /// </summary>
    private static void PlaceBattery(string batteryName, Vector3 pos, string label)
    {
        GameObject source = FindPickupInScene(batteryName);
        if (source == null)
        {
            Spot(label + " (シーンに拾える " + batteryName + " が無かったので目印だけ)", pos, new Color(0.3f, 0.9f, 0.4f));
            return;
        }
        GameObject g = Object.Instantiate(source, gItems);
        g.name = batteryName;
        g.SetActive(true);
        FitSize(g, batteryName.Contains("C") ? BatterySizeC : BatterySizeAA);
        Bounds b;
        g.transform.position = pos;
        if (TryGetBounds(g, out b)) g.transform.position += new Vector3(0f, pos.y - b.min.y, 0f);
    }

    private static GameObject FindPickupInScene(string objName)
    {
        System.Type pt = FindType("ItemPickup");
        if (pt == null) return null;
        foreach (Object o in Object.FindObjectsByType(pt, FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Component c = (Component)o;
            if (!c.gameObject.name.StartsWith(objName)) continue;
            Transform r = c.transform.root;
            if (r.name == CRootName || r.name == ARootName) continue;
            return c.gameObject;
        }
        return null;
    }

    /// <summary>見た目の一番長い辺が size(m) になるように、大きさを変える</summary>
    public static void FitSize(GameObject g, float size)
    {
        Bounds b;
        if (!TryGetBounds(g, out b)) return;
        float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (longest < 0.0001f) return;
        g.transform.localScale *= size / longest;
    }

    [MenuItem("Tools/Item/電池を大きくする (シーンの電池を全部)", false, 50)]
    public static void EnlargeBatteries()
    {
        System.Type pt = FindType("ItemPickup");
        if (pt == null) return;
        int n = 0;
        foreach (Object o in Object.FindObjectsByType(pt, FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject g = ((Component)o).gameObject;
            if (!g.name.StartsWith("Battery")) continue;
            Undo.RecordObject(g.transform, "Battery size");
            Bounds before;
            bool had = TryGetBounds(g, out before);
            FitSize(g, g.name.StartsWith("BatteryC") ? BatterySizeC : BatterySizeAA);
            Bounds after;
            if (had && TryGetBounds(g, out after)) g.transform.position += new Vector3(0f, before.min.y - after.min.y, 0f);
            n++;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("電池", "電池の大きさをそろえました。(" + n + "個)\n電池(小) " + BatterySizeAA + "m / 電池(大) " + BatterySizeC + "m", "OK");
    }

    /// <summary>「Eキーで拾う」の表示を、シーンのほかの拾える物から写す</summary>
    private static void CopyPrompt(GameObject item)
    {
        System.Type pt = FindType("ItemPickup");
        if (pt == null) return;
        Component mine = item.GetComponentInChildren(pt, true);
        if (mine == null) return;
        SerializedObject mso = new SerializedObject(mine);
        SerializedProperty mu = mso.FindProperty("promptUI");
        if (mu == null || mu.objectReferenceValue != null) return;
        foreach (Object other in Object.FindObjectsByType(pt, FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (other == mine) continue;
            SerializedObject oso = new SerializedObject(other);
            SerializedProperty ou = oso.FindProperty("promptUI");
            if (ou == null || ou.objectReferenceValue == null) continue;
            mu.objectReferenceValue = ou.objectReferenceValue;
            SerializedProperty mt = mso.FindProperty("promptText");
            SerializedProperty ot = oso.FindProperty("promptText");
            if (mt != null && ot != null) mt.objectReferenceValue = ot.objectReferenceValue;
            mso.ApplyModifiedPropertiesWithoutUndo();
            return;
        }
    }

    private static void Spot(string label, Vector3 pos, Color color)
    {
        GameObject g = new GameObject("ItemSpot_" + label);
        g.transform.SetParent(gItems, false);
        g.transform.position = pos;
        System.Type t = FindType("ItemSpotMarker");
        if (t == null) return;
        Component c = g.AddComponent(t);
        SerializedObject so = new SerializedObject(c);
        so.FindProperty("label").stringValue = label;
        so.FindProperty("color").colorValue = color;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // =====================================================================
    // そのほかの道具
    // =====================================================================

    private static void MakeGroups(Transform root)
    {
        gStructure = Group(root, "Structure");
        gDoors = Group(root, "Doors");
        gProps = Group(root, "Props");
        gLights = Group(root, "Lights");
        gBlood = Group(root, "Blood");
        gItems = Group(root, "Items");
    }

    private static Transform Group(Transform parent, string n)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(parent, false);
        return g.transform;
    }

    private static void Finish(GameObject root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
        StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
                                  | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
        foreach (Transform g in new[] { gStructure, gProps, gBlood })
        {
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        }
    }

    private static void MakeMaterials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Material")) AssetDatabase.CreateFolder("Assets", "Material");
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Material", "CAnnex");
        matConcrete = KitMaterial("Wall Plain") ?? Mat("Concrete", new Color(0.45f, 0.45f, 0.44f), 0.1f, 0.15f);
        matMetal = KitMaterial("Catwalk Long") ?? Mat("Metal", new Color(0.35f, 0.37f, 0.4f), 0.7f, 0.45f);
        matShutter = Mat("Hazard_Orange", new Color(0.85f, 0.45f, 0.1f), 0.3f, 0.35f);
        matRubble = Mat("Rubble", new Color(0.36f, 0.35f, 0.33f), 0f, 0.1f);
    }

    private static Material KitMaterial(string kitName)
    {
        GameObject p = LoadKit(kitName);
        if (p == null) return null;
        Renderer r = p.GetComponentInChildren<Renderer>();
        return r != null ? r.sharedMaterial : null;
    }

    private static Material Mat(string n, Color c, float metal, float smooth)
    {
        string path = MatFolder + "/" + n + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(sh != null ? sh : Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static bool TryGetBounds(GameObject target, out Bounds result)
    {
        result = new Bounds(target.transform.position, Vector3.zero);
        bool has = false;
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (!has) { result = r.bounds; has = true; } else result.Encapsulate(r.bounds);
        }
        return has;
    }

    private static GameObject FindRoot(string n)
    {
        foreach (GameObject g in EditorSceneManager.GetActiveScene().GetRootGameObjects()) if (g.name == n) return g;
        return null;
    }

    private static System.Type FindType(string n)
    {
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            System.Type t = asm.GetType(n);
            if (t != null) return t;
        }
        return null;
    }
}

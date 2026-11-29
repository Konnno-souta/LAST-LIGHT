using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 本館(C_Building_v2)と別館(Annex_Lab)に、アセットストアの小物を置くツール。
///  Tools/Props/1. 入れたアセットを調べる       … プレハブを種類ごと(机、椅子、棚、ベッド、医療、木箱、ドラム缶、機械、卓上の小物、がらくた)に分ける
///  Tools/Props/2. ピンクのマテリアルを URP に直す … 古いアセット(Standard シェーダー)を URP 用にする
///  Tools/Props/3. 本館と別館に小物を置く        … 部屋ごとのテーマに合わせて置く
///  Tools/Props/4. 置いた小物を消す
///
/// 置き方のきまり
///  ・大きな家具は壁にそわせる。木箱や椅子は、壁から 2.2m 以内に置く(部屋の真ん中は通り道として空ける)
///  ・ドアや通路の口のまわり 2.6m、アイテムの置き場所、カードキー、ドア、しゃがみの穴、階段、巡回ルートのまわりには置かない
///  ・ほかの物や壁と重なる所には置かない
///  ・机の上には、モニターや書類などの小物をのせる。机の前には椅子を置くことがある
/// </summary>
public static class PropDresser
{
    private const string LibraryPath = "Assets/Settings/PropLibrary.asset";
    private const string GroupName = "Props_Extra";

    private const float CZ = -5.53f;   // 本館: rz = world z + 5.53
    private const float AZ = -41.53f;  // 別館: v = world z + 41.53
    private const float H = 9f;        // 1階分の高さ

    private static readonly string[] Categories = { "Desk", "Chair", "Shelf", "Bed", "Medical", "Crate", "Barrel", "Machine", "Small", "Clutter" };

    // ---------------------------------------------------------------------
    // 名前で種類を決める(上から順に調べる)
    // ---------------------------------------------------------------------
    private static readonly string[] Exclude =
    {
        "wall", "floor", "ceiling", "roof", "door", "window", "stair", "corridor", "module", "tile", "column", "pillar",
        "beam", "character", "player", "camera", "light", "lamp", "fx", "particle", "effect", "sky", "terrain", "ground",
        "collider", "preview", "gun", "rifle", "pistol", "weapon", "vehicle", "car_", "ship", "robot", "construction",
        "decal", "plane", "quad", "cube", "sphere", "env_", "scene", "lod1", "lod2", "lod3", "fence", "railing"
    };

    private static readonly KeyValuePair<string, string[]>[] Keywords =
    {
        new KeyValuePair<string, string[]>("Bed", new[] { "bed", "stretcher", "gurney", "mattress", "cot" }),
        new KeyValuePair<string, string[]>("Medical", new[] { "wheelchair", "iv_", "ivstand", "drip", "surgery", "surgical", "operating", "medical", "med_", "medic", "hospital", "xray", "defib", "scale", "cart_med", "trolley" }),
        new KeyValuePair<string, string[]>("Small", new[] { "monitor", "screen", "keyboard", "mouse", "laptop", "phone", "book", "paper", "document", "file", "folder", "clipboard", "bottle", "jar", "vial", "flask", "beaker", "tube", "syringe", "cup", "mug", "radio", "tablet", "note", "photo", "pill", "microscope" }),
        new KeyValuePair<string, string[]>("Desk", new[] { "desk", "table", "counter", "workbench", "work_bench" }),
        new KeyValuePair<string, string[]>("Chair", new[] { "chair", "stool", "seat", "sofa", "couch", "bench", "armchair" }),
        new KeyValuePair<string, string[]>("Shelf", new[] { "shelf", "shelves", "rack", "bookcase", "cabinet", "locker", "wardrobe", "drawer", "closet", "cupboard" }),
        new KeyValuePair<string, string[]>("Machine", new[] { "generator", "server", "terminal", "console", "computer", "machine", "fuse", "transformer", "pump", "engine", "reactor", "panel", "device", "power", "electric", "vending", "fridge", "freezer" }),
        new KeyValuePair<string, string[]>("Barrel", new[] { "barrel", "drum", "canister", "keg", "tank", "cylinder", "gas" }),
        new KeyValuePair<string, string[]>("Crate", new[] { "crate", "box", "container", "case", "chest", "cargo", "pallet" }),
        new KeyValuePair<string, string[]>("Clutter", new[] { "trash", "garbage", "bin", "debris", "junk", "bucket", "cone", "tire", "tyre", "cardboard", "bag", "sack", "pipe", "plank", "wood", "brick", "rubble", "cable", "wire", "mop", "broom", "tool", "prop" })
    };

    // ---------------------------------------------------------------------
    // テーマ(部屋の種類)ごとの、置く物の割合
    // ---------------------------------------------------------------------
    private static readonly Dictionary<string, KeyValuePair<string, float>[]> Themes = new Dictionary<string, KeyValuePair<string, float>[]>
    {
        { "office",      W("Desk", 3, "Shelf", 2, "Chair", 1, "Clutter", 2, "Machine", 1, "Crate", 1) },
        { "security",    W("Machine", 3, "Desk", 2, "Chair", 1, "Shelf", 1, "Clutter", 1) },
        { "control",     W("Machine", 4, "Desk", 2, "Chair", 1, "Clutter", 1, "Crate", 1) },
        { "lobby",       W("Chair", 3, "Desk", 1, "Clutter", 3, "Shelf", 1, "Crate", 1) },
        { "storage",     W("Crate", 4, "Barrel", 3, "Shelf", 1, "Clutter", 3) },
        { "industrial",  W("Machine", 3, "Barrel", 3, "Crate", 2, "Clutter", 3) },
        { "locker",      W("Shelf", 4, "Chair", 1, "Clutter", 2, "Crate", 1) },
        { "debris",      W("Clutter", 4, "Crate", 1, "Barrel", 1) },
        { "medical",     W("Medical", 4, "Shelf", 2, "Bed", 1, "Desk", 1, "Clutter", 1) },
        { "lab",         W("Medical", 3, "Desk", 3, "Shelf", 2, "Machine", 2, "Clutter", 1) },
        { "lab_storage", W("Shelf", 3, "Crate", 2, "Medical", 1, "Desk", 1, "Clutter", 1) },
        { "ward",        W("Bed", 3, "Medical", 2, "Chair", 1, "Clutter", 1) },
        { "ward_hall",   W("Medical", 3, "Chair", 2, "Clutter", 3, "Bed", 1) },
        { "breakroom",   W("Chair", 3, "Desk", 2, "Clutter", 3, "Machine", 1) },
    };

    private static KeyValuePair<string, float>[] W(params object[] a)
    {
        List<KeyValuePair<string, float>> l = new List<KeyValuePair<string, float>>();
        for (int i = 0; i + 1 < a.Length; i += 2) l.Add(new KeyValuePair<string, float>((string)a[i], System.Convert.ToSingle(a[i + 1])));
        return l.ToArray();
    }

    // 壁にそわせる種類
    private static readonly HashSet<string> WallHuggers = new HashSet<string> { "Desk", "Shelf", "Bed", "Machine" };
    // 当たり判定を付ける種類
    private static readonly HashSet<string> Solid = new HashSet<string> { "Desk", "Shelf", "Bed", "Machine", "Medical", "Crate", "Barrel", "Chair" };

    // ---------------------------------------------------------------------
    // 部屋
    // ---------------------------------------------------------------------
    private class Zone
    {
        public string name;
        public string root;     // C_Building_v2 / Annex_Lab
        public float x0, x1, z0, z1;
        public float levelY;
        public string theme;
        public float density;
    }

    private static List<Zone> Zones()
    {
        List<Zone> z = new List<Zone>();
        // 本館(x と rz)
        z.Add(CZone("A_エントランス", 0, 18, 0, 12, 0, "lobby", 0.8f));
        z.Add(CZone("B_倉庫", 0, 18, 12, 30, 0, "storage", 0.3f));
        z.Add(CZone("C_吹き抜け", 18, 30, 0, 30, 0, "debris", 0.3f));
        z.Add(CZone("D_発電機室", 30, 42, 0, 12, 0, "industrial", 0.8f));
        z.Add(CZone("E_ロッカー室", 30, 42, 12, 30, 0, "locker", 0.6f));
        z.Add(CZone("F_資料室", 0, 18, 0, 18, 1, "office", 0.8f));
        z.Add(CZone("G_警備室", 0, 18, 18, 30, 1, "security", 0.9f));
        z.Add(CZone("H_小部屋", 30, 42, 0, 6, 1, "office", 0.6f));
        z.Add(CZone("I_制御室", 30, 42, 6, 30, 1, "control", 0.8f));
        // 別館(x と v)
        z.Add(AZone("入口・消毒室", 48, 60, 42, 54, 1, "medical", 0.7f));
        z.Add(AZone("実験室", 48, 60, 24, 42, 1, "lab", 0.9f));
        z.Add(AZone("標本保管庫", 48, 60, 0, 24, 1, "lab_storage", 0.5f));
        z.Add(AZone("所長室", 66, 78, 42, 54, 1, "office", 0.8f));
        z.Add(AZone("監視室", 66, 78, 24, 36, 1, "security", 0.8f));
        z.Add(AZone("休憩室", 66, 78, 12, 24, 1, "breakroom", 0.8f));
        z.Add(AZone("病室1", 60, 66, 36, 42, 0, "ward", 0.6f));
        z.Add(AZone("病室2", 60, 66, 42, 48, 0, "ward", 0.6f));
        z.Add(AZone("病室3", 60, 66, 48, 54, 0, "ward", 0.6f));
        z.Add(AZone("病棟の廊下", 48, 60, 30, 54, 0, "ward_hall", 0.6f));
        z.Add(AZone("焼却炉室", 66, 78, 30, 54, 0, "industrial", 0.6f));
        z.Add(AZone("搬出ホール", 48, 66, 0, 30, 0, "storage", 0.5f));
        z.Add(AZone("搬出ホール東", 66, 78, 18, 30, 0, "storage", 0.4f));
        return z;
    }

    private static Zone CZone(string n, float x0, float x1, float rz0, float rz1, int lv, string theme, float d)
    {
        return new Zone { name = n, root = "C_Building_v2", x0 = x0, x1 = x1, z0 = rz0 + CZ, z1 = rz1 + CZ, levelY = lv * H, theme = theme, density = d };
    }

    private static Zone AZone(string n, float x0, float x1, float v0, float v1, int lv, string theme, float d)
    {
        return new Zone { name = n, root = "Annex_Lab", x0 = x0, x1 = x1, z0 = v0 + AZ, z1 = v1 + AZ, levelY = lv * H, theme = theme, density = d };
    }

    // =====================================================================
    // 1. 入れたアセットを調べる
    // =====================================================================
    [MenuItem("Tools/Props/1. 入れたアセットを調べる", false, 1)]
    public static void Scan()
    {
        PropLibrary lib = LoadOrCreateLibrary();
        Dictionary<string, List<GameObject>> found = new Dictionary<string, List<GameObject>>();
        foreach (string c in Categories) found[c] = new List<GameObject>();

        int checkedCount = 0;
        int pink = 0;
        List<string> packs = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (lib.ignorePaths.Any(p => !string.IsNullOrEmpty(p) && path.Contains(p))) continue;
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) continue;
            checkedCount++;

            string cat = Classify(go, path);
            if (cat == null) continue;

            Bounds b;
            if (!PrefabBounds(go, out b)) continue;
            float s = lib.worldScale;
            Vector3 size = b.size * s;
            float maxDim = Mathf.Max(size.x, size.y, size.z);
            if (maxDim < 0.08f || maxDim > 5.5f || size.y > 6f) continue;
            if (cat == "Small" && maxDim > 0.9f) cat = maxDim > 1.4f ? "Machine" : "Clutter";
            if (cat == "Clutter" && maxDim > 3f) continue;

            found[cat].Add(go);
            string top = path.Split('/').Length > 2 ? path.Split('/')[1] : path;
            if (!packs.Contains(top)) packs.Add(top);
            if (HasPink(go)) pink++;
        }

        foreach (string c in Categories)
        {
            PropLibrary.Entry e = lib.GetOrAdd(c);
            e.prefabs = found[c];
        }
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        Selection.activeObject = lib;

        string msg = "プレハブを " + checkedCount + " 個しらべました。\n\n";
        foreach (string c in Categories) msg += "・" + Jp(c) + ": " + found[c].Count + " 個\n";
        msg += "\nフォルダ: " + string.Join(", ", packs) + "\n";
        if (pink > 0) msg += "\nピンクになりそうなプレハブが " + pink + " 個あります。\nTools/Props/2 で URP 用に直してください。\n";
        msg += "\nいらない物は、PropLibrary(今選んでいる物)の\nリストから消してください。";
        EditorUtility.DisplayDialog("小物", msg, "OK");
    }

    private static string Classify(GameObject go, string path)
    {
        string n = (System.IO.Path.GetFileNameWithoutExtension(path) + " ").ToLower().Replace(" ", "_").Replace("-", "_");
        foreach (string x in Exclude) if (n.Contains(x)) return null;
        if (go.GetComponentInChildren<Camera>(true) != null) return null;
        if (go.GetComponentInChildren<Renderer>(true) == null) return null;
        foreach (KeyValuePair<string, string[]> kv in Keywords)
        {
            foreach (string k in kv.Value) if (n.Contains(k)) return kv.Key;
        }
        return null;
    }

    private static string Jp(string c)
    {
        switch (c)
        {
            case "Desk": return "机・台";
            case "Chair": return "椅子・ベンチ";
            case "Shelf": return "棚・ロッカー";
            case "Bed": return "ベッド";
            case "Medical": return "医療の道具";
            case "Crate": return "木箱・コンテナ";
            case "Barrel": return "ドラム缶・タンク";
            case "Machine": return "機械・端末";
            case "Small": return "卓上の小物";
            default: return "がらくた";
        }
    }

    // =====================================================================
    // 2. ピンクのマテリアルを直す
    // =====================================================================
    [MenuItem("Tools/Props/2. ピンクのマテリアルを URP に直す", false, 2)]
    public static void FixPink()
    {
        PropLibrary lib = LoadOrCreateLibrary();
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) { EditorUtility.DisplayDialog("小物", "URP の Lit シェーダーが見つかりません。", "OK"); return; }

        HashSet<Material> mats = new HashSet<Material>();
        foreach (PropLibrary.Entry e in lib.entries)
        {
            foreach (GameObject go in e.prefabs)
            {
                if (go == null) continue;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials) if (m != null) mats.Add(m);
            }
        }

        int fixedCount = 0;
        foreach (Material m in mats)
        {
            if (!NeedsFix(m)) continue;
            string path = AssetDatabase.GetAssetPath(m);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".mat")) continue;   // FBX の中のマテリアルは直せない

            Texture main = Tex(m, "_MainTex"), bump = Tex(m, "_BumpMap"), metal = Tex(m, "_MetallicGlossMap"),
                    occ = Tex(m, "_OcclusionMap"), emit = Tex(m, "_EmissionMap");
            Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            Color emitCol = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.4f;
            float mode = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : 0f;
            float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
            Vector2 tiling = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 offset = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;

            Undo.RecordObject(m, "Fix pink");
            m.shader = lit;
            if (main != null) { m.SetTexture("_BaseMap", main); m.SetTextureScale("_BaseMap", tiling); m.SetTextureOffset("_BaseMap", offset); }
            m.SetColor("_BaseColor", col);
            if (bump != null) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
            if (metal != null) { m.SetTexture("_MetallicGlossMap", metal); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", gloss);
            if (occ != null) { m.SetTexture("_OcclusionMap", occ); m.EnableKeyword("_OCCLUSIONMAP"); }
            if (emit != null || emitCol.maxColorComponent > 0.01f)
            {
                if (emit != null) m.SetTexture("_EmissionMap", emit);
                m.SetColor("_EmissionColor", emitCol);
                m.EnableKeyword("_EMISSION");
            }
            if (mode == 1f)   // Cutout
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", cutoff);
                m.EnableKeyword("_ALPHATEST_ON");
            }
            EditorUtility.SetDirty(m);
            fixedCount++;
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("小物",
            "マテリアルを " + fixedCount + " 個、URP 用に直しました。\n\n" +
            "まだピンクの物があれば、Window > Rendering > Render Pipeline Converter の\n" +
            "「Built-in to URP」→「Material Upgrade」も試してください。", "OK");
    }

    private static Texture Tex(Material m, string p) { return m.HasProperty(p) ? m.GetTexture(p) : null; }

    private static bool NeedsFix(Material m)
    {
        if (m == null || m.shader == null) return true;
        string s = m.shader.name;
        if (s == "Hidden/InternalErrorShader") return true;
        if (s.StartsWith("Standard") || s.StartsWith("Legacy Shaders") || s.StartsWith("Mobile/") || s.StartsWith("Autodesk")) return true;
        return !m.shader.isSupported;
    }

    private static bool HasPink(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            foreach (Material m in r.sharedMaterials) if (m != null && NeedsFix(m)) return true;
        return false;
    }

    // =====================================================================
    // 3. 置く
    // =====================================================================
    private class Cached
    {
        public Bounds upright;   // プレハブそのままの向き・大きさ、位置 0 の時の見た目の箱
        public Bounds local;     // 回転なし・大きさ 1 の時の箱(当たり判定用)
        public Quaternion rot;
        public Vector3 scale;
        public bool hasCollider;
    }

    private static readonly Dictionary<GameObject, Cached> cache = new Dictionary<GameObject, Cached>();
    private static List<Bounds> placed;
    private static List<Bounds> keepOut;
    private static System.Random rng;
    private static PropLibrary lib;

    [MenuItem("Tools/Props/3. 本館と別館に小物を置く", false, 20)]
    public static void Dress()
    {
        if (EditorApplication.isPlaying) return;
        lib = LoadOrCreateLibrary();
        if (lib.entries.Sum(e => e.prefabs.Count(p => p != null)) == 0)
        {
            EditorUtility.DisplayDialog("小物", "小物がまだありません。\nアセットを入れてから、Tools/Props/1 を押してください。", "OK");
            return;
        }

        RemoveOld();
        cache.Clear();
        rng = new System.Random(lib.seed);
        placed = new List<Bounds>();
        Physics.SyncTransforms();
        keepOut = CollectKeepOut();

        int total = 0;
        List<string> report = new List<string>();
        foreach (Zone z in Zones())
        {
            GameObject rootGo = GameObject.Find(z.root);
            if (rootGo == null) continue;
            Transform group = rootGo.transform.Find(GroupName);
            if (group == null)
            {
                group = new GameObject(GroupName).transform;
                group.SetParent(rootGo.transform, false);
                Undo.RegisterCreatedObjectUndo(group.gameObject, "Props");
            }
            Transform zg = new GameObject(z.name).transform;
            zg.SetParent(group, false);
            Undo.RegisterCreatedObjectUndo(zg.gameObject, "Props");

            int n = DressZone(z, zg);
            total += n;
            report.Add(z.name + ": " + n);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[小物] 置いた数\n" + string.Join("\n", report));
        EditorUtility.DisplayDialog("小物",
            "小物を " + total + " 個置きました。(部屋ごとの数は Console)\n\n" +
            "このあと:\n" +
            "1. NavMesh を Bake\n" +
            "2. Tools/Enemy/巡回ルートを作り直す\n" +
            "3. シーンを保存\n\n" +
            "並びを変えたい時は、PropLibrary の Seed を変えて、もう一度押してください。", "OK");
    }

    [MenuItem("Tools/Props/4. 置いた小物を消す", false, 21)]
    public static void Clear()
    {
        int n = RemoveOld();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("小物", n > 0 ? "置いた小物を消しました。" : "消す物はありませんでした。", "OK");
    }

    private static int RemoveOld()
    {
        int n = 0;
        foreach (string r in new[] { "C_Building_v2", "Annex_Lab" })
        {
            GameObject rootGo = GameObject.Find(r);
            if (rootGo == null) continue;
            Transform g = rootGo.transform.Find(GroupName);
            if (g != null) { Undo.DestroyObjectImmediate(g.gameObject); n++; }
        }
        return n;
    }

    private static int DressZone(Zone z, Transform parent)
    {
        float floorY;
        if (!FindFloor(z, out floorY)) { Debug.LogWarning("[小物] 床が見つかりません: " + z.name); return 0; }

        // ドアや通路の口をさがして、そのまわりには置かない
        List<Bounds> zoneKeep = new List<Bounds>(keepOut);
        foreach (Vector3 p in FindOpenings(z, floorY))
            zoneKeep.Add(new Bounds(p + Vector3.up * 1.5f, new Vector3(5.2f, 3f, 5.2f)));

        float area = (z.x1 - z.x0) * (z.z1 - z.z0);
        int count = Mathf.RoundToInt(Mathf.Clamp(area / 14f, 2f, 14f) * z.density * lib.amount);
        KeyValuePair<string, float>[] weights;
        if (!Themes.TryGetValue(z.theme, out weights)) return 0;

        int done = 0;
        for (int i = 0; i < count; i++)
        {
            string cat = PickCategory(weights);
            if (cat == null) continue;
            GameObject prefab = PickPrefab(cat);
            if (prefab == null) continue;

            GameObject inst = TryPlace(z, floorY, prefab, cat, parent, zoneKeep);
            if (inst == null) continue;
            done++;

            if (cat == "Desk")
            {
                done += DecorateDesk(inst, parent);
                if (Rand() < 0.6f) done += ChairForDesk(z, floorY, inst, parent, zoneKeep) ? 1 : 0;
            }
        }
        return done;
    }

    // ---------------------------------------------------------------------
    // 1つ置く
    // ---------------------------------------------------------------------
    private static GameObject TryPlace(Zone z, float floorY, GameObject prefab, string cat, Transform parent, List<Bounds> zoneKeep)
    {
        Cached c = GetCached(prefab);
        if (c == null) return null;
        float s = lib.worldScale;
        bool hug = WallHuggers.Contains(cat) || (cat == "Medical" && Rand() < 0.5f);

        for (int attempt = 0; attempt < 40; attempt++)
        {
            int side = rng.Next(4);   // 0:南(z0) 1:北(z1) 2:西(x0) 3:東(x1)
            Vector3 inward, along, edge;
            float len;
            SideInfo(z, side, out edge, out inward, out along, out len);

            // 向き: 壁にそう物は、長い方を壁と平行にして、前(+Z)を部屋の内側へ
            float yaw;
            if (hug)
            {
                yaw = Quaternion.LookRotation(inward).eulerAngles.y;
                Vector3 sz = c.upright.size;
                if (sz.z > sz.x * 1.3f) yaw += 90f;
                yaw += (float)(rng.NextDouble() * 6.0 - 3.0);
            }
            else
            {
                yaw = (float)(rng.NextDouble() * 360.0);
            }
            Quaternion yr = Quaternion.Euler(0f, yaw, 0f);
            Bounds wb = RotatedBounds(c.upright, yr, s);   // 位置 0 の時の、世界の箱
            float halfAlong = Mathf.Abs(Vector3.Dot(wb.extents, Abs(along)));
            float halfDepth = Mathf.Abs(Vector3.Dot(wb.extents, Abs(inward)));
            if (halfAlong * 2f + 0.6f > len) continue;

            // 壁のどこに置くか(木箱などは、4割くらいの確率で、すみっこに)
            float t;
            if (!hug && Rand() < 0.4f) t = Rand() < 0.5f ? halfAlong + 0.3f : len - halfAlong - 0.3f;
            else t = Mathf.Lerp(halfAlong + 0.3f, len - halfAlong - 0.3f, Rand());
            Vector3 basePt = edge + along * t;

            // 壁の面をさがす(当たらなければ、そこは入口なので、やめる)
            Vector3 probe = new Vector3(basePt.x, floorY + 1.2f, basePt.z) + inward * 3f;
            RaycastHit hit;
            if (!Physics.Raycast(probe, -inward, out hit, 3.8f, ~0, QueryTriggerInteraction.Ignore)) continue;
            float wallDist = hit.distance;
            // 置く物の両はしでも、壁があるか
            bool ok = true;
            foreach (float k in new[] { -0.85f, 0.85f })
            {
                RaycastHit h2;
                if (!Physics.Raycast(probe + along * halfAlong * k, -inward, out h2, wallDist + 0.6f, ~0, QueryTriggerInteraction.Ignore)) { ok = false; break; }
            }
            if (!ok) continue;

            float gap = hug ? 0.06f : Mathf.Lerp(0.15f, 2.2f, Rand());
            Vector3 center = hit.point + inward * (halfDepth + gap);
            Vector3 pivot = new Vector3(center.x - wb.center.x, floorY - wb.min.y + 0.01f, center.z - wb.center.z);
            Bounds placedBox = new Bounds(pivot + wb.center, wb.size);

            if (!InsideZone(z, placedBox, 0.15f)) continue;
            if (Hits(placedBox, zoneKeep)) continue;
            if (Hits(placedBox, placed, 0.12f)) continue;
            Vector3 half = Vector3.Max(placedBox.extents * 0.92f - new Vector3(0f, 0.06f, 0f), Vector3.one * 0.02f);
            if (Physics.CheckBox(placedBox.center + Vector3.up * 0.06f, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;

            return Spawn(prefab, c, pivot, yr, cat, parent, placedBox);
        }
        return null;
    }

    private static GameObject Spawn(GameObject prefab, Cached c, Vector3 pivot, Quaternion yr, string cat, Transform parent, Bounds box)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(inst, "Props");
        inst.transform.SetParent(parent, true);
        inst.transform.position = pivot;
        inst.transform.rotation = yr * c.rot;
        inst.transform.localScale = c.scale * lib.worldScale;

        // 飾りなので、ライトは消しておく(重くならないように)
        foreach (Light l in inst.GetComponentsInChildren<Light>(true)) l.enabled = false;

        if (lib.addColliders && Solid.Contains(cat) && !c.hasCollider)
        {
            BoxCollider bc = inst.AddComponent<BoxCollider>();
            bc.center = c.local.center;
            bc.size = c.local.size;
        }

        placed.Add(box);
        Physics.SyncTransforms();
        return inst;
    }

    /// <summary>机の上に、モニターや書類などをのせる</summary>
    private static int DecorateDesk(GameObject desk, Transform parent)
    {
        List<GameObject> smalls = lib.Get("Small");
        if (smalls == null || smalls.Count == 0) return 0;
        Bounds top;
        if (!WorldBounds(desk, out top)) return 0;
        if (top.size.x < 0.6f || top.size.z < 0.4f) return 0;

        int n = 1 + rng.Next(3);
        int done = 0;
        List<Bounds> onTop = new List<Bounds>();
        for (int i = 0; i < n; i++)
        {
            GameObject p = smalls[rng.Next(smalls.Count)];
            if (p == null) continue;
            Cached c = GetCached(p);
            if (c == null) continue;
            for (int a = 0; a < 10; a++)
            {
                Quaternion yr = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                Bounds wb = RotatedBounds(c.upright, yr, lib.worldScale);
                float mx = top.extents.x - wb.extents.x - 0.12f, mz = top.extents.z - wb.extents.z - 0.12f;
                if (mx <= 0f || mz <= 0f) break;
                Vector3 center = new Vector3(top.center.x + Mathf.Lerp(-mx, mx, Rand()), 0f, top.center.z + Mathf.Lerp(-mz, mz, Rand()));
                Vector3 pivot = new Vector3(center.x - wb.center.x, top.max.y - wb.min.y + 0.005f, center.z - wb.center.z);
                Bounds box = new Bounds(pivot + wb.center, wb.size);
                if (Hits(box, onTop, 0.03f)) continue;
                onTop.Add(box);
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(p, parent.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(inst, "Props");
                inst.transform.SetParent(parent, true);
                inst.transform.position = pivot;
                inst.transform.rotation = yr * c.rot;
                inst.transform.localScale = c.scale * lib.worldScale;
                foreach (Light l in inst.GetComponentsInChildren<Light>(true)) l.enabled = false;
                done++;
                break;
            }
        }
        return done;
    }

    /// <summary>机の前に、机の方を向いた椅子を置く</summary>
    private static bool ChairForDesk(Zone z, float floorY, GameObject desk, Transform parent, List<Bounds> zoneKeep)
    {
        List<GameObject> chairs = lib.Get("Chair");
        if (chairs == null || chairs.Count == 0) return false;
        GameObject p = chairs[rng.Next(chairs.Count)];
        if (p == null) return false;
        Cached c = GetCached(p);
        Bounds db;
        if (c == null || !WorldBounds(desk, out db)) return false;

        // 机の前 = 部屋の真ん中の方
        Vector3 roomCenter = new Vector3((z.x0 + z.x1) * 0.5f, floorY, (z.z0 + z.z1) * 0.5f);
        Vector3 toCenter = roomCenter - db.center; toCenter.y = 0f;
        Vector3 dir = Mathf.Abs(toCenter.x) > Mathf.Abs(toCenter.z) ? new Vector3(Mathf.Sign(toCenter.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(toCenter.z));
        Quaternion yr = Quaternion.LookRotation(-dir) * Quaternion.Euler(0f, (float)(rng.NextDouble() * 30.0 - 15.0), 0f);
        Bounds wb = RotatedBounds(c.upright, yr, lib.worldScale);
        float deskHalf = Mathf.Abs(Vector3.Dot(db.extents, Abs(dir)));
        float chairHalf = Mathf.Abs(Vector3.Dot(wb.extents, Abs(dir)));
        Vector3 center = db.center + dir * (deskHalf + chairHalf * 0.6f);
        Vector3 pivot = new Vector3(center.x - wb.center.x, floorY - wb.min.y + 0.01f, center.z - wb.center.z);
        Bounds box = new Bounds(pivot + wb.center, wb.size);
        if (!InsideZone(z, box, 0.15f) || Hits(box, zoneKeep)) return false;
        Bounds deskBox = db; deskBox.Expand(-0.1f);
        List<Bounds> others = placed.Where(b => !b.Intersects(deskBox)).ToList();
        if (Hits(box, others, 0.05f)) return false;
        Spawn(p, c, pivot, yr, "Chair", parent, box);
        return true;
    }

    // ---------------------------------------------------------------------
    // 道具
    // ---------------------------------------------------------------------
    private static Cached GetCached(GameObject prefab)
    {
        Cached c;
        if (cache.TryGetValue(prefab, out c)) return c;

        GameObject tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (tmp == null) return null;
        c = new Cached { rot = tmp.transform.rotation, scale = tmp.transform.localScale };
        tmp.transform.position = Vector3.zero;
        Bounds b;
        if (!WorldBounds(tmp, out b)) { Object.DestroyImmediate(tmp); cache[prefab] = null; return null; }
        c.upright = b;
        tmp.transform.rotation = Quaternion.identity;
        tmp.transform.localScale = Vector3.one;
        WorldBounds(tmp, out c.local);
        c.hasCollider = tmp.GetComponentInChildren<Collider>(true) != null;
        Object.DestroyImmediate(tmp);
        cache[prefab] = c;
        return c;
    }

    private static bool PrefabBounds(GameObject prefab, out Bounds b)
    {
        Cached c = GetCached(prefab);
        b = c != null ? c.upright : new Bounds();
        return c != null;
    }

    private static bool WorldBounds(GameObject go, out Bounds b)
    {
        b = new Bounds();
        bool has = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        return has;
    }

    private static Bounds RotatedBounds(Bounds b, Quaternion r, float s)
    {
        Vector3 c = b.center * s, e = b.extents * s;
        Bounds o = new Bounds(r * c, Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            o.Encapsulate(r * corner);
        }
        return o;
    }

    private static Vector3 Abs(Vector3 v) { return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }

    private static void SideInfo(Zone z, int side, out Vector3 edge, out Vector3 inward, out Vector3 along, out float len)
    {
        switch (side)
        {
            case 0: edge = new Vector3(z.x0, 0, z.z0); inward = Vector3.forward; along = Vector3.right; len = z.x1 - z.x0; break;
            case 1: edge = new Vector3(z.x0, 0, z.z1); inward = Vector3.back; along = Vector3.right; len = z.x1 - z.x0; break;
            case 2: edge = new Vector3(z.x0, 0, z.z0); inward = Vector3.right; along = Vector3.forward; len = z.z1 - z.z0; break;
            default: edge = new Vector3(z.x1, 0, z.z0); inward = Vector3.left; along = Vector3.forward; len = z.z1 - z.z0; break;
        }
    }

    private static bool InsideZone(Zone z, Bounds b, float margin)
    {
        return b.min.x >= z.x0 + margin && b.max.x <= z.x1 - margin && b.min.z >= z.z0 + margin && b.max.z <= z.z1 - margin;
    }

    private static bool Hits(Bounds b, List<Bounds> list, float pad = 0f)
    {
        Bounds e = b;
        e.Expand(pad * 2f);
        foreach (Bounds o in list) if (e.Intersects(o)) return true;
        return false;
    }

    private static bool FindFloor(Zone z, out float y)
    {
        y = z.levelY;
        for (int i = 0; i < 9; i++)
        {
            float fx = Mathf.Lerp(z.x0 + 1f, z.x1 - 1f, (i % 3) / 2f);
            float fz = Mathf.Lerp(z.z0 + 1f, z.z1 - 1f, (i / 3) / 2f);
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(fx, z.levelY + 6f, fz), Vector3.down, out hit, 7.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y > z.levelY - 0.6f && hit.point.y < z.levelY + 0.8f) { y = hit.point.y; return true; }
            }
        }
        return false;
    }

    /// <summary>部屋のふちで、外へ向かってレイを飛ばし、壁に当たらない所(ドアや通路の口)をさがす</summary>
    private static List<Vector3> FindOpenings(Zone z, float floorY)
    {
        List<Vector3> pts = new List<Vector3>();
        for (int side = 0; side < 4; side++)
        {
            Vector3 edge, inward, along;
            float len;
            SideInfo(z, side, out edge, out inward, out along, out len);
            for (float t = 0.5f; t < len - 0.4f; t += 0.5f)
            {
                Vector3 p = edge + along * t + inward * 1.2f;
                p.y = floorY + 1.6f;
                if (!Physics.Raycast(p, -inward, 2f, ~0, QueryTriggerInteraction.Ignore))
                    pts.Add(new Vector3(p.x, floorY, p.z) - inward * 1.2f);
            }
        }
        return pts;
    }

    /// <summary>アイテム、ドア、しゃがみの穴、階段、巡回ルートなどのまわり</summary>
    private static List<Bounds> CollectKeepOut()
    {
        List<Bounds> l = new List<Bounds>();
        string[] typeNames = { "ItemSpotMarker", "ItemPickup", "KeyDoor", "ExitDoor", "KeyCardReader", "LockedDoor" };
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (mb == null || !typeNames.Contains(mb.GetType().Name)) continue;
            Bounds b;
            if (!WorldBounds(mb.gameObject, out b)) b = new Bounds(mb.transform.position, Vector3.one);
            b.Expand(new Vector3(3f, 1f, 3f));
            l.Add(b);
        }

        string[] names = { "Crawl", "Hatch", "Stairs", "StairLedge", "StairLanding", "Bridge", "Junction", "ItemSpot_", "PlayerStart" };
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string n = t.name;
            if (!names.Any(k => n.Contains(k))) continue;
            Bounds b;
            if (!WorldBounds(t.gameObject, out b)) b = new Bounds(t.position, Vector3.one);
            b.Expand(new Vector3(4f, 1f, 4f));
            l.Add(b);
        }

        GameObject route = GameObject.Find("PatrolRoute_Auto");
        if (route != null)
        {
            foreach (Transform p in route.transform) l.Add(new Bounds(p.position + Vector3.up, new Vector3(2.6f, 3f, 2.6f)));
        }
        return l;
    }

    private static string PickCategory(KeyValuePair<string, float>[] weights)
    {
        float sum = 0f;
        foreach (var w in weights) if (HasAny(w.Key)) sum += w.Value;
        if (sum <= 0f) return null;
        float r = Rand() * sum;
        foreach (var w in weights)
        {
            if (!HasAny(w.Key)) continue;
            r -= w.Value;
            if (r <= 0f) return w.Key;
        }
        return null;
    }

    private static bool HasAny(string cat)
    {
        List<GameObject> l = lib.Get(cat);
        return l != null && l.Any(p => p != null);
    }

    private static GameObject PickPrefab(string cat)
    {
        List<GameObject> l = lib.Get(cat);
        if (l == null) return null;
        List<GameObject> ok = l.Where(p => p != null).ToList();
        return ok.Count == 0 ? null : ok[rng.Next(ok.Count)];
    }

    private static float Rand() { return (float)rng.NextDouble(); }

    private static PropLibrary LoadOrCreateLibrary()
    {
        PropLibrary l = AssetDatabase.LoadAssetAtPath<PropLibrary>(LibraryPath);
        if (l != null) return l;
        if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
        l = ScriptableObject.CreateInstance<PropLibrary>();
        foreach (string c in Categories) l.GetOrAdd(c);
        AssetDatabase.CreateAsset(l, LibraryPath);
        AssetDatabase.SaveAssets();
        return l;
    }
}

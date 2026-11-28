using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 脱出の準備をするツール。
///  Tools/Exit/1. 非常口の鍵を作る        … モデル・アイコン・プレハブ・アイテム図鑑の登録・Tag
///  Tools/Exit/2. 脱出のドアを作る        … 3x3の部屋の EXIT のドア(Wall Door)に、脱出の仕組みを付ける
///  Tools/Exit/3. 選んだ場所に非常口の鍵を置く
/// </summary>
public static class ExitSetup
{
    private const string Tag = "ExitKey";
    private const string ItemName = "非常口の鍵";
    private const string Description =
        "赤い札に「EXIT」と書かれた、古い真鍮の鍵。\n" +
        "スタート地点の、EXIT のドアを開けられる。\n" +
        "<color=#9A9A9A>これがあれば、ここから出られる。</color>";

    private const string ModelDir = "Assets/Model/ExitKey";
    private const string PrefabDir = "Assets/Prefab/ExitKey";
    private const string MatDir = "Assets/Material/ExitKey";
    private const string IconPath = ModelDir + "/ExitKey_Icon.png";
    private const string TagTexPath = ModelDir + "/ExitKey_Tag.png";
    private const string MeshPath = ModelDir + "/ExitKey_Mesh.asset";
    private const string DisplayPath = PrefabDir + "/ExitKey_Display.prefab";
    private const string WorldPath = PrefabDir + "/ExitKey_World.prefab";

    // =====================================================================
    // 1. 鍵を作る
    // =====================================================================
    [MenuItem("Tools/Exit/1. 非常口の鍵を作る", false, 1)]
    public static void CreateKey()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("Exit", "プレイ中は使えません。", "OK"); return; }

        EnsureFolder(ModelDir); EnsureFolder(PrefabDir); EnsureFolder(MatDir);
        EnsureTag(Tag);

        Sprite icon = ImportSprite(IconPath);
        Texture2D tagTex = ImportTexture(TagTexPath);

        Material brass = MakeMaterial(MatDir + "/ExitKey_Brass.mat", new Color(0.78f, 0.6f, 0.28f), null, 0.9f, 0.62f, new Color(0.25f, 0.17f, 0.05f));
        Material tagMat = MakeMaterial(MatDir + "/ExitKey_Tag.mat", Color.white, tagTex, 0f, 0.3f, new Color(0.35f, 0.04f, 0.04f));

        Mesh mesh = BuildKeyMesh();
        Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (old != null) { old.Clear(); EditorUtility.CopySerialized(mesh, old); mesh = old; }
        else AssetDatabase.CreateAsset(mesh, MeshPath);

        // インベントリで見せる用
        GameObject display = new GameObject("ExitKey_Display");
        AddModel(display.transform, mesh, brass, tagMat, 1f);
        GameObject displayPrefab = PrefabUtility.SaveAsPrefabAsset(display, DisplayPath);
        Object.DestroyImmediate(display);

        // 床に置く用(拾える)
        GameObject world = new GameObject("ExitKey");
        world.tag = Tag;
        BoxCollider col = world.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(1.6f, 1.6f, 1.6f);
        col.center = new Vector3(0f, 0.6f, 0f);
        System.Type pickupType = FindType("ItemPickup");
        if (pickupType != null) world.AddComponent(pickupType);

        GameObject vis = new GameObject("Visual");
        vis.transform.SetParent(world.transform, false);
        vis.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        AddModel(vis.transform, mesh, brass, tagMat, 1.6f);
        GameObject lightGo = new GameObject("Glow");
        lightGo.transform.SetParent(vis.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        Light l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.78f, 0.45f);
        l.range = 2.5f;
        l.intensity = 1.2f;
        l.shadows = LightShadows.None;
        vis.AddComponent<ExitKeyVisual>();

        GameObject worldPrefab = PrefabUtility.SaveAsPrefabAsset(world, WorldPath);
        Object.DestroyImmediate(world);

        // ItemPickup に図鑑を入れる
        ScriptableObject db = FindItemDatabase();
        if (worldPrefab != null && pickupType != null && db != null)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(WorldPath);
            Component p = root.GetComponent(pickupType);
            SerializedObject so = new SerializedObject(p);
            SerializedProperty dbProp = so.FindProperty("itemDatabase");
            if (dbProp != null) dbProp.objectReferenceValue = db;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, WorldPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        if (db != null) RegisterItem(db, displayPrefab, icon);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Exit",
            "「非常口の鍵」を作りました。\n\n" +
            "・プレハブ: " + WorldPath + "\n" +
            "・アイテム図鑑に登録: " + (db != null ? "OK" : "図鑑が見つからない") + "\n" +
            "・Tag: " + Tag + "\n\n" +
            "次に Tools/Exit/2 で、EXIT のドアに脱出の仕組みを付けてください。", "OK");
    }

    // =====================================================================
    // 2. 脱出のドアを作る
    // =====================================================================
    [MenuItem("Tools/Exit/2. 脱出のドアを作る (3x3の部屋の EXIT)", false, 20)]
    public static void CreateExitDoor()
    {
        if (EditorApplication.isPlaying) return;

        Transform door = null;
        // 選んでいる物があれば、それを使う
        if (Selection.activeTransform != null && Selection.activeTransform.name.Contains("Door")) door = Selection.activeTransform;
        if (door == null)
        {
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name != "Room_3x3") continue;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Wall Door") { door = t; break; }
                }
            }
        }
        if (door == null)
        {
            EditorUtility.DisplayDialog("Exit", "Room_3x3 の中に「Wall Door」が見つかりませんでした。\nEXIT のドアを選んでから、もう一度押してください。", "OK");
            return;
        }

        // ドアの見た目の大きさと、部屋の内側の向きを調べる
        Bounds b;
        if (!TryGetBounds(door, out b)) b = new Bounds(door.position + door.forward * 3f, new Vector3(6f, 4f, 0.5f));
        Transform roomRoot = door.root;
        Bounds roomB;
        Vector3 inward = door.right;
        if (TryGetBounds(roomRoot, out roomB))
        {
            Vector3 toCenter = roomB.center - b.center; toCenter.y = 0f;
            Vector3 thin = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
            inward = Vector3.Dot(toCenter, thin) >= 0f ? thin : -thin;
        }

        Transform existing = roomRoot.Find("ExitDoor_Trigger");
        GameObject trig = existing != null ? existing.gameObject : new GameObject("ExitDoor_Trigger");
        if (existing == null)
        {
            Undo.RegisterCreatedObjectUndo(trig, "Exit door");
            Undo.SetTransformParent(trig.transform, roomRoot, "Exit door");
        }
        float floorY = b.min.y;
        trig.transform.position = new Vector3(b.center.x, floorY, b.center.z) + inward * 1.2f;
        trig.transform.rotation = Quaternion.LookRotation(-inward, Vector3.up);

        BoxCollider col = trig.GetComponent<BoxCollider>();
        if (col == null) col = Undo.AddComponent<BoxCollider>(trig);
        col.isTrigger = true;
        col.size = new Vector3(5f, 3f, 2.6f);
        col.center = new Vector3(0f, 1.5f, 0f);

        ExitDoor exit = trig.GetComponent<ExitDoor>();
        if (exit == null) exit = Undo.AddComponent<ExitDoor>(trig);

        SerializedObject so = new SerializedObject(exit);
        // 表示UIは、シーンの KeyDoor から写す
        System.Type keyDoorType = FindType("KeyDoor");
        if (keyDoorType != null)
        {
            foreach (Object kd in Object.FindObjectsByType(keyDoorType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                SerializedObject kso = new SerializedObject(kd);
                SerializedProperty pu = kso.FindProperty("promptUI");
                SerializedProperty pt = kso.FindProperty("promptText");
                if (pu != null && pu.objectReferenceValue != null)
                {
                    so.FindProperty("promptUI").objectReferenceValue = pu.objectReferenceValue;
                    if (pt != null) so.FindProperty("promptText").objectReferenceValue = pt.objectReferenceValue;
                    break;
                }
            }
        }
        // タイトルのシーン名は、ゲームオーバー画面から写す
        System.Type goType = FindType("GameOverScreen");
        if (goType != null)
        {
            foreach (Object g in Object.FindObjectsByType(goType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                SerializedProperty tp = new SerializedObject(g).FindProperty("titleSceneName");
                if (tp != null && !string.IsNullOrEmpty(tp.stringValue)) { so.FindProperty("titleSceneName").stringValue = tp.stringValue; break; }
            }
        }
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(trig.scene);
        Selection.activeGameObject = trig;
        EditorUtility.DisplayDialog("Exit",
            "EXIT のドアに、脱出の仕組みを付けました。(" + door.name + ")\n\n" +
            "・近づいて E: 鍵が無ければ「鍵がかかっている」\n" +
            "・非常口の鍵を持っていれば、脱出してクリア画面\n\n" +
            "表示の UI が空の時は、ExitDoor_Trigger の Prompt UI / Prompt Text に、\nほかのドアと同じ物を入れてください。", "OK");
    }

    // =====================================================================
    // 3. 鍵を置く
    // =====================================================================
    [MenuItem("Tools/Exit/3. 選んだ場所に非常口の鍵を置く", false, 40)]
    public static void PlaceKey()
    {
        if (EditorApplication.isPlaying) return;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorldPath);
        if (prefab == null) { EditorUtility.DisplayDialog("Exit", "先に Tools/Exit/1 を押してください。", "OK"); return; }

        Vector3 pos;
        Transform parent = null;
        if (Selection.activeTransform != null)
        {
            Bounds b;
            pos = TryGetBounds(Selection.activeTransform, out b) ? new Vector3(b.center.x, b.max.y, b.center.z) : Selection.activeTransform.position;
            parent = Selection.activeTransform.parent;
        }
        else
        {
            SceneView sv = SceneView.lastActiveSceneView;
            pos = sv != null ? sv.pivot : Vector3.zero;
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out hit, 20f)) pos = hit.point;
        }

        GameObject key = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(key, "Place exit key");
        if (parent != null) Undo.SetTransformParent(key.transform, parent, "Place exit key");
        key.transform.position = pos;

        // 「拾う」の表示を、シーンのほかの拾える物から写す
        System.Type pickupType = FindType("ItemPickup");
        if (pickupType != null)
        {
            Component mine = key.GetComponent(pickupType);
            foreach (Object other in Object.FindObjectsByType(pickupType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (other == mine) continue;
                SerializedObject oso = new SerializedObject(other);
                SerializedProperty pu = oso.FindProperty("promptUI");
                if (pu == null || pu.objectReferenceValue == null) continue;
                SerializedObject mso = new SerializedObject(mine);
                mso.FindProperty("promptUI").objectReferenceValue = pu.objectReferenceValue;
                mso.FindProperty("promptText").objectReferenceValue = oso.FindProperty("promptText").objectReferenceValue;
                mso.ApplyModifiedProperties();
                break;
            }
        }

        Selection.activeGameObject = key;
        EditorSceneManager.MarkSceneDirty(key.scene);
    }

    // =====================================================================
    // モデル
    // =====================================================================
    private static void AddModel(Transform parent, Mesh mesh, Material brass, Material tag, float scale)
    {
        GameObject m = new GameObject("Model");
        m.transform.SetParent(parent, false);
        m.transform.localScale = Vector3.one * scale;
        m.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
        m.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = m.AddComponent<MeshRenderer>();
        r.sharedMaterials = new[] { brass, tag };
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private class MB
    {
        public List<Vector3> v = new List<Vector3>();
        public List<Vector3> n = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<int>[] tris = { new List<int>(), new List<int>() };

        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, bool flip = false)
        {
            Vector3 nn = Vector3.Cross(b - a, d - a).normalized;
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            if (flip) tris[sub].AddRange(new[] { i, i + 2, i + 3, i, i + 1, i + 2 });
            else tris[sub].AddRange(new[] { i, i + 3, i + 2, i, i + 2, i + 1 });
        }

        public void Box(int sub, Vector3 c, Vector3 s, bool tagUV = false)
        {
            Vector3 h = s * 0.5f;
            Vector3[] p =
            {
                c + new Vector3(-h.x, -h.y, -h.z), c + new Vector3(h.x, -h.y, -h.z), c + new Vector3(h.x, h.y, -h.z), c + new Vector3(-h.x, h.y, -h.z),
                c + new Vector3(-h.x, -h.y, h.z), c + new Vector3(h.x, -h.y, h.z), c + new Vector3(h.x, h.y, h.z), c + new Vector3(-h.x, h.y, h.z)
            };
            Vector2 z = Vector2.zero;
            Vector2 u0 = new Vector2(0, 0), u1 = new Vector2(1, 0), u2 = new Vector2(1, 1), u3 = new Vector2(0, 1);
            // 前と後ろ(札の文字が見える面)
            Quad(sub, p[0], p[3], p[2], p[1], tagUV ? u0 : z, tagUV ? u3 : z, tagUV ? u2 : z, tagUV ? u1 : z, true);
            Quad(sub, p[5], p[6], p[7], p[4], tagUV ? u0 : z, tagUV ? u3 : z, tagUV ? u2 : z, tagUV ? u1 : z, true);
            Vector2 e = new Vector2(0.02f, 0.5f);
            Quad(sub, p[4], p[7], p[3], p[0], e, e, e, e, true);
            Quad(sub, p[1], p[2], p[6], p[5], e, e, e, e, true);
            Quad(sub, p[3], p[7], p[6], p[2], e, e, e, e, true);
            Quad(sub, p[4], p[0], p[1], p[5], e, e, e, e, true);
        }

        // X 方向に伸びる円柱
        public void CylinderX(int sub, float x0, float x1, float r, int seg)
        {
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 d0 = new Vector3(0, Mathf.Cos(a0), Mathf.Sin(a0)) * r;
                Vector3 d1 = new Vector3(0, Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                Quad(sub, new Vector3(x0, 0, 0) + d0, new Vector3(x1, 0, 0) + d0, new Vector3(x1, 0, 0) + d1, new Vector3(x0, 0, 0) + d1, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        // XY 平面の輪(持ち手)
        public void Torus(int sub, Vector3 c, float R, float r, int segU, int segV)
        {
            for (int i = 0; i < segU; i++)
            {
                for (int j = 0; j < segV; j++)
                {
                    Vector3 a = TP(c, R, r, i, j, segU, segV), b = TP(c, R, r, i + 1, j, segU, segV);
                    Vector3 cc = TP(c, R, r, i + 1, j + 1, segU, segV), d = TP(c, R, r, i, j + 1, segU, segV);
                    Quad(sub, a, d, cc, b, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                }
            }
        }

        private static Vector3 TP(Vector3 c, float R, float r, int i, int j, int su, int sv)
        {
            float u = i * Mathf.PI * 2f / su, w = j * Mathf.PI * 2f / sv;
            Vector3 ring = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
            return c + ring * (R + r * Mathf.Cos(w)) + new Vector3(0, 0, r * Mathf.Sin(w));
        }

        public Mesh ToMesh()
        {
            Mesh m = new Mesh { name = "ExitKey_Mesh" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.subMeshCount = 2;
            m.SetTriangles(tris[0], 0); m.SetTriangles(tris[1], 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    private static Mesh BuildKeyMesh()
    {
        MB mb = new MB();
        // 持ち手の輪
        mb.Torus(0, new Vector3(-0.07f, 0f, 0f), 0.045f, 0.012f, 28, 10);
        // 軸
        mb.CylinderX(0, -0.03f, 0.17f, 0.01f, 12);
        mb.Box(0, new Vector3(-0.024f, 0f, 0f), new Vector3(0.012f, 0.03f, 0.03f));
        // 歯
        mb.Box(0, new Vector3(0.135f, -0.022f, 0f), new Vector3(0.016f, 0.03f, 0.008f));
        mb.Box(0, new Vector3(0.162f, -0.028f, 0f), new Vector3(0.016f, 0.042f, 0.008f));
        mb.Box(0, new Vector3(0.148f, -0.014f, 0f), new Vector3(0.012f, 0.014f, 0.008f));
        // 札をつなぐ小さな輪と札
        mb.Box(0, new Vector3(-0.13f, -0.02f, 0f), new Vector3(0.006f, 0.04f, 0.006f));
        mb.Box(1, new Vector3(-0.15f, -0.075f, 0f), new Vector3(0.1f, 0.05f, 0.006f), true);
        return mb.ToMesh();
    }

    // =====================================================================
    // 図鑑・アセットの道具
    // =====================================================================
    private static void RegisterItem(ScriptableObject database, GameObject display, Sprite icon)
    {
        SerializedObject so = new SerializedObject(database);
        SerializedProperty list = so.FindProperty("allItems");
        if (list == null || !list.isArray) return;

        SerializedProperty item = null;
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty t = list.GetArrayElementAtIndex(i).FindPropertyRelative("itemTag");
            if (t != null && t.stringValue == Tag) { item = list.GetArrayElementAtIndex(i); break; }
        }
        if (item == null)
        {
            list.arraySize++;
            item = list.GetArrayElementAtIndex(list.arraySize - 1);
        }
        item.FindPropertyRelative("itemName").stringValue = ItemName;
        item.FindPropertyRelative("description").stringValue = Description;
        item.FindPropertyRelative("itemTag").stringValue = Tag;
        if (icon != null) item.FindPropertyRelative("icon").objectReferenceValue = icon;
        if (display != null) item.FindPropertyRelative("displayPrefab").objectReferenceValue = display;
        SerializedProperty type = item.FindPropertyRelative("itemType");
        if (type != null)
        {
            int k = System.Array.IndexOf(type.enumNames, "Key");
            if (k >= 0) type.enumValueIndex = k;
        }
        SerializedProperty heal = item.FindPropertyRelative("healAmount");
        if (heal != null) heal.intValue = 0;
        SerializedProperty fl = item.FindPropertyRelative("unlocksFlashlight");
        if (fl != null) fl.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(database);
    }

    private static ScriptableObject FindItemDatabase()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:ItemDatabase"))
        {
            ScriptableObject db = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (db != null) return db;
        }
        return null;
    }

    private static Material MakeMaterial(string path, Color color, Texture2D tex, float metallic, float smooth, Color emission)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else if (sh != null) m.shader = sh;
        m.SetColor("_BaseColor", color);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Sprite ImportSprite(string path)
    {
        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogWarning("[Exit] アイコンが見つかりません: " + path); return null; }
        if (imp.textureType != TextureImporterType.Sprite || !imp.alphaIsTransparency)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Texture2D ImportTexture(string path)
    {
        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogWarning("[Exit] 札のテクスチャが見つかりません: " + path); return null; }
        if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }

    private static void EnsureTag(string tag)
    {
        SerializedObject tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags = tm.FindProperty("tags");
        for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
        tags.arraySize++;
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        tm.ApplyModifiedPropertiesWithoutUndo();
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

    private static bool TryGetBounds(Transform root, out Bounds b)
    {
        b = new Bounds();
        bool has = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        return has;
    }
}

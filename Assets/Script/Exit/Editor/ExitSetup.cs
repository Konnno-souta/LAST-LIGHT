using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 脱出の準備をするツール。
///  Tools/Exit/1. 非常口のカードキーを作る   … 赤のカードキーをもとに、緑の「EXIT」カードを作る。
///                                            シーンにある古い「非常口の鍵」は、カードに置きかえる
///  Tools/Exit/2. 脱出のドアを作る           … 3x3の部屋の EXIT のドア(Wall Door)に、脱出の仕組みを付ける
///  Tools/Exit/3. 選んだ場所に非常口のカードキーを置く
///  Tools/Exit/4. エンドロールのシーンを作る  … CreditsSceneBuilder.cs
/// </summary>
public static class ExitSetup
{
    private const string Tag = "ExitKey";   // 中の名前は前と同じ(ドアやアイテム図鑑がそのまま使える)
    private const string ItemName = "非常口のカードキー";
    private const string Description =
        "緑のラインが入った、非常口のカードキー。\n" +
        "スタート地点の、EXIT のドアを開けられる。\n" +
        "<color=#9A9A9A>これがあれば、ここから出られる。</color>";

    private const string SrcWorldPath = "Assets/Prefab/KeyCard/KeyCard_Red.prefab";
    private const string SrcDisplayPath = "Assets/Prefab/KeyCard/KeyCard_Red_Display.prefab";
    private const string SrcMatPath = "Assets/Material/KeyCard/KeyCard_Red.mat";

    private const string TexPath = "Assets/Model/KeyCard/Exit/KeyCard_Exit.png";
    private const string IconPath = "Assets/Model/KeyCard/Icon/KeyCard_Exit_Icon.png";
    private const string MatPath = "Assets/Material/KeyCard/KeyCard_Exit.mat";
    private const string WorldPath = "Assets/Prefab/KeyCard/KeyCard_Exit.prefab";
    private const string DisplayPath = "Assets/Prefab/KeyCard/KeyCard_Exit_Display.prefab";

    private const string OldKeyWorldPath = "Assets/Prefab/ExitKey/ExitKey_World.prefab";

    private static readonly Color GlowColor = new Color(0.35f, 1f, 0.5f);

    // =====================================================================
    // 1. カードキーを作る
    // =====================================================================
    [MenuItem("Tools/Exit/1. 非常口のカードキーを作る", false, 1)]
    public static void CreateCard()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("Exit", "プレイ中は使えません。", "OK"); return; }

        GameObject srcWorld = AssetDatabase.LoadAssetAtPath<GameObject>(SrcWorldPath);
        GameObject srcDisplay = AssetDatabase.LoadAssetAtPath<GameObject>(SrcDisplayPath);
        if (srcWorld == null || srcDisplay == null)
        {
            EditorUtility.DisplayDialog("Exit", "赤のカードキーのプレハブが見つかりません。\n" + SrcWorldPath + "\n" + SrcDisplayPath, "OK");
            return;
        }

        EnsureTag(Tag);
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        Sprite icon = ImportSprite(IconPath);
        if (tex == null) Debug.LogWarning("[Exit] カードの絵が見つかりません: " + TexPath);

        // マテリアル(赤のカードのコピーに、緑の絵をはる)
        Material srcMat = AssetDatabase.LoadAssetAtPath<Material>(SrcMatPath);
        if (srcMat == null)
        {
            Renderer rr = srcWorld.GetComponentInChildren<Renderer>(true);
            if (rr != null) srcMat = rr.sharedMaterial;
        }
        Material exitMat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (exitMat == null)
        {
            exitMat = srcMat != null ? new Material(srcMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(exitMat, MatPath);
        }
        else if (srcMat != null)
        {
            exitMat.CopyPropertiesFromMaterial(srcMat);
            exitMat.shader = srcMat.shader;
        }
        if (tex != null)
        {
            if (exitMat.HasProperty("_BaseMap")) exitMat.SetTexture("_BaseMap", tex);
            if (exitMat.HasProperty("_MainTex")) exitMat.SetTexture("_MainTex", tex);
            if (exitMat.HasProperty("_EmissionMap")) exitMat.SetTexture("_EmissionMap", tex);
        }
        EditorUtility.SetDirty(exitMat);

        // プレハブ(赤のカードをコピーして、色と Tag を変える)
        GameObject worldPrefab = CopyCardPrefab(SrcWorldPath, WorldPath, "KeyCard_Exit", srcMat, exitMat, true);
        GameObject displayPrefab = CopyCardPrefab(SrcDisplayPath, DisplayPath, "KeyCard_Exit_Display", srcMat, exitMat, false);

        ScriptableObject db = FindItemDatabase();
        if (db != null) RegisterItem(db, displayPrefab, icon);
        AssetDatabase.SaveAssets();

        // シーンの古い「非常口の鍵」を、カードに置きかえる
        int replaced = ReplaceOldKeys(worldPrefab);
        int doors = UpdateExitDoorTexts();

        EditorUtility.DisplayDialog("Exit",
            "「非常口のカードキー」を作りました。\n\n" +
            "・プレハブ: " + WorldPath + "\n" +
            "・アイテム図鑑: " + (db != null ? "登録しました" : "見つかりません") + "\n" +
            "・シーンの古い鍵をカードに置きかえ: " + replaced + " 個\n" +
            (doors > 0 ? "・EXIT のドアの表示も、カード用に直しました\n" : "") +
            (replaced == 0 ? "\nシーンに古い鍵がありませんでした。\nTools/Exit/3 で、カードを置いてください。\n" : "") +
            "\n最後に、シーンを保存してください。", "OK");
    }

    private static GameObject CopyCardPrefab(string src, string dst, string newName, Material srcMat, Material exitMat, bool isWorld)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) == null)
        {
            if (!AssetDatabase.CopyAsset(src, dst))
            {
                Debug.LogError("[Exit] コピーできません: " + src + " → " + dst);
                return null;
            }
        }

        GameObject root = PrefabUtility.LoadPrefabContents(dst);
        root.name = newName;
        if (isWorld) root.tag = Tag;

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                if (mats[i] == srcMat || mats[i].name.Contains("KeyCard_Red"))
                {
                    mats[i] = exitMat;
                    changed = true;
                }
            }
            if (changed) r.sharedMaterials = mats;
        }

        foreach (Light l in root.GetComponentsInChildren<Light>(true))
        {
            l.color = GlowColor;
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, dst);
        PrefabUtility.UnloadPrefabContents(root);
        return saved;
    }

    private static int ReplaceOldKeys(GameObject cardPrefab)
    {
        if (cardPrefab == null) return 0;
        List<GameObject> olds = new List<GameObject>();
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                string srcPath = src != null ? AssetDatabase.GetAssetPath(src) : "";
                if (srcPath == OldKeyWorldPath) olds.Add(t.gameObject);
            }
        }

        System.Type pickupType = FindType("ItemPickup");
        foreach (GameObject old in olds)
        {
            GameObject card = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, old.scene);
            Undo.RegisterCreatedObjectUndo(card, "Exit card");
            if (old.transform.parent != null) Undo.SetTransformParent(card.transform, old.transform.parent, "Exit card");
            card.transform.position = old.transform.position;
            card.transform.rotation = Quaternion.Euler(0f, old.transform.eulerAngles.y, 0f) * cardPrefab.transform.rotation;
            card.transform.SetSiblingIndex(old.transform.GetSiblingIndex());

            if (pickupType != null)
            {
                Component oldPickup = old.GetComponent(pickupType);
                Component mine = card.GetComponent(pickupType);
                if (oldPickup != null && mine != null) CopyPrompt(oldPickup, mine);
                else if (mine != null) CopyPromptFromAny(pickupType, mine);
            }
            Undo.DestroyObjectImmediate(old);
        }

        if (olds.Count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return olds.Count;
    }

    private static void CopyPrompt(Component srcComp, Component dstComp)
    {
        SerializedObject a = new SerializedObject(srcComp);
        SerializedObject b = new SerializedObject(dstComp);
        foreach (string p in new[] { "promptUI", "promptText", "itemDatabase" })
        {
            SerializedProperty pa = a.FindProperty(p), pb = b.FindProperty(p);
            if (pa != null && pb != null && pa.objectReferenceValue != null) pb.objectReferenceValue = pa.objectReferenceValue;
        }
        b.ApplyModifiedProperties();
    }

    private static void CopyPromptFromAny(System.Type pickupType, Component mine)
    {
        foreach (Object other in Object.FindObjectsByType(pickupType, FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (other == mine) continue;
            SerializedProperty pu = new SerializedObject(other).FindProperty("promptUI");
            if (pu == null || pu.objectReferenceValue == null) continue;
            CopyPrompt((Component)other, mine);
            return;
        }
    }

    private static int UpdateExitDoorTexts()
    {
        int n = 0;
        foreach (ExitDoor d in Object.FindObjectsByType<ExitDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SerializedObject so = new SerializedObject(d);
            so.FindProperty("promptHasKey").stringValue = "非常口のカードキーを使う（Eキー）";
            so.FindProperty("lockedText").stringValue = "カードキーが必要だ…\nどこかに「非常口のカードキー」があるはずだ。";
            so.ApplyModifiedProperties();
            n++;
        }
        return n;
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
            "・近づいて E: カードが無ければ「カードキーが必要」\n" +
            "・非常口のカードキーを持っていれば、脱出の演出 → エンドロール\n\n" +
            "表示の UI が空の時は、ExitDoor_Trigger の Prompt UI / Prompt Text に、\nほかのドアと同じ物を入れてください。", "OK");
    }

    // =====================================================================
    // 3. カードキーを置く
    // =====================================================================
    [MenuItem("Tools/Exit/3. 選んだ場所に非常口のカードキーを置く", false, 40)]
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

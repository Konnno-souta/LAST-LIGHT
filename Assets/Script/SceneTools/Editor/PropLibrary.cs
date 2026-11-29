using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 小物の図鑑。Tools/Props/1 で、入れたアセットのプレハブを種類ごとに分けて、ここに入れる。
/// いらない物は、Inspector でリストから消せる(消した物は置かれない)。
/// </summary>
public class PropLibrary : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public string category;
        public List<GameObject> prefabs = new List<GameObject>();
    }

    [Header("置き方")]
    [Tooltip("アセットの大きさに、何倍をかけるか。Player が 1.5倍なので、1.5 がちょうどよい")]
    public float worldScale = 1.5f;

    [Tooltip("置く量。1 がふつう、0.5 で半分、1.5 で多め")]
    [Range(0.2f, 2f)] public float amount = 1f;

    [Tooltip("同じ数字なら、何回押しても同じ並びになる。変えると並びが変わる")]
    public int seed = 2026;

    [Tooltip("大きな家具に当たり判定が無い時、箱の当たり判定を付ける")]
    public bool addColliders = true;

    [Header("調べないフォルダ(この文字が入ったパスは無視)")]
    public List<string> ignorePaths = new List<string>
    {
        "Assets/Script", "Assets/Scenes", "Assets/Prefab/", "Assets/Settings", "Assets/TextMesh Pro",
        "Assets/TutorialInfo", "SciFi Warehouse Kit", "Shadowlop", "SpaceSkies", "Assets/Material", "Assets/Model/KeyCard",
        "Assets/Model/ExitKey", "/Demo", "/Scene", "Example"
    };

    [Header("種類ごとのプレハブ(Tools/Props/1 で自動で入る)")]
    public List<Entry> entries = new List<Entry>();

    public List<GameObject> Get(string category)
    {
        foreach (Entry e in entries)
        {
            if (e.category == category) return e.prefabs;
        }
        return null;
    }

    public Entry GetOrAdd(string category)
    {
        foreach (Entry e in entries)
        {
            if (e.category == category) return e;
        }
        Entry n = new Entry { category = category };
        entries.Add(n);
        return n;
    }
}

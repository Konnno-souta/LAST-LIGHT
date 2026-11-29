using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 終わりのない廊下。
/// 廊下のパーツを一列に並べておき、化け物(follow)が進むと、
/// いちばん後ろのパーツを、いちばん前へ付けかえる。だから、いつまで歩いても廊下が終わらない。
/// 廊下は、このオブジェクトの前(+Z)へ伸びる。
/// Tools/Exit/4 で自動で作る。
/// </summary>
public class EndlessCorridor : MonoBehaviour
{
    [Tooltip("前へ進む物(化け物)")]
    public Transform follow;

    [Tooltip("パーツ1つの長さ(m)")]
    public float segmentLength = 6f;

    [Tooltip("化け物の後ろに、何m 廊下を残すか(後ろから映すカメラのため)")]
    public float keepBehind = 30f;

    [Tooltip("後ろから前の順に並んだ廊下のパーツ")]
    public List<Transform> segments = new List<Transform>();

    private void LateUpdate()
    {
        if (follow == null || segments.Count < 2) return;

        float followZ = transform.InverseTransformPoint(follow.position).z;
        for (int guard = 0; guard < segments.Count; guard++)
        {
            Transform first = segments[0];
            if (first == null) { segments.RemoveAt(0); continue; }
            if (followZ - first.localPosition.z <= keepBehind) break;

            Transform last = segments[segments.Count - 1];
            segments.RemoveAt(0);
            first.localPosition = last.localPosition + Vector3.forward * segmentLength;
            segments.Add(first);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

// 받은 지점에 데칼 프리팹을 찍는다. 오래된 것부터 지워 개수를 제한
public class S25_Actor_SpawnDecal : MonoBehaviour
{
    public GameObject decalPrefab;
    public bool alignToPath = false;   // 드래그 방향으로 돌리기
    public int maxCount = 80;
    public Vector2 sizeRange = new Vector2(0.9f, 1.3f);

    readonly Queue<GameObject> spawned = new Queue<GameObject>();
    Vector3? lastPoint;

    public void SpawnAt(Vector3 point)
    {
        if (decalPrefab == null) return;

        // 데칼은 위에서 아래(-Y)로 투사
        Quaternion rot = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
        if (alignToPath && lastPoint.HasValue)
        {
            Vector3 dir = point - lastPoint.Value;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-6f) rot = Quaternion.LookRotation(Vector3.down, dir);
        }
        lastPoint = point;

        var go = Instantiate(decalPrefab, point + Vector3.up * 0.1f, rot, transform);
        go.transform.localScale *= Random.Range(sizeRange.x, sizeRange.y);
        spawned.Enqueue(go);
        while (spawned.Count > maxCount) Destroy(spawned.Dequeue());
    }

    public void EndPath() { lastPoint = null; }
}

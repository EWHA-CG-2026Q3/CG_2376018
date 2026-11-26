using System.Collections.Generic;
using UnityEngine;

// 벽·천장에서 자라난 수정 덩어리를 코드로 만든다.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_CrystalClusterMesh : MonoBehaviour
{
    public int seed = 1;
    [Range(1, 24)] public int shardCount = 7;
    public Vector2 lengthRange = new Vector2(0.8f, 2.6f);
    public Vector2 radiusRange = new Vector2(0.12f, 0.32f);
    [Range(0, 80)] public float spreadAngle = 45f;   // 덩어리가 퍼지는 각도
    public float baseSpread = 0.6f;   // 뿌리들이 퍼져 있는 반경
    [Range(0.1f, 0.6f)] public float tipFraction = 0.28f;

    Mesh mesh;

    void OnEnable()
    {
        mesh = new Mesh { name = "Final_CrystalCluster" };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Build();
        var mc = GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = mesh;
    }

    void OnValidate() { if (mesh != null) Build(); }

    void Build()
    {
        var rnd = new System.Random(seed);
        System.Func<float, float, float> R = (a, b) => a + (float)rnd.NextDouble() * (b - a);

        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int sides = 6;

        for (int s = 0; s < shardCount; s++)
        {
            // 중앙 기둥은 크고 곧게, 바깥 기둥일수록 작고 기울게
            float k = shardCount == 1 ? 0f : (float)s / (shardCount - 1);
            float tilt = (s == 0 ? 0f : R(0.35f, 1f)) * spreadAngle;
            float az = R(0f, 360f);
            Quaternion rot = Quaternion.AngleAxis(az, Vector3.up) * Quaternion.AngleAxis(tilt, Vector3.right);
            Vector3 axis = rot * Vector3.up;
            Vector3 side = rot * Vector3.right, fwd = rot * Vector3.forward;
            float len = Mathf.Lerp(lengthRange.y, lengthRange.x, k * 0.8f) * R(0.85f, 1.1f);
            float rad = Mathf.Lerp(radiusRange.y, radiusRange.x, k * 0.7f) * R(0.85f, 1.1f);
            Vector2 off2 = Random2(rnd) * baseSpread * (s == 0 ? 0f : 1f);
            Vector3 root = new Vector3(off2.x, -0.15f, off2.y);   // 뿌리를 벽 안으로 살짝 묻음
            Vector3 shoulder = root + axis * len * (1f - tipFraction);
            Vector3 tip = root + axis * len;
            float twist = R(0f, 60f);

            Vector3 Ring(Vector3 c, int i, float r)
            {
                float a = (twist + i * 60f) * Mathf.Deg2Rad;
                return c + (side * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * r;
            }

            for (int i = 0; i < sides; i++)
            {
                float u0 = (float)i / sides, u1 = (float)(i + 1) / sides;
                // 옆면 (사각형)
                Quad(v, n, uv, t, Ring(root, i, rad * 0.9f), Ring(shoulder, i, rad), Ring(shoulder, i + 1, rad), Ring(root, i + 1, rad * 0.9f),
                     new Vector2(u0, 0), new Vector2(u0, 1f - tipFraction), new Vector2(u1, 1f - tipFraction), new Vector2(u1, 0));
                // 뾰족한 끝 (삼각형)
                Tri(v, n, uv, t, Ring(shoulder, i + 1, rad), Ring(shoulder, i, rad), tip,
                    new Vector2(u1, 1f - tipFraction), new Vector2(u0, 1f - tipFraction), new Vector2((u0 + u1) * 0.5f, 1f));
            }
        }

        mesh.Clear();
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
    }

    static Vector2 Random2(System.Random r)
    {
        float a = (float)r.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)r.NextDouble());
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
    }

    // 면 normal
    static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        Vector3 fn = Vector3.Cross(b - a, c - a).normalized;
        int i0 = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        n.Add(fn); n.Add(fn); n.Add(fn); n.Add(fn);
        uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
        t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2); t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
    }

    static void Tri(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        Vector3 fn = Vector3.Cross(b - a, c - a).normalized;
        int i0 = v.Count;
        v.Add(a); v.Add(b); v.Add(c);
        n.Add(fn); n.Add(fn); n.Add(fn);
        uv.Add(ua); uv.Add(ub); uv.Add(uc);
        t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
    }
}

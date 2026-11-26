using System.Collections.Generic;
using UnityEngine;

// 마법 포털의 고리 메시를 코드로 만든다.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_PortalRingMesh : MonoBehaviour
{
    [Header("고리 중심선 (로컬 XY 평면의 제어점, 닫힌 곡선)")]
    [SerializeField] List<Vector2> controlPoints = DefaultControlPoints();
    [SerializeField, Range(8, 256)] int ringSegments = 72;   // 곡선을 몇 조각으로 나눌지

    [Header("단면")]
    [SerializeField, Range(3, 12)] int sides = 6;
    [SerializeField] float thickness = 0.16f;   // 단면 반지름
    [SerializeField] float twistTurns = 1f;

    [Header("수정 가시")]
    [SerializeField, Range(0, 64)] int spikeCount = 12;   // 0이면 가시 없음
    [SerializeField] float spikeLength = 0.45f;
    [SerializeField] float spikeWidth = 0.12f;

    [Header("UV / 애니메이션")]
    [SerializeField] float uvRepeat = 6f;
    [SerializeField] float spinSpeed = 12f;

    Mesh mesh;
    bool dirty = true;

    static List<Vector2> DefaultControlPoints()
    {
        // 반지름이 조금씩 다른 점 8개 → 완전한 원이 아니라 살짝 일렁이는 고리
        var pts = new List<Vector2>();
        float[] radius = { 2.4f, 2.3f, 2.45f, 2.28f, 2.42f, 2.3f, 2.46f, 2.26f };
        for (int i = 0; i < radius.Length; i++)
        {
            float a = Mathf.PI * 2f * i / radius.Length;
            pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius[i]);
        }
        return pts;
    }

    void OnEnable()
    {
        mesh = new Mesh { name = "Final_PortalRing" };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Build();
        dirty = false;
    }

    void OnValidate() { dirty = true; }

    void Update()
    {
        if (dirty) { Build(); dirty = false; }
        if (Application.isPlaying) transform.Rotate(Vector3.forward, spinSpeed * Time.deltaTime, Space.Self);
    }

    // 네 점 p0~p3 중 p1→p2 구간을 t(0~1)로 보간
    static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    Vector3 CurvePoint(float s)   // s: 0~1, 고리 한 바퀴
    {
        int n = controlPoints.Count;
        s -= Mathf.Floor(s);
        float f = s * n;
        int i = Mathf.FloorToInt(f);
        float t = f - i;
        Vector2 p0 = controlPoints[(i - 1 + n) % n];
        Vector2 p1 = controlPoints[i % n];
        Vector2 p2 = controlPoints[(i + 1) % n];
        Vector2 p3 = controlPoints[(i + 2) % n];
        Vector2 p = CatmullRom(p0, p1, p2, p3, t);
        return new Vector3(p.x, p.y, 0f);
    }

    // 곡선 위의 접선/법선/종법선
    void Frame(float s, out Vector3 P, out Vector3 N, out Vector3 B)
    {
        P = CurvePoint(s);
        Vector3 T = (CurvePoint(s + 0.001f) - CurvePoint(s - 0.001f)).normalized;
        B = Vector3.forward;
        N = Vector3.Cross(T, B).normalized;   // 반시계로 도는 곡선이면 바깥쪽
        if (Vector3.Dot(N, P) < 0) N = -N;
    }

    Vector3 SectionPoint(int i, int j)
    {
        float s = (float)i / ringSegments;
        Frame(s, out Vector3 P, out Vector3 N, out Vector3 B);
        float a = Mathf.PI * 2f * j / sides + Mathf.PI * 2f * twistTurns * s;
        return P + (N * Mathf.Cos(a) + B * Mathf.Sin(a)) * thickness;
    }

    void Build()
    {
        if (mesh == null || controlPoints == null || controlPoints.Count < 3) return;

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        // 이웃 칸과 정점을 공유하지 않으므로 칸마다 normal이 따로 정해져 모서리가 각지게 보인다.
        for (int i = 0; i < ringSegments; i++)
        {
            for (int j = 0; j < sides; j++)
            {
                Vector3 a = SectionPoint(i, j);
                Vector3 b = SectionPoint(i + 1, j);
                Vector3 c = SectionPoint(i + 1, j + 1);
                Vector3 d = SectionPoint(i, j + 1);

                float u0 = (float)i / ringSegments * uvRepeat, u1 = (float)(i + 1) / ringSegments * uvRepeat;
                float v0 = (float)j / sides, v1 = (float)(j + 1) / sides;
                AddQuad(verts, normals, uvs, tris, a, b, c, d,
                        new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
            }
        }

        for (int k = 0; k < spikeCount; k++)
        {
            float s = (k + 0.5f) / spikeCount;
            Frame(s, out Vector3 P, out Vector3 N, out Vector3 B);
            Vector3 T = Vector3.Cross(B, N);
            float len = spikeLength * (k % 2 == 0 ? 1f : 0.65f);   // 길고 짧은 가시를 번갈아
            Vector3 baseC = P + N * (thickness * 0.6f);
            Vector3 tip = baseC + N * len;
            Vector3[] q =
            {
                baseC + T * spikeWidth, baseC + B * spikeWidth,
                baseC - T * spikeWidth, baseC - B * spikeWidth,
            };
            for (int e = 0; e < 4; e++)
                AddTri(verts, normals, uvs, tris, q[e], q[(e + 1) % 4], tip,
                       new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1));
        }

        mesh.Clear();
        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();   // 노멀맵 등을 쓸 때 필요
        mesh.RecalculateBounds();
    }

    // 면 normal을 직접 계산
    static void AddQuad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
                        Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        Vector3 fn = Vector3.Cross(b - a, c - a).normalized;
        int i0 = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        n.Add(fn); n.Add(fn); n.Add(fn); n.Add(fn);
        uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
        // 바깥에서 볼 때 시계 방향이 앞면
        t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
        t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
    }

    static void AddTri(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
                       Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        Vector3 fn = Vector3.Cross(b - a, c - a).normalized;
        int i0 = v.Count;
        v.Add(a); v.Add(b); v.Add(c);
        n.Add(fn); n.Add(fn); n.Add(fn);
        uv.Add(ua); uv.Add(ub); uv.Add(uc);
        t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
    }
}

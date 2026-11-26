using System.Collections.Generic;
using UnityEngine;

// 동굴 입구의 아치를 "베지어 곡면"으로 만든다.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_ArchSurfaceMesh : MonoBehaviour
{
    [Header("아치 크기 (제어점 격자를 자동으로 만들 때 사용)")]
    [SerializeField] float halfWidth = 4f;
    [SerializeField] float height = 6f;   // 바닥에서 아치 꼭대기까지
    [SerializeField] float depth = 3f;   // 입구 터널의 깊이 (Z)
    [SerializeField] float middleBulge = 0.35f;

    [Header("해상도")]
    [SerializeField, Range(4, 128)] int uResolution = 48;   // 아치를 따라
    [SerializeField, Range(2, 64)] int vResolution = 12;   // 깊이를 따라

    [Header("바위 표면")]
    [SerializeField] float thickness = 0.7f;
    [SerializeField] float noiseAmplitude = 0.28f;
    [SerializeField] float noiseScale = 0.9f;
    [SerializeField] int noiseSeed = 7;

    [Header("UV")]
    [SerializeField] Vector2 uvTiling = new Vector2(4f, 1.5f);

    // 제어점 격자 [u 7개, v 4개]
    [SerializeField] Vector3[] controlGrid = new Vector3[0];
    const int CU = 7, CV = 4;

    Mesh mesh;
    bool dirty = true;

    void OnEnable()
    {
        mesh = new Mesh { name = "Final_ArchSurface" };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Build();
        dirty = false;
    }

    void OnValidate() { dirty = true; }

    void Update()
    {
        if (dirty) { Build(); dirty = false; }
    }

    [ContextMenu("제어점 격자 다시 만들기")]
    void ResetGrid() { controlGrid = new Vector3[0]; dirty = true; }

    void EnsureGrid()
    {
        if (controlGrid != null && controlGrid.Length == CU * CV) return;
        // 반 아치 하나를 3차 베지어로
        const float k = 0.5523f;
        float W = halfWidth, H = height;
        Vector2[] arch =
        {
            new Vector2(-W, 0), new Vector2(-W, k * H), new Vector2(-k * W, H), new Vector2(0, H),
            new Vector2(k * W, H), new Vector2(W, k * H), new Vector2(W, 0),
        };
        controlGrid = new Vector3[CU * CV];
        for (int j = 0; j < CV; j++)
        {
            float z = Mathf.Lerp(-depth * 0.5f, depth * 0.5f, j / (float)(CV - 1));
            bool middle = j == 1 || j == 2;
            for (int i = 0; i < CU; i++)
            {
                Vector2 p = arch[i];
                if (middle && i != 0 && i != CU - 1)
                    p += p.normalized * middleBulge;
                controlGrid[j * CU + i] = new Vector3(p.x, p.y, z);
            }
        }
    }

    // 3차 번스타인 다항식과 그 도함수
    static void Bernstein(float t, float[] b, float[] db)
    {
        float s = 1f - t;
        b[0] = s * s * s; b[1] = 3f * t * s * s; b[2] = 3f * t * t * s; b[3] = t * t * t;
        db[0] = -3f * s * s; db[1] = 3f * s * s - 6f * t * s; db[2] = 6f * t * s - 3f * t * t; db[3] = 3f * t * t;
    }

    readonly float[] bu = new float[4], dbu = new float[4], bv = new float[4], dbv = new float[4];

    // u: 왼쪽 다리 0 ~ 오른쪽 다리 1, v: 앞 0 ~ 뒤 1
    void Evaluate(float u, float v, out Vector3 P, out Vector3 dPdu, out Vector3 dPdv)
    {
        // 가로는 2조각
        int seg = u < 0.5f ? 0 : 1;
        float lu = seg == 0 ? u * 2f : (u - 0.5f) * 2f;
        Bernstein(lu, bu, dbu);
        Bernstein(v, bv, dbv);
        P = dPdu = dPdv = Vector3.zero;
        for (int j = 0; j < 4; j++)
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = controlGrid[j * CU + seg * 3 + i];
                P += bu[i] * bv[j] * c;
                dPdu += dbu[i] * bv[j] * c * 2f;
                dPdv += bu[i] * dbv[j] * c;
            }
    }

    float Noise(Vector3 p)
    {
        float o = noiseSeed * 13.17f;
        return Mathf.PerlinNoise(p.x * noiseScale + o, p.y * noiseScale + p.z * 0.7f * noiseScale) * 2f - 1f;
    }

    void Build()
    {
        if (mesh == null) return;
        EnsureGrid();

        int nu = uResolution + 1, nv = vResolution + 1;
        var inner = new Vector3[nu * nv];
        var innerN = new Vector3[nu * nv];
        var uv = new Vector2[nu * nv];
        Vector3 axis = new Vector3(0, height * 0.45f, 0);

        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                float u = i / (float)uResolution, v = j / (float)vResolution;
                Evaluate(u, v, out Vector3 P, out Vector3 du, out Vector3 dv);
                Vector3 n = Vector3.Cross(du, dv).normalized;
                Vector3 toAxis = new Vector3(axis.x - P.x, axis.y - P.y, 0);
                if (Vector3.Dot(n, toAxis) < 0) n = -n;
                // 다리 끝(바닥)과 앞뒤 가장자리로 갈수록 노이즈를 줄여 바닥·테두리가 깔끔하게
                float fade = Mathf.Clamp01(Mathf.Min(P.y, 1.2f) / 1.2f);
                P += n * Noise(P) * noiseAmplitude * fade;
                int k = j * nu + i;
                inner[k] = P; innerN[k] = n;
                uv[k] = new Vector2(u * uvTiling.x, v * uvTiling.y);
            }

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        var wantN = new List<Vector3>();

        // 안쪽 면
        int baseIn = verts.Count;
        verts.AddRange(inner); uvs.AddRange(uv);
        // 바깥 면: 안쪽 면을 normal 반대(바깥)로 두께만큼 띄움
        int baseOut = verts.Count;
        for (int k = 0; k < inner.Length; k++)
        {
            verts.Add(inner[k] - innerN[k] * thickness);
            uvs.Add(uv[k] + new Vector2(0.37f, 0.21f));
        }
        for (int j = 0; j < vResolution; j++)
            for (int i = 0; i < uResolution; i++)
            {
                int a = j * nu + i, b = a + 1, c = a + nu, d = c + 1;
                Vector3 nIn = innerN[a];
                AddQuad(verts, tris, baseIn + a, baseIn + b, baseIn + d, baseIn + c, nIn);
                AddQuad(verts, tris, baseOut + a, baseOut + b, baseOut + d, baseOut + c, -nIn);
            }

        // 앞(v=0)과 뒤(v=1) 테두리
        for (int side = 0; side < 2; side++)
        {
            int j = side == 0 ? 0 : vResolution;
            Vector3 outward = side == 0 ? Vector3.back : Vector3.forward;
            for (int i = 0; i < uResolution; i++)
            {
                int a = j * nu + i, b = a + 1;
                Vector3 p0 = inner[a], p1 = inner[b];
                Vector3 q0 = verts[baseOut + a], q1 = verts[baseOut + b];
                int s0 = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(q1); verts.Add(q0);
                float u0 = i / (float)uResolution * uvTiling.x, u1 = (i + 1) / (float)uResolution * uvTiling.x;
                uvs.Add(new Vector2(u0, 0)); uvs.Add(new Vector2(u1, 0)); uvs.Add(new Vector2(u1, 0.25f)); uvs.Add(new Vector2(u0, 0.25f));
                AddQuad(verts, tris, s0, s0 + 1, s0 + 2, s0 + 3, outward);
            }
        }

        mesh.Clear();
        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    // 사각형 a-b-c-d 를 삼각형 2개로
    static void AddQuad(List<Vector3> v, List<int> t, int a, int b, int c, int d, Vector3 want)
    {
        Vector3 geo = Vector3.Cross(v[b] - v[a], v[c] - v[a]);   // Unity 규칙: 이 방향이 앞면
        if (Vector3.Dot(geo, want) >= 0) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
        else                             { t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c); }
    }
}

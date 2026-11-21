using System.Collections.Generic;
using UnityEngine;

// 동굴 입구의 아치를 "베지어 곡면"으로 만든다.
// - 가로(u) 7개 × 깊이(v) 4개 제어점 격자 = 가로로 3차 베지어 2조각(왼쪽/오른쪽 반 아치, 가운데 점 공유) × 깊이로 3차 베지어 1조각
// - 곡면 위 점 P(u,v) = Σ Σ B_i(u) B_j(v) · 제어점[i,j]   (B = 3차 번스타인 다항식)
// - normal은 편미분 ∂P/∂u × ∂P/∂v 로 직접 계산
// - 표면에 Perlin 노이즈를 normal 방향으로 더해 울퉁불퉁한 바위 느낌을 내고
// - 안쪽 면 + 두께만큼 띄운 바깥 면 + 앞/뒤 테두리 면으로 두께 있는 아치를 만든다.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_ArchSurfaceMesh : MonoBehaviour
{
    [Header("아치 크기 (제어점 격자를 자동으로 만들 때 사용)")]
    [SerializeField] float halfWidth = 4f;     // 바닥에서 아치 다리 사이 거리의 절반
    [SerializeField] float height = 6f;        // 바닥에서 아치 꼭대기까지
    [SerializeField] float depth = 3f;         // 입구 터널의 깊이 (Z)
    [SerializeField] float middleBulge = 0.35f;// 깊이 방향 가운데 두 줄을 바깥으로 부풀리는 정도

    [Header("해상도")]
    [SerializeField, Range(4, 128)] int uResolution = 48;   // 아치를 따라
    [SerializeField, Range(2, 64)] int vResolution = 12;    // 깊이를 따라

    [Header("바위 표면")]
    [SerializeField] float thickness = 0.7f;
    [SerializeField] float noiseAmplitude = 0.28f;
    [SerializeField] float noiseScale = 0.9f;
    [SerializeField] int noiseSeed = 7;

    [Header("UV")]
    [SerializeField] Vector2 uvTiling = new Vector2(4f, 1.5f);

    // 제어점 격자 [u 7개, v 4개] — 비어 있으면 위 크기 값으로 자동 생성
    [SerializeField] Vector3[] controlGrid = new Vector3[0];
    const int CU = 7, CV = 4;

    Mesh mesh;
    bool dirty = true;

    void OnEnable()
    {
        mesh = new Mesh { name = "Final_ArchSurface" };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Build();          // 활성화되는 즉시 만든다 (편집 모드에서는 Update가 바로 불리지 않을 수 있음)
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
        // 반 아치 하나를 3차 베지어로: 1/4 타원 근사. k ≈ 0.5523 은 원을 베지어로 근사할 때 쓰는 값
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
                if (middle && i != 0 && i != CU - 1)                 // 다리(바닥 점)는 그대로 두고 위쪽만 부풀림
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

    // u: 0~1 (아치 왼쪽 다리 → 꼭대기 → 오른쪽 다리), v: 0~1 (앞 → 뒤)
    void Evaluate(float u, float v, out Vector3 P, out Vector3 dPdu, out Vector3 dPdv)
    {
        // 가로는 2조각: u<0.5 는 제어점 0~3, u≥0.5 는 제어점 3~6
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
                dPdu += dbu[i] * bv[j] * c * 2f;   // lu = 2u 이므로 연쇄 법칙으로 ×2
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
        Vector3 axis = new Vector3(0, height * 0.45f, 0);   // 아치 안쪽 중심 근처: 안쪽 normal 방향 판단용

        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                float u = i / (float)uResolution, v = j / (float)vResolution;
                Evaluate(u, v, out Vector3 P, out Vector3 du, out Vector3 dv);
                Vector3 n = Vector3.Cross(du, dv).normalized;
                Vector3 toAxis = new Vector3(axis.x - P.x, axis.y - P.y, 0);
                if (Vector3.Dot(n, toAxis) < 0) n = -n;          // 안쪽 면 normal은 터널 안쪽을 향하게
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
        var wantN = new List<Vector3>();   // 삼각형이 향해야 할 방향 (감는 순서 맞추기용)

        // ① 안쪽 면
        int baseIn = verts.Count;
        verts.AddRange(inner); uvs.AddRange(uv);
        // ② 바깥 면: 안쪽 면을 normal 반대(바깥)로 두께만큼 띄움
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

        // ③ 앞(v=0)과 뒤(v=1) 테두리: 안쪽 가장자리와 바깥 가장자리를 잇는 띠 (모서리가 각지도록 정점을 새로 만듦)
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
        mesh.RecalculateNormals();   // 노이즈로 휜 표면의 최종 normal (같은 면 안에서는 정점을 공유하므로 부드럽게)
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    // 사각형 a-b-c-d 를 삼각형 2개로. 원하는 normal 방향(want)을 보고 감는 순서를 정한다.
    static void AddQuad(List<Vector3> v, List<int> t, int a, int b, int c, int d, Vector3 want)
    {
        Vector3 geo = Vector3.Cross(v[b] - v[a], v[c] - v[a]);   // Unity 규칙: 이 방향이 앞면
        if (Vector3.Dot(geo, want) >= 0) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
        else                             { t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c); }
    }
}

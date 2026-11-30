using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 동굴 바깥의 산과 둘레 언덕을 코드로 만든다.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Final_MountainMesh : MonoBehaviour
{
    public enum Mode { Mountain, Surround, Ceiling, BackWall }
    public Mode mode = Mode.Mountain;
    public int seed = 7;
    public float groundY = -0.8f;

    [Header("Mountain (동굴을 덮는 산)")]
    public float coreHalfWidth = 22f;
    public float coreBackZ = 46f;
    public float coverHeight = 21f;
    public float frontZ = -8.3f;
    public float frontEdgeHeight = 16.4f;
    public float facadeHalfWidth = 24f;   // 입구 벽 폭 절반
    public float entranceHalfWidth = 9f;
    public float baseHeight = 24f, noiseHeight = 16f, falloff = 24f;
    public Vector2 mountainX = new Vector2(-75f, 75f);
    public float mountainBackZ = 100f;
    [Range(10, 120)] public int columns = 60;   // x 방향 칸 수
    [Range(1, 10)] public int skirtRows = 5;

    [Header("Surround (둘레 언덕)")]
    public Vector2 flatX = new Vector2(-70f, 70f);
    public Vector2 flatZ = new Vector2(-88f, 58f);
    public float surroundExtent = 300f, surroundCell = 7.5f;
    public float surroundHeight = 55f, surroundRamp = 170f;

    [Header("Cave (동굴 안쪽 천장·뒷벽)")]
    public float caveHalfWidth = 15.4f;
    public Vector2 caveZ = new Vector2(-8.6f, 41.6f);
    public float ceilingY = 15.2f;
    public float wallDrop = 5.5f;   // 벽 쪽으로 갈수록 천장이 내려오는 높이
    public float caveRough = 1.8f;
    public float caveCell = 1.4f;

    Mesh mesh;
    readonly List<Vector3> V = new List<Vector3>();
    readonly List<Vector3> N = new List<Vector3>();
    readonly List<Vector2> UV = new List<Vector2>();
    readonly List<int> T = new List<int>();

    void OnEnable()
    {
        mesh = new Mesh { name = "Final_Mountain_" + mode, indexFormat = IndexFormat.UInt32 };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Build();
        var mc = GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = mesh;
    }

    void OnValidate() { if (mesh != null) Build(); }

    float Fbm(float x, float z, float freq, int octaves)
    {
        float sum = 0f, norm = 0f, amp = 1f, f = freq;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Mathf.PerlinNoise(x * f + seed * 17.31f + 100f, z * f + seed * 9.13f + 100f);
            norm += amp; amp *= 0.5f; f *= 2.03f;
        }
        return sum / norm;
    }

    // 1 - |2n-1| : 능선처럼 뾰족한 노이즈
    float Ridge(float x, float z, float freq)
    {
        float r = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * freq + seed * 3.7f + 50f, z * freq + seed * 5.3f + 50f) - 1f);
        return r * r;
    }

    static float Peak(float x, float z, float px, float pz, float radius, float height)
    {
        float dx = x - px, dz = z - pz;
        return height * Mathf.Exp(-(dx * dx + dz * dz) / (radius * radius));
    }

    public float SurroundHeight(float x, float z)
    {
        float ex = Mathf.Max(0f, Mathf.Max(flatX.x - x, x - flatX.y));
        float ez = Mathf.Max(0f, Mathf.Max(flatZ.x - z, z - flatZ.y));
        float e = Mathf.Sqrt(ex * ex + ez * ez);   // 평지 직사각형에서 떨어진 거리
        float y = groundY - 0.12f;
        if (e <= 0f) return y;
        float k = Mathf.Pow(Mathf.SmoothStep(0f, 1f, e / surroundRamp), 1.3f);
        float shape = 0.55f + 0.6f * Fbm(x, z, 0.012f, 4) + 0.35f * Ridge(x, z, 0.02f);
        return y + surroundHeight * k * shape + 2.5f * Mathf.Clamp01(e / 20f) * Fbm(x, z, 0.08f, 2);
    }

    public float MountainHeight(float x, float z)
    {
        float dx = Mathf.Max(0f, Mathf.Abs(x) - coreHalfWidth);
        float dz = Mathf.Max(0f, z - coreBackZ);
        float d = Mathf.Sqrt(dx * dx + dz * dz);   // 산 중심부에서 떨어진 거리
        float f = Mathf.Exp(-(d / falloff) * (d / falloff));   // 멀어질수록 낮아짐
        float h = (baseHeight + noiseHeight * (0.6f * Fbm(x, z, 0.035f, 4) + 0.6f * Ridge(x, z, 0.05f))) * f;
        // 봉우리 몇 개
        h += Peak(x, z, -10f, 14f, 9f, 12f) + Peak(x, z, 10f, 8f, 10f, 15f) + Peak(x, z, 2f, 32f, 11f, 12f)
           + Peak(x, z, -27f, 6f, 8f, 8f) + Peak(x, z, 29f, 3f, 8f, 7f);
        float y = groundY + h;
        if (Mathf.Abs(x) <= coreHalfWidth - 0.5f && z <= coreBackZ - 1.5f) y = Mathf.Max(y, coverHeight);   // 동굴 상자는 반드시 덮기
        return Mathf.Max(y, SurroundHeight(x, z));
    }

    // 입구 벽 뒤에 숨는 앞 가장자리 높이
    float FrontEdgeHeight(float x)
    {
        float ax = Mathf.Abs(x);
        float y = groundY + (frontEdgeHeight - groundY) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(facadeHalfWidth, 62f, ax)));
        if (ax <= facadeHalfWidth) y -= 0.4f * Fbm(x, 0f, 0.3f, 1);
        return Mathf.Min(y, MountainHeight(x, frontZ + 1f));
    }

    void Build()
    {
        V.Clear(); N.Clear(); UV.Clear(); T.Clear();
        if (mode == Mode.Mountain) BuildMountain();
        else if (mode == Mode.Surround) BuildSurround();
        else if (mode == Mode.Ceiling) BuildCeiling();
        else BuildBackWall();
        mesh.Clear();
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetTriangles(T, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    void BuildMountain()
    {
        float cell = (mountainX.y - mountainX.x) / columns;
        var xs = new List<float>();
        for (float x = mountainX.x; x <= mountainX.y + 0.01f; x += cell) xs.Add(x);
        // 앞 가장자리 바로 뒤에 한 줄 더
        var zs = new List<float> { frontZ, frontZ + 0.7f };
        for (float z = frontZ + 2.5f; z <= mountainBackZ + 0.01f; z += cell) zs.Add(z);

        var grid = new Vector3[xs.Count, zs.Count];
        for (int i = 0; i < xs.Count; i++)
            for (int j = 0; j < zs.Count; j++)
            {
                float x = xs[i], z = zs[j];
                // 안쪽 격자점은 살짝 흔들어 격자 무늬가 덜 보이게
                if (j >= 2 && i > 0 && i < xs.Count - 1) { x += (Fbm(x, z, 0.9f, 1) - 0.5f) * cell * 0.6f; z += (Fbm(z, x, 0.9f, 1) - 0.5f) * cell * 0.6f; }
                float y = j == 0 ? FrontEdgeHeight(x) : MountainHeight(x, z);
                grid[i, j] = new Vector3(x, y, z);
            }
        Grid(grid, xs.Count, zs.Count);

        // 앞 절벽(skirt): 입구 구멍 바깥쪽에서 앞 가장자리를 땅까지 막음
        for (int i = 0; i < xs.Count - 1; i++)
        {
            Vector3 a = grid[i, 0], b = grid[i + 1, 0];
            if (Mathf.Min(Mathf.Abs(a.x), Mathf.Abs(b.x)) < entranceHalfWidth) continue;
            for (int r = 0; r < skirtRows; r++)
            {
                float t0 = (float)r / skirtRows, t1 = (float)(r + 1) / skirtRows;
                Quad(SkirtPoint(a, t0), SkirtPoint(b, t0), SkirtPoint(b, t1), SkirtPoint(a, t1), Vector3.back);
            }
        }
    }

    // 앞 가장자리에서 땅까지 내려가는 절벽 (t: 0 위 ~ 1 아래)
    Vector3 SkirtPoint(Vector3 top, float t)
    {
        if (t <= 0f) return top;
        float ax = Mathf.Abs(top.x);
        float outside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(facadeHalfWidth, facadeHalfWidth + 8f, ax));
        float outward = 0.1f + 5f * outside;
        float y = Mathf.Lerp(top.y, groundY - 0.3f, t);
        float bump = t < 1f ? (Fbm(top.x * 0.6f, y * 0.6f + 11f, 0.35f, 3) - 0.35f) * 4f * outside : 0f;
        return new Vector3(top.x, y, frontZ - outward * Mathf.Sqrt(t) - Mathf.Max(0f, bump));
    }

    void BuildSurround()
    {
        int n = Mathf.CeilToInt(2f * surroundExtent / surroundCell);
        var grid = new Vector3[n + 1, n + 1];
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n; j++)
            {
                float x = -surroundExtent + i * surroundCell, z = -surroundExtent + j * surroundCell;
                if (i > 0 && i < n && j > 0 && j < n) { x += (Fbm(x, z, 0.5f, 1) - 0.5f) * surroundCell * 0.5f; z += (Fbm(z, x, 0.5f, 1) - 0.5f) * surroundCell * 0.5f; }
                grid[i, j] = new Vector3(x, SurroundHeight(x, z), z);
            }
        Grid(grid, n + 1, n + 1);
    }

    // 천장: 가운데가 높고 벽 쪽으로 둥글게 내려오는 아치 + 울퉁불퉁한 노이즈
    float CeilingHeight(float x, float z)
    {
        float u = Mathf.Clamp01(Mathf.Abs(x) / caveHalfWidth);
        float bumps = caveRough * (Fbm(x, z, 0.16f, 3) - 0.35f) + 1.2f * Ridge(x, z, 0.09f);
        return ceilingY - wallDrop * Mathf.Pow(u, 2.2f) - bumps;
    }

    void BuildCeiling()
    {
        int nx = Mathf.CeilToInt(2f * (caveHalfWidth + 1f) / caveCell), nz = Mathf.CeilToInt((caveZ.y - caveZ.x) / caveCell);
        var grid = new Vector3[nx + 1, nz + 1];
        for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
            {
                float x = -caveHalfWidth - 1f + i * caveCell, z = caveZ.x + j * caveCell;
                grid[i, j] = new Vector3(x, CeilingHeight(x, z), z);
            }
        Grid(grid, nx + 1, nz + 1, Vector3.down);
    }

    // 뒷벽: 모서리와 위쪽일수록 앞으로 튀어나와 상자 모서리를 둥글게 가림
    void BuildBackWall()
    {
        float top = ceilingY + 1f;
        int nx = Mathf.CeilToInt(2f * (caveHalfWidth + 1f) / caveCell), ny = Mathf.CeilToInt((top - groundY) / caveCell);
        var grid = new Vector3[nx + 1, ny + 1];
        for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= ny; j++)
            {
                float x = -caveHalfWidth - 1f + i * caveCell, y = groundY - 0.3f + j * caveCell;
                float u = Mathf.Clamp01(Mathf.Abs(x) / caveHalfWidth), v = Mathf.Clamp01((y - groundY) / (top - groundY));
                float bulge = 5f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, u)) + 4f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, v))
                            + caveRough * 1.4f * Fbm(x + 40f, y, 0.2f, 3);
                grid[i, j] = new Vector3(x, y, caveZ.y - bulge);
            }
        Grid(grid, nx + 1, ny + 1, Vector3.back);
    }

    void Grid(Vector3[,] g, int nx, int nz) { Grid(g, nx, nz, Vector3.up); }

    // 격자 칸마다 삼각형 2개. 대각선 방향을 번갈아 바꿔 무늬가 덜 반복되게
    void Grid(Vector3[,] g, int nx, int nz, Vector3 facing)
    {
        for (int i = 0; i < nx - 1; i++)
            for (int j = 0; j < nz - 1; j++)
            {
                Vector3 a = g[i, j], b = g[i + 1, j], c = g[i, j + 1], d = g[i + 1, j + 1];
                if (((i + j) & 1) == 0) { Tri(a, c, b, facing); Tri(b, c, d, facing); }
                else { Tri(a, c, d, facing); Tri(a, d, b, facing); }
            }
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing) { Tri(a, b, c, facing); Tri(a, c, d, facing); }

    // 정점 분할: 삼각형마다 정점 3개 + 면 normal
    void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (n.sqrMagnitude < 1e-10f) return;
        if (Vector3.Dot(n, facing) < 0f) { Vector3 tmp = b; b = c; c = tmp; n = -n; }
        n.Normalize();
        int s = V.Count;
        V.Add(a); V.Add(b); V.Add(c);
        N.Add(n); N.Add(n); N.Add(n);
        // UV: 윗면은 xz, 옆면은 xy
        bool flat = Mathf.Abs(n.y) > 0.5f;
        UV.Add(flat ? new Vector2(a.x, a.z) * 0.05f : new Vector2(a.x, a.y) * 0.05f);
        UV.Add(flat ? new Vector2(b.x, b.z) * 0.05f : new Vector2(b.x, b.y) * 0.05f);
        UV.Add(flat ? new Vector2(c.x, c.z) * 0.05f : new Vector2(c.x, c.y) * 0.05f);
        T.Add(s); T.Add(s + 1); T.Add(s + 2);
    }
}

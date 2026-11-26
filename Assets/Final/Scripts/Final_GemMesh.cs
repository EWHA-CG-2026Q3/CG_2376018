using System.Collections.Generic;
using UnityEngine;

// 면이 각지게 보이는 보석 모양 수정
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class Final_GemMesh : MonoBehaviour
{
    [Range(3, 16)] public int sides = 8;
    public float girdleRadius = 0.6f;
    public float girdleLow = 0.42f, girdleHigh = 0.54f;
    public float crownY = 0.78f, crownRadius = 0.32f;

    Mesh mesh;
    readonly List<Vector3> V = new List<Vector3>();
    readonly List<Vector3> N = new List<Vector3>();
    readonly List<Vector2> UV = new List<Vector2>();

    void OnEnable()
    {
        mesh = new Mesh { name = "Final_Gem" };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Build();
    }

    void OnValidate() { if (mesh != null) Build(); }

    Vector3 Ring(float y, float r, float a) => new Vector3(0.5f + Mathf.Cos(a) * r, y, 0.5f + Mathf.Sin(a) * r);

    void Build()
    {
        V.Clear(); N.Clear(); UV.Clear();
        Vector3 bottom = new Vector3(0.5f, 0f, 0.5f), top = new Vector3(0.5f, 1f, 0.5f);
        float step = Mathf.PI * 2f / sides;
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * step, a1 = a0 + step, am = a0 + step * 0.5f;
            Vector3 lo0 = Ring(girdleLow, girdleRadius, a0), lo1 = Ring(girdleLow, girdleRadius, a1);
            Vector3 hi0 = Ring(girdleHigh, girdleRadius, a0), hi1 = Ring(girdleHigh, girdleRadius, a1);
            Vector3 cr = Ring(crownY, crownRadius, am);
            Vector3 crPrev = Ring(crownY, crownRadius, am - step);

            Tri(bottom, lo1, lo0);
            Tri(lo0, lo1, hi1); Tri(lo0, hi1, hi0);
            Tri(hi0, hi1, cr);
            Tri(hi0, cr, crPrev);
            Tri(cr, top, crPrev);
        }
        mesh.Clear();
        mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV);
        var t = new int[V.Count];
        for (int i = 0; i < t.Length; i++) t[i] = i;
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
    }

    void Tri(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 n = Vector3.Cross(b - a, c - a).normalized;
        Vector3 center = new Vector3(0.5f, (a.y + b.y + c.y) / 3f, 0.5f);
        if (Vector3.Dot(n, (a + b + c) / 3f - center) < 0f) { Vector3 tmp = b; b = c; c = tmp; n = -n; }
        foreach (var p in new[] { a, b, c })
        {
            V.Add(p); N.Add(n);
            UV.Add(new Vector2(Mathf.Atan2(p.z - 0.5f, p.x - 0.5f) / (Mathf.PI * 2f) + 0.5f, p.y));
        }
    }
}

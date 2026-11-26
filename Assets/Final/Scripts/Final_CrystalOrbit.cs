using UnityEngine;

// 중앙 수정 둘레를 도는 작은 수정들
[ExecuteAlways]
public class Final_CrystalOrbit : MonoBehaviour
{
    public Transform center;
    public Vector3 centerLocal = new Vector3(0.5f, 0.5f, 0.5f);
    public float radius = 2.4f;
    public float height = 1.2f;
    public float tilt = 14f;
    public float orbitSpeed = 18f;
    public float spinSpeed = 70f;
    public float bobAmount = 0.25f, bobSpeed = 1.3f;
    public Vector3 size = new Vector3(0.35f, 0.7f, 0.35f);
    [Range(0, 0.5f)] public float pulse = 0.15f;

    void Update()
    {
        if (center == null) return;
        float time = Application.isPlaying ? Time.time : 0f;
        Vector3 c = center.TransformPoint(centerLocal);
        int n = transform.childCount;
        for (int i = 0; i < n; i++)
            Apply(transform.GetChild(i), OrbitMatrix(c, time, i, n));
    }

    Matrix4x4 OrbitMatrix(Vector3 c, float time, int i, int n)
    {
        float phase = i * Mathf.PI * 2f / n;
        float angle = orbitSpeed * time + phase * Mathf.Rad2Deg;
        float bob = Mathf.Sin(time * bobSpeed + phase) * bobAmount;
        float s = 1f + Mathf.Sin(time * 2f + phase * 3f) * pulse;

        Matrix4x4 orbit = Matrix4x4.Translate(c)
                        * Matrix4x4.Rotate(Quaternion.Euler(tilt, 0f, 0f))
                        * Matrix4x4.Rotate(Quaternion.Euler(0f, angle, 0f))
                        * Matrix4x4.Translate(new Vector3(radius, height + bob, 0f));
        Matrix4x4 self = Matrix4x4.Rotate(Quaternion.Euler(0f, spinSpeed * time + i * 40f, 18f))
                       * Matrix4x4.Scale(size * s)
                       * Matrix4x4.Translate(-centerLocal);
        return orbit * self;
    }

    static void Apply(Transform t, Matrix4x4 m)
    {
        t.SetPositionAndRotation(m.GetColumn(3), m.rotation);
        t.localScale = m.lossyScale;
    }
}

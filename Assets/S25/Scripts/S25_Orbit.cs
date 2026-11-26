using UnityEngine;

// 중심점 둘레를 돌며 위아래로 떠다니는 물체 (Baked 프로브에 담기지 않는 움직이는 물체)
public class S25_Orbit : MonoBehaviour
{
    public Vector3 center = new Vector3(0f, 1.2f, 0f);
    public float radius = 2.5f;
    public float speed = 40f;
    public float bob = 0.3f;

    void Update()
    {
        float a = Time.time * speed * Mathf.Deg2Rad;
        transform.position = center + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(Time.time * 2f) * bob, Mathf.Sin(a) * radius);
        transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
    }
}

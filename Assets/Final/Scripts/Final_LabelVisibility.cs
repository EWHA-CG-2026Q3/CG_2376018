using UnityEngine;
using UnityEngine.InputSystem;
using System.Reflection;

// 벽 너머나 너무 먼 이름표는 숨김 (FinalLabel 컴포넌트를 켜고 끔)
public class Final_LabelVisibility : MonoBehaviour
{
    [SerializeField] float alwaysShowDistance = 12f;
    [SerializeField] float maxDistance = 40f;
    [SerializeField] float checkInterval = 0.2f;

    FinalLabel[] labels;
    Vector3[] points;
    float timer;

    void Start()
    {
        labels = FindObjectsByType<FinalLabel>(FindObjectsSortMode.None);
        points = new Vector3[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            var offset = (Vector3)typeof(FinalLabel)
                .GetField("offset", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(labels[i]);
            points[i] = labels[i].transform.position + offset;
        }
    }

    void Update()
    {
        // 켜진 이름표가 하나도 없으면 L 키를 FinalLabel 대신 받음
        if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame && !AnyEnabled())
        {
            var f = typeof(FinalLabel).GetField("show", BindingFlags.NonPublic | BindingFlags.Static);
            f.SetValue(null, !(bool)f.GetValue(null));
        }

        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = checkInterval;

        Vector3 eye = transform.position;
        for (int i = 0; i < labels.Length; i++)
        {
            Vector3 d = points[i] - eye;
            float dist = d.magnitude;
            bool blocked = dist > maxDistance || dist > alwaysShowDistance
                && Physics.Raycast(eye, d / dist, dist - 0.5f, ~0, QueryTriggerInteraction.Ignore);
            labels[i].enabled = !blocked;
        }
    }

    bool AnyEnabled()
    {
        foreach (var l in labels) if (l.enabled) return true;
        return false;
    }
}

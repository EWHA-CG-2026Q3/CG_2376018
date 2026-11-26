using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// 이 물체를 클릭하면 맞은 지점(월드 좌표)을 OnClick 으로 보낸다
[RequireComponent(typeof(Collider))]
public class S25_Trigger_OnClickPoint : MonoBehaviour
{
    public UnityEvent<Vector3> OnClick;

    Collider myCollider;

    void Awake()
    {
        myCollider = GetComponent<Collider>();
    }

    void Update()
    {
        if (Pointer.current == null || !Pointer.current.press.wasPressedThisFrame) return;

        Ray ray = Camera.main.ScreenPointToRay(Pointer.current.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f)) return;
        if (hit.collider != myCollider) return;

        OnClick?.Invoke(hit.point);
    }
}

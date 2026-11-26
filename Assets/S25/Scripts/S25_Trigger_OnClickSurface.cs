using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// 바닥을 클릭하면 맞은 지점을 OnClick 으로 보낸다
[RequireComponent(typeof(Collider))]
public class S25_Trigger_OnClickSurface : MonoBehaviour
{
    public UnityEvent<Vector3> OnClick;

    Collider myCollider;

    void Awake() { myCollider = GetComponent<Collider>(); }

    void Update()
    {
        if (Pointer.current == null || !Pointer.current.press.wasPressedThisFrame) return;
        if (RaycastSurface(out Vector3 point)) OnClick?.Invoke(point);
    }

    bool RaycastSurface(out Vector3 point)
    {
        point = Vector3.zero;
        Ray ray = Camera.main.ScreenPointToRay(Pointer.current.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f) || hit.collider != myCollider) return false;
        point = hit.point;
        return true;
    }
}

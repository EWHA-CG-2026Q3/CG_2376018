using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// 바닥을 누른 채 끌면 spacing 만큼 움직일 때마다 OnDrag, 손을 떼면 OnDragEnd
[RequireComponent(typeof(Collider))]
public class S25_Trigger_OnDragSurface : MonoBehaviour
{
    public UnityEvent<Vector3> OnDrag;
    public UnityEvent OnDragEnd;
    public float spacing = 0.15f;

    Collider myCollider;
    bool dragging;
    Vector3 lastPoint;

    void Awake() { myCollider = GetComponent<Collider>(); }

    void Update()
    {
        var pointer = Pointer.current;
        if (pointer == null) return;

        if (pointer.press.isPressed && Hit(pointer, out Vector3 p))
        {
            if (!dragging || Vector3.Distance(p, lastPoint) >= spacing)
            {
                dragging = true;
                lastPoint = p;
                OnDrag?.Invoke(p);
            }
        }
        else if (dragging && !pointer.press.isPressed)
        {
            dragging = false;
            OnDragEnd?.Invoke();
        }
    }

    bool Hit(Pointer pointer, out Vector3 point)
    {
        point = Vector3.zero;
        Ray ray = Camera.main.ScreenPointToRay(pointer.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f) || hit.collider != myCollider) return false;
        point = hit.point;
        return true;
    }
}

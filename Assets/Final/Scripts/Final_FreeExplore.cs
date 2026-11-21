using UnityEngine;
using UnityEngine.InputSystem;

// 자유 탐험 모드: Tab 으로 경로 모드(Final_CameraRail) ↔ 자유 탐험을 바꾼다.
//   W/A/S/D : 앞/왼쪽/뒤/오른쪽     Q/E : 아래/위     Shift : 빠르게
//   마우스 : 둘러보기 (커서 고정)     Esc : 커서 풀기 (화면 클릭하면 다시 고정)
// - 벽·바위를 뚫지 않도록 SphereCast 로 앞을 확인하고, 부딪히면 벽면을 따라 미끄러지게 함
// - 동굴 영역(boundsMin~boundsMax) 밖으로는 나가지 않음
// - 경로 모드로 돌아갈 때는 지금 위치에서 가장 가까운 경로 지점으로 이어서 감
[RequireComponent(typeof(Camera))]
public class Final_FreeExplore : MonoBehaviour
{
    public Final_CameraRail rail;

    [Header("이동")]
    public float moveSpeed = 3f;
    public float fastMultiplier = 2.5f;
    public float acceleration = 8f;
    public float collisionRadius = 0.45f;     // 카메라를 이 반지름의 공으로 보고 충돌 검사
    public Vector3 boundsMin = new Vector3(-15f, 0.6f, -32f);
    public Vector3 boundsMax = new Vector3(15f, 14f, 40f);

    [Header("시선")]
    public float mouseSensitivity = 0.12f;    // 도/픽셀
    public float maxPitch = 80f;

    public bool IsActive { get; private set; }

    float yaw, pitch;
    Vector3 velocity;

    void Start()
    {
        if (rail == null) rail = GetComponent<Final_CameraRail>();
        SyncMeshColliders();
    }

    // 코드로 만드는 메시(아치 등)는 Play 할 때마다 새로 만들어지므로, MeshCollider 가 지금 메시를 쓰도록 맞춰 줌
    static void SyncMeshColliders()
    {
        foreach (var mc in FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
        {
            var mf = mc.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mc.sharedMesh != mf.sharedMesh) mc.sharedMesh = mf.sharedMesh;
        }
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null) return;

        if (kb.tabKey.wasPressedThisFrame) SetActive(!IsActive);
        if (!IsActive) return;

        // 커서: Esc 로 풀고, 화면을 클릭하면 다시 고정
        if (kb.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

        // ── 시선 ──
        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 d = mouse.delta.ReadValue();
            yaw += d.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - d.y * mouseSensitivity, -maxPitch, maxPitch);
        }
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        // ── 이동: 바라보는 방향 기준 (앞/뒤는 수평으로만 → 위를 보고 걸어도 하늘로 날아가지 않음) ──
        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        Vector3 input = Vector3.zero;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input += forward;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input -= forward;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input += right;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input -= right;
        if (kb.eKey.isPressed) input += Vector3.up;
        if (kb.qKey.isPressed) input -= Vector3.up;
        if (input.sqrMagnitude > 1f) input.Normalize();
        bool fast = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        Vector3 targetVel = input * moveSpeed * (fast ? fastMultiplier : 1f);
        velocity = Vector3.Lerp(velocity, targetVel, 1f - Mathf.Exp(-acceleration * Time.deltaTime));

        transform.position = MoveWithCollision(transform.position, velocity * Time.deltaTime);
    }

    // 이동하려는 방향으로 공을 쏴서(SphereCast) 막히면 벽면 방향 성분을 빼고 미끄러짐. 최대 3번 반복
    Vector3 MoveWithCollision(Vector3 pos, Vector3 delta)
    {
        for (int i = 0; i < 3 && delta.sqrMagnitude > 1e-8f; i++)
        {
            float dist = delta.magnitude;
            Vector3 dir = delta / dist;
            if (Physics.SphereCast(pos, collisionRadius, dir, out RaycastHit hit, dist + 0.02f, ~0, QueryTriggerInteraction.Ignore))
            {
                float allowed = Mathf.Max(0f, hit.distance - 0.02f);
                pos += dir * allowed;
                Vector3 remain = delta - dir * allowed;
                delta = remain - Vector3.Dot(remain, hit.normal) * hit.normal;   // 벽면을 따라 미끄러지는 성분만 남김
            }
            else { pos += delta; delta = Vector3.zero; }
        }
        pos.x = Mathf.Clamp(pos.x, boundsMin.x, boundsMax.x);
        pos.y = Mathf.Clamp(pos.y, boundsMin.y, boundsMax.y);
        pos.z = Mathf.Clamp(pos.z, boundsMin.z, boundsMax.z);
        return pos;
    }

    void SetActive(bool on)
    {
        IsActive = on;
        velocity = Vector3.zero;
        if (on)
        {
            Vector3 e = transform.rotation.eulerAngles;   // 지금 보던 방향에서 이어서 시작
            yaw = e.y; pitch = e.x > 180f ? e.x - 360f : e.x;
            if (rail) rail.enabled = false;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (rail) { rail.SnapToNearest(transform.position); rail.enabled = true; }
        }
    }

    void OnDisable()
    {
        if (IsActive) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }

    void OnGUI()
    {
        if (!IsActive) return;
        GUI.color = new Color(1f, 1f, 1f, 0.75f);
        GUI.Label(new Rect(16, Screen.height - 64, 1000, 60),
            "[자유 탐험]  W/A/S/D 이동   Q/E 아래/위   Shift 빠르게   마우스 둘러보기   Esc 커서 풀기   Tab 경로 모드로");
    }
}

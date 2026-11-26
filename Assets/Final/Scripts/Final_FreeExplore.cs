using UnityEngine;
using UnityEngine.InputSystem;

// 자유 탐험 (Tab, WASD + 마우스)
[RequireComponent(typeof(Camera))]
public class Final_FreeExplore : MonoBehaviour
{
    public Final_CameraRail rail;

    [Header("이동")]
    public float moveSpeed = 3f;
    public float fastMultiplier = 2.5f;
    public float acceleration = 8f;
    public float collisionRadius = 0.45f;
    public Vector3 boundsMin = new Vector3(-40f, 0.6f, -85f);
    public Vector3 boundsMax = new Vector3(40f, 20f, 40f);

    [Header("시선")]
    public float mouseSensitivity = 0.12f;   // 도/픽셀
    public float maxPitch = 80f;

    public bool IsActive { get; private set; }

    float yaw, pitch;
    Vector3 velocity;
    SphereCollider probe;

    void Start()
    {
        if (rail == null) rail = GetComponent<Final_CameraRail>();
        SyncMeshColliders();
        Physics.queriesHitBackfaces = true;   // 벽 뒷면도 막기
    }

    // Play 때 새로 만든 메시를 콜라이더에 다시 연결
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

        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 d = mouse.delta.ReadValue();
            yaw += d.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - d.y * mouseSensitivity, -maxPitch, maxPitch);
        }
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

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

    // 이동하려는 방향으로 공을 쏴서(SphereCast) 막히면 벽면 방향 성분을 빼고 미끄러짐
    Vector3 MoveWithCollision(Vector3 pos, Vector3 delta)
    {
        pos = PushOut(pos);
        for (int i = 0; i < 3 && delta.sqrMagnitude > 1e-8f; i++)
        {
            float dist = delta.magnitude;
            Vector3 dir = delta / dist;
            if (Physics.SphereCast(pos, collisionRadius, dir, out RaycastHit hit, dist + 0.02f, ~0, QueryTriggerInteraction.Ignore))
            {
                float allowed = Mathf.Max(0f, hit.distance - 0.02f);
                pos += dir * allowed;
                Vector3 remain = delta - dir * allowed;
                delta = remain - Vector3.Dot(remain, hit.normal) * hit.normal;
            }
            else { pos += delta; delta = Vector3.zero; }
        }
        pos.x = Mathf.Clamp(pos.x, boundsMin.x, boundsMax.x);
        pos.y = Mathf.Clamp(pos.y, boundsMin.y, boundsMax.y);
        pos.z = Mathf.Clamp(pos.z, boundsMin.z, boundsMax.z);
        return PushOut(pos);
    }

    // CameraRail 에서 A/D 로 호출
    public void SetMode(bool on) { if (on != IsActive) SetActive(on); }

    // 벽에 파고들었으면 밖으로 밀어냄
    Vector3 PushOut(Vector3 pos)
    {
        if (probe == null)
        {
            var g = new GameObject("CollisionProbe") { hideFlags = HideFlags.HideAndDontSave };
            probe = g.AddComponent<SphereCollider>();
            probe.isTrigger = true;
        }
        probe.radius = collisionRadius;
        for (int k = 0; k < 3; k++)
        {
            bool moved = false;
            foreach (var c in Physics.OverlapSphere(pos, collisionRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Physics.ComputePenetration(probe, pos, Quaternion.identity, c, c.transform.position, c.transform.rotation, out Vector3 d, out float depth))
                {
                    pos += d * (depth + 0.01f);
                    moved = true;
                }
            }
            if (!moved) break;
        }
        return pos;
    }

    void SetActive(bool on)
    {
        IsActive = on;
        velocity = Vector3.zero;
        if (on)
        {
            SyncMeshColliders();   // 바위 스크립트가 Start 에서 메시를 바꾸므로 다시 맞춤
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
        if (probe != null) Destroy(probe.gameObject);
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

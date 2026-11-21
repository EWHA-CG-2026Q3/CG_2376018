using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;

// 카메라가 Spline 곡선 경로 위를 움직이며, 구간마다 바라보는 대상을 부드럽게 바꾼다.
// 시연용으로 직접 조종할 수 있다 (기본: 직접 조종 모드)
//   W / ↑ : 경로를 따라 앞으로      S / ↓ : 뒤로
//   Shift : 빠르게                   마우스 오른쪽 버튼 + 드래그 : 둘러보기 (놓으면 원래 시선으로 돌아옴)
//   Space : 자동 재생 켜기/끄기 (영상 녹화용)     R : 처음 위치로
// - 위치: SplineContainer 곡선 위의 비율 t(0~1). 속도는 m/s 로 받아 곡선 길이로 나눠 t 증가량을 구함
//         → 경로가 길든 짧든 같은 속도로 움직임
// - 시선: (t, 대상) 키들 사이를 SmoothStep 으로 섞은 점을 바라봄. 출발 직후에는 진행 방향을 섞음
// - 편집 모드에서는 Preview T 슬라이더로 경로 위 아무 지점의 화면을 미리 볼 수 있다
[ExecuteAlways]
public class Final_CameraRail : MonoBehaviour
{
    [System.Serializable]
    public struct LookKey
    {
        [Range(0, 1)] public float t;   // 경로 위 비율
        public Transform target;        // 이 지점에서 바라볼 대상
    }

    [Header("경로")]
    public SplineContainer path;

    [Header("직접 조종")]
    public float moveSpeed = 1.6f;          // W/S 이동 속도 (m/s)
    public float fastMultiplier = 2.5f;     // Shift 를 누르면 곱해지는 배수
    public float acceleration = 4f;         // 키를 누르고 뗄 때 속도가 붙고 줄어드는 정도
    public float mouseLookSpeed = 0.15f;    // 마우스 둘러보기 감도 (도/픽셀)
    public float maxLookYaw = 70f, maxLookPitch = 40f;
    public float lookReturnSpeed = 3f;      // 마우스를 놓았을 때 원래 시선으로 돌아오는 속도

    [Header("자동 재생 (Space 로 켜고 끔)")]
    public bool startInAutoMode = false;
    public float duration = 40f;            // 자동 재생으로 처음→끝까지 걸리는 시간(초)

    [Header("시선")]
    public LookKey[] lookKeys;
    [Range(0, 1)] public float tangentLookAtStart = 0.6f;  // 출발 구간에서 진행 방향을 얼마나 섞을지
    public float tangentFadeT = 0.15f;                      // 이 t까지 진행 방향 비중이 0으로 줄어듦
    [Range(0, 1)] public float travelLookWeight = 0.6f;    // 경로 전체에서 "가는 방향"을 보는 비중 (대상만 보면 옆걸음처럼 느껴짐)
    public float travelLookEndT = 0.88f;                    // 이 t 이후로는 비중을 줄여 끝에서는 대상(포털)을 정면으로 봄
    public float rotationSmoothing = 4f;                    // Play 중 회전을 따라가는 속도

    [Header("편집 모드 미리보기")]
    [Range(0, 1)] public float previewT = 0f;

    // 지금 카메라가 바라보는 점 (Final_CameraAutoFocus가 초점 거리 계산에 사용)
    public Vector3 LookPoint { get; private set; }
    public float CurrentT => t;
    public bool AutoMode => autoMode;

    float t;              // 경로 위 현재 위치 (0~1)
    float velocity;       // 현재 속도 (m/s, 앞으로 +)
    bool autoMode;
    float lookYaw, lookPitch;
    float pathLength = 1f;

    void Start()
    {
        if (!Application.isPlaying || path == null) return;
        t = 0f; velocity = 0f; autoMode = startInAutoMode;
        pathLength = Mathf.Max(0.01f, path.CalculateLength());
        Apply(0f, true);
    }

    void Update()
    {
        if (path == null) return;
        if (!Application.isPlaying) { Apply(previewT, true); return; }

        var kb = Keyboard.current;
        var mouse = Mouse.current;

        // ── 모드 전환 / 리셋 ──
        if (kb != null)
        {
            if (kb.spaceKey.wasPressedThisFrame) autoMode = !autoMode;
            if (kb.hKey.wasPressedThisFrame) showHelp = !showHelp;   // OnGUI는 한 프레임에 여러 번 불리므로 키 확인은 여기서
            if (kb.rKey.wasPressedThisFrame) { t = 0f; velocity = 0f; lookYaw = lookPitch = 0f; autoMode = false; Apply(0f, true); return; }
        }

        // ── 앞뒤 이동 ──
        float input = 0f;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input -= 1f;
        }
        if (input != 0f) autoMode = false;   // 키를 누르면 바로 직접 조종으로

        float targetSpeed;
        if (autoMode)
        {
            // 자동 재생: 경로 양 끝에서는 천천히(ease in-out), 끝에 도착하면 멈춤
            float cruise = pathLength / Mathf.Max(1f, duration);
            float ease = Mathf.Lerp(0.25f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / 0.15f));
            targetSpeed = t >= 1f ? 0f : cruise * ease;
        }
        else
        {
            bool fast = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            targetSpeed = input * moveSpeed * (fast ? fastMultiplier : 1f);
        }
        velocity = Mathf.Lerp(velocity, targetSpeed, 1f - Mathf.Exp(-acceleration * Time.deltaTime));
        t = Mathf.Clamp01(t + velocity * Time.deltaTime / pathLength);
        if ((t <= 0f && velocity < 0f) || (t >= 1f && velocity > 0f)) velocity = 0f;

        // ── 마우스 둘러보기 (오른쪽 버튼 드래그) ──
        if (mouse != null && mouse.rightButton.isPressed)
        {
            Vector2 d = mouse.delta.ReadValue();
            lookYaw = Mathf.Clamp(lookYaw + d.x * mouseLookSpeed, -maxLookYaw, maxLookYaw);
            lookPitch = Mathf.Clamp(lookPitch - d.y * mouseLookSpeed, -maxLookPitch, maxLookPitch);
        }
        else
        {
            float k = 1f - Mathf.Exp(-lookReturnSpeed * Time.deltaTime);
            lookYaw = Mathf.Lerp(lookYaw, 0f, k);
            lookPitch = Mathf.Lerp(lookPitch, 0f, k);
        }

        Apply(t, false);
    }

    void Apply(float tt, bool snap)
    {
        Vector3 pos = path.EvaluatePosition(tt);
        Vector3 tangent = ((Vector3)path.EvaluateTangent(tt)).normalized;
        transform.position = pos;

        Vector3 lookPoint = LookPointAt(tt, pos);
        LookPoint = lookPoint;
        Vector3 dirToTarget = (lookPoint - pos).normalized;
        // 출발 직후에는 진행 방향을 섞어 줌 (뒤로 갈 때도 같은 방향을 보도록 tangent는 경로 앞쪽 기준)
        float wStart = tangentLookAtStart * (1f - Mathf.SmoothStep(0f, 1f, tt / Mathf.Max(0.0001f, tangentFadeT)));
        float wTravel = travelLookWeight * (1f - Mathf.SmoothStep(travelLookEndT, 1f, tt));
        float w = Mathf.Max(wStart, wTravel);
        Vector3 dir = Vector3.Slerp(dirToTarget, tangent, w);
        if (dir.sqrMagnitude < 1e-6f) return;

        Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
        // 마우스 둘러보기 오프셋: 시선 방향 기준으로 좌우(yaw) → 위아래(pitch)
        if (Application.isPlaying) want = want * Quaternion.Euler(lookPitch, lookYaw, 0f);
        transform.rotation = snap ? want
            : Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-rotationSmoothing * Time.deltaTime));
    }

    // 현재 t를 감싸는 두 키를 찾아 두 대상 위치를 부드럽게 섞음
    Vector3 LookPointAt(float tt, Vector3 fallbackFrom)
    {
        if (lookKeys == null || lookKeys.Length == 0) return fallbackFrom + transform.forward;
        if (tt <= lookKeys[0].t || lookKeys.Length == 1) return KeyPos(0, fallbackFrom);
        for (int i = 0; i < lookKeys.Length - 1; i++)
        {
            if (tt <= lookKeys[i + 1].t)
            {
                float k = Mathf.InverseLerp(lookKeys[i].t, lookKeys[i + 1].t, tt);
                return Vector3.Lerp(KeyPos(i, fallbackFrom), KeyPos(i + 1, fallbackFrom), Mathf.SmoothStep(0f, 1f, k));
            }
        }
        return KeyPos(lookKeys.Length - 1, fallbackFrom);
    }

    // 자유 탐험에서 돌아올 때: 지금 위치에서 가장 가까운 경로 지점부터 이어서 감 (회전은 부드럽게 따라감)
    public void SnapToNearest(Vector3 worldPos)
    {
        if (path == null) return;
        Vector3 local = path.transform.InverseTransformPoint(worldPos);
        UnityEngine.Splines.SplineUtility.GetNearestPoint(path.Spline, (Unity.Mathematics.float3)local, out _, out float nearestT);
        t = Mathf.Clamp01(nearestT);
        velocity = 0f; autoMode = false; lookYaw = lookPitch = 0f;
    }

    Vector3 KeyPos(int i, Vector3 fallback) => lookKeys[i].target ? lookKeys[i].target.position : fallback + transform.forward;

    // 화면 왼쪽 아래 조작 안내 (시연할 때 보는 사람도 알 수 있게). H 키로 숨기기
    bool showHelp = true;
    void OnGUI()
    {
        if (!Application.isPlaying) return;
        if (!showHelp) return;
        string mode = autoMode ? "자동 재생" : "직접 조종";
        GUI.color = new Color(1f, 1f, 1f, 0.75f);
        GUI.Label(new Rect(16, Screen.height - 64, 900, 60),
            "[" + mode + "]  W/S·↑/↓ 이동   Shift 빠르게   마우스 오른쪽 드래그 둘러보기   Space 자동 재생   R 처음으로   Tab 자유 탐험   H 안내 숨기기");
    }

    // Scene 뷰에 경로와 시선 대상을 표시
    void OnDrawGizmosSelected()
    {
        if (path == null) return;
        Gizmos.color = new Color(1f, 0.8f, 0.2f);
        Vector3 prev = path.EvaluatePosition(0f);
        for (int i = 1; i <= 100; i++) { Vector3 p = path.EvaluatePosition(i / 100f); Gizmos.DrawLine(prev, p); prev = p; }
        if (lookKeys == null) return;
        Gizmos.color = Color.cyan;
        foreach (var k in lookKeys) if (k.target) Gizmos.DrawWireSphere(k.target.position, 0.3f);
    }
}

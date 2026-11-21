using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Depth of Field 자동 초점: 카메라가 바라보는 대상까지의 거리를 매 프레임 초점 거리로 넣는다.
// - 기본 DoF 설정(조리개, 초점 거리 등)은 Final_GlobalVolume 프로필에 그대로 두고,
//   이 스크립트는 "초점 거리" 하나만 덮어쓰는 임시 Volume(저장되지 않음)을 만들어 우선순위를 높게 둔다.
//   → 프로필 에셋 파일은 바뀌지 않고, 편집 모드 미리보기와 Play 모두에서 초점이 따라감.
// - 대상까지의 거리는 카메라 앞 방향(forward)으로 투영한 값을 씀 (화면 깊이와 일치)
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class Final_CameraAutoFocus : MonoBehaviour
{
    public Final_CameraRail rail;
    public float minDistance = 0.5f;
    public float focusSmoothing = 3f;     // Play 중 초점이 따라가는 속도

    Volume focusVolume;
    VolumeProfile focusProfile;
    DepthOfField dof;
    float current = -1f;

    void OnEnable()
    {
        if (rail == null) rail = GetComponent<Final_CameraRail>();
        var go = new GameObject("Final_AutoFocusVolume (runtime)") { hideFlags = HideFlags.HideAndDontSave };
        focusVolume = go.AddComponent<Volume>();
        focusVolume.isGlobal = true;
        focusVolume.priority = 10f;
        focusProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        focusProfile.hideFlags = HideFlags.HideAndDontSave;
        dof = focusProfile.Add<DepthOfField>(false);
        dof.focusDistance.overrideState = true;   // 초점 거리만 덮어씀 — 나머지는 기본 프로필 값 사용
        focusVolume.sharedProfile = focusProfile;
        current = -1f;
    }

    void OnDisable()
    {
        if (focusVolume) DestroyImmediate(focusVolume.gameObject);
        if (focusProfile) DestroyImmediate(focusProfile);
    }

    void LateUpdate()
    {
        if (dof == null) return;
        float d;
        if (rail != null && rail.enabled)
        {
            // 경로 모드: 바라보는 대상까지의 거리
            Vector3 toTarget = rail.LookPoint - transform.position;
            d = Mathf.Max(minDistance, Vector3.Dot(toTarget, transform.forward));
        }
        else
        {
            // 자유 탐험: 화면 가운데로 광선을 쏴서 맞은 곳까지의 거리 (없으면 멀리)
            d = Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(minDistance, hit.distance) : 20f;
        }
        if (current < 0f || !Application.isPlaying) current = d;
        else current = Mathf.Lerp(current, d, 1f - Mathf.Exp(-focusSmoothing * Time.deltaTime));
        dof.focusDistance.value = current;
    }
}

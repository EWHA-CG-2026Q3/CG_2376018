using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Depth of Field 자동 초점
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class Final_CameraAutoFocus : MonoBehaviour
{
    public Final_CameraRail rail;
    public float minDistance = 0.5f;
    public float focusSmoothing = 3f;   // Play 중 초점이 따라가는 속도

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
        dof.focusDistance.overrideState = true;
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
            // 자유 탐험
            d = Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(minDistance, hit.distance) : 20f;
        }
        if (current < 0f || !Application.isPlaying) current = d;
        else current = Mathf.Lerp(current, d, 1f - Mathf.Exp(-focusSmoothing * Time.deltaTime));
        dof.focusDistance.value = current;
    }
}

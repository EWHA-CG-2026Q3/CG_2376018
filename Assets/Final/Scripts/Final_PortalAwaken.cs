using UnityEngine;
using UnityEngine.VFX;

// 원(포털)에 다가갈수록 빛이 모여드는 연출
public class Final_PortalAwaken : MonoBehaviour
{
    public Transform viewer;   // 비워 두면 Main Camera
    public float farDistance = 30f;   // 이보다 멀면 평소 상태
    public float nearDistance = 11f;   // 이보다 가까우면 완전히 깨어남
    public float response = 1.5f;   // 값이 따라가는 속도

    [Header("대상")]
    public VisualEffect vortex;
    public Renderer ring;
    public Light portalLight;
    public Renderer[] veins;
    public Renderer swirl;

    [Header("세기 (평소 → 깨어남)")]
    public Vector2 vortexPlayRate = new Vector2(1f, 2.6f);
    public Vector2 ringEmission = new Vector2(1f, 3f);
    public Vector2 ringFlowSpeed = new Vector2(0.35f, 1.4f);
    public Vector2 lightIntensity = new Vector2(8f, 22f);
    public Vector2 veinPulseSpeed = new Vector2(2.2f, 6f);
    public Vector2 veinBoost = new Vector2(1.2f, 3f);
    public Vector2 swirlIntensity = new Vector2(0.5f, 1.8f);

    public float Awake01 { get; private set; }

    MaterialPropertyBlock ringBlock, veinBlock, swirlBlock;
    Color ringBaseEmission;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");
    static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");
    static readonly int EndBoostId = Shader.PropertyToID("_EndBoost");
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    void Start()
    {
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
        ringBlock = new MaterialPropertyBlock();
        veinBlock = new MaterialPropertyBlock();
        swirlBlock = new MaterialPropertyBlock();
        if (ring != null) ringBaseEmission = ring.sharedMaterial.GetColor(EmissionId);
    }

    void Update()
    {
        if (viewer == null) return;
        float d = Vector3.Distance(viewer.position, transform.position);
        float target = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(farDistance, nearDistance, d));
        Awake01 = Mathf.Lerp(Awake01, target, 1f - Mathf.Exp(-response * Time.deltaTime));
        float a = Awake01;

        if (vortex != null) vortex.playRate = Mathf.Lerp(vortexPlayRate.x, vortexPlayRate.y, a);

        if (ring != null)
        {
            ring.GetPropertyBlock(ringBlock);
            ringBlock.SetColor(EmissionId, ringBaseEmission * Mathf.Lerp(ringEmission.x, ringEmission.y, a));
            ringBlock.SetFloat(FlowSpeedId, Mathf.Lerp(ringFlowSpeed.x, ringFlowSpeed.y, a));
            ring.SetPropertyBlock(ringBlock);
        }

        if (swirl != null)
        {
            swirl.GetPropertyBlock(swirlBlock);
            swirlBlock.SetFloat(IntensityId, Mathf.Lerp(swirlIntensity.x, swirlIntensity.y, a));
            swirl.SetPropertyBlock(swirlBlock);
        }

        if (portalLight != null) portalLight.intensity = Mathf.Lerp(lightIntensity.x, lightIntensity.y, a);

        if (veins != null)
            foreach (var v in veins)
            {
                if (v == null) continue;
                v.GetPropertyBlock(veinBlock);
                veinBlock.SetFloat(PulseSpeedId, Mathf.Lerp(veinPulseSpeed.x, veinPulseSpeed.y, a));
                veinBlock.SetFloat(EndBoostId, Mathf.Lerp(veinBoost.x, veinBoost.y, a));
                v.SetPropertyBlock(veinBlock);
            }
    }
}

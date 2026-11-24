using UnityEngine;

[DisallowMultipleComponent]
public class RealitySkybox : MonoBehaviour
{
    [SerializeField] private Material realityASkybox;
    [SerializeField] private Material realityBSkybox;

    private Material originalSkybox;

    private void Awake()
    {
        originalSkybox = RenderSettings.skybox;
    }

    private void OnEnable()
    {
        QuantumGoggles.RealityChanged += ApplySkybox;
        ApplySkybox(QuantumGoggles.IsRealityBActive);
    }

    private void OnDisable()
    {
        QuantumGoggles.RealityChanged -= ApplySkybox;
    }

    private void ApplySkybox(bool realityBActive)
    {
        if (realityASkybox == null && realityBSkybox == null)
        {
            return;
        }

        Material selectedSkybox = realityBActive ? realityBSkybox : realityASkybox;
        selectedSkybox = selectedSkybox != null ? selectedSkybox : originalSkybox;
        if (RenderSettings.skybox != selectedSkybox)
        {
            RenderSettings.skybox = selectedSkybox;
            DynamicGI.UpdateEnvironment();
        }
    }
}

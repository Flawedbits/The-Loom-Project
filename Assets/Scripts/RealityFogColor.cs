using UnityEngine;

/// Changes the scene fog colour depending on which reality is active.
[DisallowMultipleComponent]
public class RealityFogColor : MonoBehaviour
{
    [SerializeField] private Color realityAColor = Color.gray;
    [SerializeField] private Color realityBColor = new Color(0.35f, 0f, 0.5f);

    [Tooltip("Seconds the colour takes to change. 0 = instant.")]
    [SerializeField, Min(0f)] private float transitionDuration = 0f;

    private Color originalColor;
    private Color startColor;
    private Color targetColor;
    private float transitionTime;

    private void Awake()
    {
        originalColor = RenderSettings.fogColor;
        targetColor = originalColor;
    }

    private void OnEnable()
    {
        QuantumGoggles.RealityChanged += ApplyReality;
        ApplyReality(QuantumGoggles.IsRealityBActive);
        RenderSettings.fogColor = targetColor;
        transitionTime = transitionDuration;
    }

    private void OnDisable()
    {
        QuantumGoggles.RealityChanged -= ApplyReality;
        RenderSettings.fogColor = originalColor;
    }

    private void Update()
    {
        if (transitionTime >= transitionDuration)
        {
            return;
        }

        transitionTime += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(transitionTime / transitionDuration);
        RenderSettings.fogColor = Color.Lerp(startColor, targetColor, t);
    }

    private void ApplyReality(bool realityBActive)
    {
        SetColor(realityBActive ? realityBColor : realityAColor);
    }

    /// Changes the fog to any colour (can also be called from other scripts or UnityEvents).
    public void SetColor(Color color)
    {
        startColor = RenderSettings.fogColor;
        targetColor = color;
        transitionTime = 0f;

        if (transitionDuration <= 0f)
        {
            RenderSettings.fogColor = targetColor;
            transitionTime = transitionDuration;
        }
    }
}

using UnityEngine;

/// Changes a Light's colour depending on which reality is active.
[DisallowMultipleComponent]
[RequireComponent(typeof(Light))]
public class RealityLightColor : MonoBehaviour
{
    [SerializeField] private Color realityAColor = Color.white;
    [SerializeField] private Color realityBColor = new Color(0.6f, 0.2f, 1f);

    [Tooltip("Seconds the colour takes to change. 0 = instant.")]
    [SerializeField, Min(0f)] private float transitionDuration = 0f;

    private Light targetLight;
    private Color startColor;
    private Color targetColor;
    private float transitionTime;

    private void Awake()
    {
        targetLight = GetComponent<Light>();
        targetColor = targetLight.color;
    }

    private void OnEnable()
    {
        QuantumGoggles.RealityChanged += ApplyReality;
        ApplyReality(QuantumGoggles.IsRealityBActive);
        targetLight.color = targetColor;
        transitionTime = transitionDuration;
    }

    private void OnDisable()
    {
        QuantumGoggles.RealityChanged -= ApplyReality;
    }

    private void Update()
    {
        if (transitionTime >= transitionDuration)
        {
            return;
        }

        transitionTime += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(transitionTime / transitionDuration);
        targetLight.color = Color.Lerp(startColor, targetColor, t);
    }

    private void ApplyReality(bool realityBActive)
    {
        SetColor(realityBActive ? realityBColor : realityAColor);
    }

    /// Changes the light to any colour (can also be called from other scripts or UnityEvents).
    public void SetColor(Color color)
    {
        startColor = targetLight.color;
        targetColor = color;
        transitionTime = 0f;

        if (transitionDuration <= 0f)
        {
            targetLight.color = targetColor;
            transitionTime = transitionDuration;
        }
    }
}

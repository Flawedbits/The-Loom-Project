using UnityEngine;

/// Makes an object float above its start position: spins, bobs up and down,
/// and glows (emissive material + a soft point light that lights up the area around it).
[DisallowMultipleComponent]
public class FloatingGlow : MonoBehaviour
{
    [Header("Float")]
    [Tooltip("On: the object hovers, bobs and spins. Off: it only glows and is left where it is " +
             "(use this for grabbable items, so physics and the player can move it).")]
    [SerializeField] private bool floatAndSpin = true;
    [Tooltip("How high above its placed position the object hovers.")]
    [SerializeField] private float hoverHeight = 0.15f;
    [Tooltip("How far it moves up and down from the hover height.")]
    [SerializeField, Min(0f)] private float bobAmplitude = 0.05f;
    [Tooltip("Up-and-down cycles per second.")]
    [SerializeField, Min(0f)] private float bobFrequency = 0.5f;
    [Tooltip("Degrees per second around the world up axis.")]
    [SerializeField] private float rotationSpeed = 45f;

    [Header("Glow")]
    [SerializeField] private Color glowColor = new Color(0.4f, 0.8f, 1f);
    [Tooltip("Strength of the glow on the object's own material.")]
    [SerializeField, Min(0f)] private float emissionIntensity = 0.6f;
    [Tooltip("Brightness of the light around the object.")]
    [SerializeField, Min(0f)] private float lightIntensity = 1.2f;
    [Tooltip("How far the light reaches.")]
    [SerializeField, Min(0f)] private float lightRange = 1.5f;
    [Tooltip("How much the glow pulses (0 = steady).")]
    [SerializeField, Range(0f, 1f)] private float pulseAmount = 0.25f;
    [Tooltip("Glow pulses per second.")]
    [SerializeField, Min(0f)] private float pulseFrequency = 0.8f;

    [Header("Only glow while a task is on the list")]
    [Tooltip("On: the glow only shows while the task below is on the task list and not done yet " +
             "(it fades in when the task appears and fades out once it is done).")]
    [SerializeField] private bool onlyWhileTaskAvailable;
    [Tooltip("Task number, as used by the task scripts (e.g. the notebook's Collectible Task number).")]
    [SerializeField, Min(1)] private int taskNumber = 4;
    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;
    [Tooltip("Seconds the glow takes to fade in or out.")]
    [SerializeField, Min(0f)] private float glowFadeTime = 0.5f;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Vector3 basePosition;
    private Light glowLight;
    private Material[] glowMaterials;
    private Color[] originalEmission;
    private bool[] originalEmissionOn;
    private MaterialGlobalIlluminationFlags[] originalGIFlags;
    private float glowStrength = 1f;

    private void Awake()
    {
        basePosition = transform.position;
        CreateGlowLight();

        // renderer.materials gives this object its own copies, so the material asset is untouched.
        var materials = new System.Collections.Generic.List<Material>();
        foreach (Renderer meshRenderer in GetComponentsInChildren<Renderer>())
        {
            foreach (Material material in meshRenderer.materials)
            {
                if (material.HasProperty(EmissionColorId))
                {
                    materials.Add(material);
                }
            }
        }

        glowMaterials = materials.ToArray();
        originalEmission = new Color[glowMaterials.Length];
        originalEmissionOn = new bool[glowMaterials.Length];
        originalGIFlags = new MaterialGlobalIlluminationFlags[glowMaterials.Length];
        for (int i = 0; i < glowMaterials.Length; i++)
        {
            Material material = glowMaterials[i];
            originalEmissionOn[i] = material.IsKeywordEnabled("_EMISSION");
            originalGIFlags[i] = material.globalIlluminationFlags;
            // Emission switched off on the material: its colour is not really shown, so it counts as black.
            originalEmission[i] = originalEmissionOn[i] ? material.GetColor(EmissionColorId) : Color.black;
        }

        if (onlyWhileTaskAvailable)
        {
            if (taskUI == null)
            {
                taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
            }

            if (taskUI == null)
            {
                Debug.LogError("FloatingGlow could not find a MindCanvasUI; the glow will stay off.", this);
            }

            glowStrength = 0f;
        }
    }

    private void UpdateGlowStrength()
    {
        if (!onlyWhileTaskAvailable)
        {
            glowStrength = 1f;
            return;
        }

        bool wanted = taskUI != null && taskUI.IsTaskAvailable(taskNumber - 1);
        float target = wanted ? 1f : 0f;
        glowStrength = glowFadeTime > 0f
            ? Mathf.MoveTowards(glowStrength, target, Time.deltaTime / glowFadeTime)
            : target;
    }

    private void Update()
    {
        float time = Time.time;

        if (floatAndSpin)
        {
            float bob = Mathf.Sin(time * bobFrequency * 2f * Mathf.PI) * bobAmplitude;
            transform.position = basePosition + Vector3.up * (hoverHeight + bob);
            transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
        }

        float pulse = 1f - pulseAmount * 0.5f * (1f + Mathf.Sin(time * pulseFrequency * 2f * Mathf.PI));
        UpdateGlowStrength();

        glowLight.color = glowColor;
        glowLight.intensity = lightIntensity * pulse * glowStrength;
        glowLight.enabled = glowStrength > 0f;
        glowLight.range = lightRange;
        glowLight.transform.position = transform.position;

        // At strength 0 the material goes back to exactly how it was (emission on or off).
        Color emission = glowColor * (emissionIntensity * pulse);
        bool glowing = glowStrength > 0f;
        for (int i = 0; i < glowMaterials.Length; i++)
        {
            Material material = glowMaterials[i];
            if (glowing || originalEmissionOn[i])
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.globalIlluminationFlags = originalGIFlags[i];
            }

            material.SetColor(EmissionColorId, Color.Lerp(originalEmission[i], emission, glowStrength));
        }
    }

    private void CreateGlowLight()
    {
        // Not parented to the object, so it does not spin with it.
        var lightObject = new GameObject($"{name} Glow");
        lightObject.transform.position = transform.position;
        glowLight = lightObject.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.shadows = LightShadows.None;
        glowLight.color = glowColor;
        glowLight.intensity = lightIntensity;
        glowLight.range = lightRange;
    }

    // Switched off (e.g. the item went into the player's hand): no light, material back to normal.
    private void OnDisable()
    {
        if (glowLight != null)
        {
            glowLight.enabled = false;
        }

        if (glowMaterials == null)
        {
            return;
        }

        for (int i = 0; i < glowMaterials.Length; i++)
        {
            Material material = glowMaterials[i];
            if (material == null)
            {
                continue;
            }

            if (!originalEmissionOn[i])
            {
                material.DisableKeyword("_EMISSION");
                material.globalIlluminationFlags = originalGIFlags[i];
            }

            material.SetColor(EmissionColorId, originalEmission[i]);
        }

        if (onlyWhileTaskAvailable)
        {
            glowStrength = 0f;
        }
    }

    private void OnDestroy()
    {
        if (glowLight != null)
        {
            Destroy(glowLight.gameObject);
        }

        if (glowMaterials != null)
        {
            foreach (Material material in glowMaterials)
            {
                Destroy(material);
            }
        }
    }
}

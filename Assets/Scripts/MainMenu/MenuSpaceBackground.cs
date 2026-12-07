using UnityEngine;

/// Put on the main menu camera. Turns the background into space: a space skybox, a field of stars
/// around the camera, and the camera slowly drifting forward and turning, like floating in space.
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class MenuSpaceBackground : MonoBehaviour
{
    [Header("Skybox")]
    [Tooltip("Space skybox (e.g. AllSky_Space_AnotherPlanet). Empty = keep the scene's skybox.")]
    [SerializeField] private Material spaceSkybox;

    [Header("Camera movement")]
    [Tooltip("Units per second the camera floats forward through the stars.")]
    [SerializeField, Min(0f)] private float driftSpeed = 3f;
    [Tooltip("Degrees per second the camera slowly turns sideways.")]
    [SerializeField] private float turnSpeed = 1.5f;
    [Tooltip("How much (degrees) the camera gently sways up/down and tilts.")]
    [SerializeField, Min(0f)] private float swayAmount = 4f;
    [Tooltip("How fast the sway changes (smaller = calmer).")]
    [SerializeField, Min(0f)] private float swaySpeed = 0.05f;

    [Header("Stars")]
    [SerializeField, Min(0)] private int starCount = 1500;
    [Tooltip("Stars fill a box this far around the camera in every direction.")]
    [SerializeField, Min(5f)] private float starFieldSize = 60f;
    [SerializeField] private Vector2 starSize = new Vector2(0.05f, 0.25f);
    [SerializeField] private Color starColor = Color.white;
    [Tooltip("Some stars get this colour instead, for variety.")]
    [SerializeField] private Color starColorAlt = new Color(0.6f, 0.75f, 1f);
    [Tooltip("How much the stars flicker (0 = steady).")]
    [SerializeField, Range(0f, 1f)] private float twinkle = 0.35f;
    [Tooltip("Optional particle material for the stars. Empty = a soft round star is made automatically.")]
    [SerializeField] private Material starMaterial;

    private const float StarLifetime = 1000000f;

    private ParticleSystem stars;
    private ParticleSystem.Particle[] particles;
    private float[] twinkleOffsets;
    private Color32[] baseColors;
    private Vector3 startEuler;
    private float yaw;
    private float noiseSeed;
    private Texture2D starTexture;
    private Material createdMaterial;

    private void Start()
    {
        if (spaceSkybox != null)
        {
            RenderSettings.skybox = spaceSkybox;
            DynamicGI.UpdateEnvironment();
        }

        Camera menuCamera = GetComponent<Camera>();
        menuCamera.clearFlags = CameraClearFlags.Skybox;
        menuCamera.farClipPlane = Mathf.Max(menuCamera.farClipPlane, starFieldSize * 2f);

        startEuler = transform.eulerAngles;
        noiseSeed = Random.Range(0f, 100f);
        CreateStars();
    }

    private void CreateStars()
    {
        if (starCount <= 0)
        {
            return;
        }

        var starObject = new GameObject("Menu Stars");
        stars = starObject.AddComponent<ParticleSystem>();
        stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = stars.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = StarLifetime;
        main.startSpeed = 0f;
        main.maxParticles = starCount;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.useUnscaledTime = true;

        ParticleSystem.EmissionModule emission = stars.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = stars.shape;
        shape.enabled = false;

        ParticleSystemRenderer starRenderer = stars.GetComponent<ParticleSystemRenderer>();
        starRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        starRenderer.sharedMaterial = starMaterial != null ? starMaterial : CreateStarMaterial();
        starRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        starRenderer.receiveShadows = false;

        particles = new ParticleSystem.Particle[starCount];
        twinkleOffsets = new float[starCount];
        baseColors = new Color32[starCount];
        Vector3 centre = transform.position;
        for (int i = 0; i < starCount; i++)
        {
            Color color = Color.Lerp(starColor, starColorAlt, Random.value < 0.3f ? Random.value : 0f);
            color.a = Random.Range(0.5f, 1f);
            baseColors[i] = color;
            twinkleOffsets[i] = Random.Range(0f, 100f);

            particles[i].position = centre + new Vector3(
                Random.Range(-starFieldSize, starFieldSize),
                Random.Range(-starFieldSize, starFieldSize),
                Random.Range(-starFieldSize, starFieldSize));
            particles[i].startSize = Random.Range(starSize.x, starSize.y);
            particles[i].startColor = color;
            particles[i].startLifetime = StarLifetime;
            particles[i].remainingLifetime = StarLifetime;
        }

        stars.Play(); // no emission: it only keeps the stars set below alive and drawn
        stars.SetParticles(particles, starCount);
    }

    // A soft round dot, drawn with a shader that is always in the build.
    private Material CreateStarMaterial()
    {
        const int size = 32;
        starTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                float alpha = Mathf.Clamp01(1f - distance);
                alpha *= alpha;
                starTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        starTexture.Apply();

        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        createdMaterial = new Material(shader) { mainTexture = starTexture, name = "Menu Star" };
        return createdMaterial;
    }

    private void LateUpdate()
    {
        float time = Time.unscaledTime;
        float deltaTime = Time.unscaledDeltaTime;

        // Slow turn + gentle sway (unscaled, so it keeps moving even if the menu sets timeScale to 0).
        yaw += turnSpeed * deltaTime;
        float pitch = (Mathf.PerlinNoise(noiseSeed, time * swaySpeed) - 0.5f) * 2f * swayAmount;
        float roll = (Mathf.PerlinNoise(noiseSeed + 10f, time * swaySpeed) - 0.5f) * 2f * swayAmount;
        transform.rotation = Quaternion.Euler(startEuler.x + pitch, startEuler.y + yaw, startEuler.z + roll);
        transform.position += transform.forward * (driftSpeed * deltaTime);

        UpdateStars(time);
    }

    private void UpdateStars(float time)
    {
        if (stars == null)
        {
            return;
        }

        // Stars that fall behind wrap around to the far side, so the field never ends.
        Vector3 centre = transform.position;
        float fullSize = starFieldSize * 2f;
        for (int i = 0; i < particles.Length; i++)
        {
            Vector3 offset = particles[i].position - centre;
            offset.x = Wrap(offset.x, starFieldSize, fullSize);
            offset.y = Wrap(offset.y, starFieldSize, fullSize);
            offset.z = Wrap(offset.z, starFieldSize, fullSize);
            particles[i].position = centre + offset;

            if (twinkle > 0f)
            {
                Color32 color = baseColors[i];
                float flicker = 1f - twinkle * Mathf.PerlinNoise(twinkleOffsets[i], time * 1.5f);
                color.a = (byte)(color.a * flicker);
                particles[i].startColor = color;
            }
        }

        stars.SetParticles(particles, particles.Length);
    }

    private static float Wrap(float value, float halfSize, float fullSize)
    {
        if (value > halfSize)
        {
            return value - fullSize;
        }

        if (value < -halfSize)
        {
            return value + fullSize;
        }

        return value;
    }

    private void OnDestroy()
    {
        if (stars != null)
        {
            Destroy(stars.gameObject);
        }

        if (createdMaterial != null)
        {
            Destroy(createdMaterial);
        }

        if (starTexture != null)
        {
            Destroy(starTexture);
        }
    }
}

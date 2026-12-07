using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

/// Put on a TV. Plays a video on its screen (the material slot that uses the "YourPic"
/// material) and plays the video's sound from the TV, quietly and only when you get close.
/// Without a video it keeps its own screen image. Either way the TV can be switched off/on
/// (e.g. by the TV Sequence Task with the remote): switched off, the screen goes black and silent.
[DisallowMultipleComponent]
public class TVVideoScreen : MonoBehaviour
{
    [Tooltip("Video shown on the screen (e.g. Glitchy Color Bars with Beep). " +
             "Leave empty to keep the screen's own image (it can still be switched off).")]
    [SerializeField] private VideoClip video;
    [Tooltip("Name of the screen material (the video replaces it; switching off makes it black).")]
    [SerializeField] private string screenMaterialName = "YourPic";
    [Tooltip("Screen ignores scene lighting, so it looks lit up like a real TV.")]
    [SerializeField] private bool glowingScreen = true;
    [Tooltip("Start each TV at a random point of the video, so they are not all in sync.")]
    [SerializeField] private bool randomStartTime = true;
    [Tooltip("Turns the image upside down.")]
    [SerializeField] private bool flipUpsideDown;
    [Tooltip("Mirrors the image left to right.")]
    [SerializeField] private bool flipMirror;
    [Tooltip("Each time the level starts, randomly decides whether this TV is upside down or not " +
             "(ignores Flip Upside Down).")]
    [SerializeField] private bool randomUpsideDown;
    [Tooltip("Resolution of the screen image.")]
    [SerializeField] private Vector2Int resolution = new Vector2Int(640, 360);
    [Tooltip("Whether the TV is on when the level starts.")]
    [SerializeField] private bool startOn = true;

    [Header("Sound")]
    [SerializeField] private bool playSound = true;
    [Tooltip("Loudness when standing right next to the TV.")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.3f;
    [Tooltip("Within this distance the sound is at full (Volume) loudness.")]
    [SerializeField, Min(0.1f)] private float fullVolumeDistance = 1f;
    [Tooltip("Beyond this distance the TV is silent.")]
    [SerializeField, Min(0.2f)] private float hearingDistance = 4f;

    private struct ScreenSlot
    {
        public Renderer renderer;
        public int index;
        public Material onMaterial;
    }

    private readonly List<ScreenSlot> slots = new List<ScreenSlot>();
    private VideoPlayer player;
    private AudioSource audioSource;
    private RenderTexture screenTexture;
    private Material videoMaterial;
    private Material offMaterial;
    private bool pausedByGame;
    private bool prepared;

    public bool IsOn { get; private set; } = true;

    private void Awake()
    {
        if (video != null)
        {
            screenTexture = new RenderTexture(resolution.x, resolution.y, 0);
            screenTexture.name = $"{name} Screen";
        }

        if (!FindScreenSlots())
        {
            Debug.LogError($"TVVideoScreen: no material named '{screenMaterialName}' found on '{name}'.", this);
            enabled = false;
            return;
        }

        if (video != null)
        {
            CreateVideoPlayer();
        }

        IsOn = startOn;
        ApplyScreen();
    }

    // Finds the screen slot on every renderer of this TV and decides what it shows while on.
    private bool FindScreenSlots()
    {
        foreach (Renderer screenRenderer in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = screenRenderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || materials[i].name != screenMaterialName)
                {
                    continue;
                }

                if (offMaterial == null)
                {
                    offMaterial = CreateBlackMaterial(materials[i]);
                }

                Material onMaterial = materials[i];
                if (video != null)
                {
                    if (videoMaterial == null)
                    {
                        Shader unlit = glowingScreen ? Shader.Find("Unlit/Texture") : null;
                        videoMaterial = unlit != null ? new Material(unlit) : new Material(materials[i]);
                        videoMaterial.name = $"{name} Screen";
                        videoMaterial.mainTexture = screenTexture;
                        ApplyFlip();
                    }

                    onMaterial = videoMaterial;
                }

                slots.Add(new ScreenSlot { renderer = screenRenderer, index = i, onMaterial = onMaterial });
            }
        }

        return slots.Count > 0;
    }

    private Material CreateBlackMaterial(Material source)
    {
        Shader unlitColor = Shader.Find("Unlit/Color");
        Material black;
        if (unlitColor != null)
        {
            black = new Material(unlitColor);
        }
        else
        {
            black = new Material(source) { mainTexture = null };
            black.DisableKeyword("_EMISSION");
        }

        black.color = Color.black;
        black.name = $"{name} Screen Off";
        return black;
    }

    private void CreateVideoPlayer()
    {
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.clip = video;
        player.isLooping = true;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = screenTexture;

        if (playSound && video.audioTrackCount > 0)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;                  // 3D: depends on distance
            audioSource.rolloffMode = AudioRolloffMode.Linear; // fully silent past Hearing Distance
            audioSource.minDistance = fullVolumeDistance;
            audioSource.maxDistance = Mathf.Max(hearingDistance, fullVolumeDistance + 0.1f);
            audioSource.dopplerLevel = 0f;
            audioSource.volume = volume * GameVolume.SoundEffects;

            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, audioSource);
        }
        else
        {
            player.audioOutputMode = VideoAudioOutputMode.None;
        }

        player.prepareCompleted += OnPrepared;
        player.Prepare();
    }

    // Flips the image with the texture's tiling/offset (-1 tiling + offset 1 = flipped on that axis).
    private void ApplyFlip()
    {
        bool upsideDown = randomUpsideDown ? Random.value < 0.5f : flipUpsideDown;
        videoMaterial.mainTextureScale = new Vector2(flipMirror ? -1f : 1f, upsideDown ? -1f : 1f);
        videoMaterial.mainTextureOffset = new Vector2(flipMirror ? 1f : 0f, upsideDown ? 1f : 0f);
    }

    private void OnPrepared(VideoPlayer source)
    {
        prepared = true;
        if (randomStartTime && source.length > 0)
        {
            source.time = Random.Range(0f, (float)source.length);
        }

        if (IsOn && Time.timeScale > 0f)
        {
            source.Play();
        }
    }

    /// Switches the TV on or off (off = black screen, no sound).
    public void SetOn(bool on)
    {
        if (!enabled || IsOn == on)
        {
            return;
        }

        IsOn = on;
        ApplyScreen();
    }

    private void ApplyScreen()
    {
        foreach (ScreenSlot slot in slots)
        {
            if (slot.renderer == null)
            {
                continue;
            }

            Material[] materials = slot.renderer.sharedMaterials;
            materials[slot.index] = IsOn ? slot.onMaterial : offMaterial;
            slot.renderer.sharedMaterials = materials;
        }

        if (player == null)
        {
            return;
        }

        if (IsOn)
        {
            if (prepared && Time.timeScale > 0f)
            {
                player.Play();
            }
        }
        else
        {
            player.Pause();
        }

        if (audioSource != null)
        {
            audioSource.mute = !IsOn;
        }
    }

    private void Update()
    {
        if (player == null)
        {
            return;
        }

        // Pause with the game (pause menu sets timeScale to 0).
        bool gamePaused = Time.timeScale <= 0f;
        if (gamePaused && player.isPlaying)
        {
            player.Pause();
            pausedByGame = true;
        }
        else if (!gamePaused && pausedByGame)
        {
            if (IsOn)
            {
                player.Play();
            }

            pausedByGame = false;
        }

        if (audioSource != null)
        {
            audioSource.volume = volume * GameVolume.SoundEffects;
        }
    }

    private void OnDestroy()
    {
        if (screenTexture != null)
        {
            screenTexture.Release();
            Destroy(screenTexture);
        }

        if (videoMaterial != null)
        {
            Destroy(videoMaterial);
        }

        if (offMaterial != null)
        {
            Destroy(offMaterial);
        }
    }
}

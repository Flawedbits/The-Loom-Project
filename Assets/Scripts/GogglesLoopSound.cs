using UnityEngine;

/// Plays a sound on loop while the goggles are on (reality B), and stops it when they come off.
/// Put it on any object in the scene.
[DisallowMultipleComponent]
public class GogglesLoopSound : MonoBehaviour
{
    [Tooltip("Sound that loops while the goggles are on.")]
    [SerializeField] private AudioClip loopSound;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [Tooltip("Seconds the sound takes to fade in when the goggles go on, and to fade out when they come off (0 = instant).")]
    [SerializeField, Min(0f)] private float fadeTime = 0.3f;
    [Tooltip("On: the sound continues from where it stopped. Off: it starts from the beginning every time.")]
    [SerializeField] private bool resumeWhereItStopped;

    private AudioSource source;
    private float currentVolume;
    private bool pausedByGame;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.clip = loopSound;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D: same volume wherever the player is
        source.volume = 0f;

        if (loopSound == null)
        {
            Debug.LogError("GogglesLoopSound has no sound assigned.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        // Pause together with the game (pause menu sets timeScale to 0).
        if (Time.timeScale <= 0f)
        {
            if (source.isPlaying)
            {
                source.Pause();
                pausedByGame = true;
            }

            return;
        }

        if (pausedByGame)
        {
            source.UnPause();
            pausedByGame = false;
        }

        bool gogglesOn = QuantumGoggles.IsRealityBActive;
        float target = gogglesOn ? volume : 0f;
        currentVolume = fadeTime > 0f
            ? Mathf.MoveTowards(currentVolume, target, Time.deltaTime / fadeTime * Mathf.Max(volume, 0.01f))
            : target;

        if (gogglesOn && !source.isPlaying)
        {
            if (resumeWhereItStopped && source.time > 0f)
            {
                source.UnPause();
            }
            else
            {
                source.Play();
            }
        }

        source.volume = currentVolume * GameVolume.Music; // music slider

        // Fully faded out: stop (or pause, to resume later).
        if (!gogglesOn && currentVolume <= 0f && source.isPlaying)
        {
            if (resumeWhereItStopped)
            {
                source.Pause();
            }
            else
            {
                source.Stop();
            }
        }
    }
}

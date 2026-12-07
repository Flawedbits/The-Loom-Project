using UnityEngine;

/// Plays a task-completed sound at the listener (the player's ears), so it is always heard
/// at full volume wherever the object is.
public static class TaskSound
{
    public static void Play(AudioClip clip, float volume)
    {
        if (clip == null)
        {
            return;
        }

        AudioListener listener = Object.FindFirstObjectByType<AudioListener>();
        Vector3 position = listener != null ? listener.transform.position
            : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        AudioSource.PlayClipAtPoint(clip, position, volume * GameVolume.SoundEffects);
    }
}

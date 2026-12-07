using UnityEngine;

/// The two volume sliders of the settings menu, readable from anywhere:
/// Music (music, ambience) and SoundEffects (sound effects and voices).
/// The saved values are loaded once when the game starts, so they are correct in every scene.
public static class GameVolume
{
    /// Music slider (0..1).
    public static float Music => SoundMusic.musicVolume;

    /// Sound effects slider (0..1). Also used for every voice line.
    public static float SoundEffects => soundEffect.volume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadSavedVolumes()
    {
        string filePath = Application.persistentDataPath + "/VolumeData.json";
        if (!System.IO.File.Exists(filePath))
        {
            return;
        }

        try
        {
            float[] saved = SaveData.loadVolumeFromJson();
            SoundMusic.musicVolume = saved[0];
            soundEffect.volume = saved[1];
            CollisionSounds.volume = saved[1];
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"GameVolume could not read the saved volumes: {exception.Message}");
        }
    }
}

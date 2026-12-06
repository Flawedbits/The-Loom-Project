using System;
using UnityEngine;

/// A shared list of messages and their voice clips, used by every TextNarrator in every scene
/// (on top of the lines set on the narrator itself). The one at Resources/VoiceLineLibrary is
/// loaded automatically.
[CreateAssetMenu(fileName = "VoiceLineLibrary", menuName = "The Loom/Voice Line Library")]
public class VoiceLineLibrary : ScriptableObject
{
    [Serializable]
    public class VoiceLine
    {
        [TextArea] public string message;
        public AudioClip clip;
    }

    public VoiceLine[] voiceLines = new VoiceLine[0];

    private static VoiceLineLibrary shared;
    private static bool loaded;

    /// The library at Resources/VoiceLineLibrary, or null if there is none.
    public static VoiceLineLibrary Shared
    {
        get
        {
            if (!loaded)
            {
                shared = Resources.Load<VoiceLineLibrary>("VoiceLineLibrary");
                loaded = true;
            }

            return shared;
        }
    }

    public AudioClip FindClip(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        string wanted = message.Trim();
        foreach (VoiceLine line in voiceLines)
        {
            if (line != null && line.clip != null && line.message != null &&
                string.Equals(line.message.Trim(), wanted, StringComparison.OrdinalIgnoreCase))
            {
                return line.clip;
            }
        }

        return null;
    }
}

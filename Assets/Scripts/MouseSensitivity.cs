using UnityEngine;

/// The player's mouse sensitivity setting (1 = normal). Saved between game sessions.
public static class MouseSensitivity
{
    private const string SaveKey = "MouseSensitivity";
    public const float Min = 0.1f;
    public const float Max = 5f;

    private static float? value;

    public static float Value
    {
        get
        {
            if (value == null)
            {
                value = Mathf.Clamp(PlayerPrefs.GetFloat(SaveKey, 1f), Min, Max);
            }

            return value.Value;
        }
        set
        {
            MouseSensitivity.value = Mathf.Clamp(value, Min, Max);
            PlayerPrefs.SetFloat(SaveKey, MouseSensitivity.value.Value);
            PlayerPrefs.Save();
        }
    }
}

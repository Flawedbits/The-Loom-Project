using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Put on a UI Slider (in the settings / pause menu). Moving it changes the mouse sensitivity,
/// which is saved and used in every level.
[RequireComponent(typeof(Slider))]
public class MouseSensitivitySlider : MonoBehaviour
{
    [Tooltip("Optional text that shows the current value (e.g. \"1.0\").")]
    [SerializeField] private TMP_Text valueLabel;
    [Tooltip("Optional legacy UI Text that shows the current value.")]
    [SerializeField] private Text valueLabelLegacy;

    private Slider slider;

    private void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = MouseSensitivity.Min;
        slider.maxValue = MouseSensitivity.Max;
        slider.wholeNumbers = false;
    }

    private void OnEnable()
    {
        // Show the saved value whenever the menu opens.
        slider.SetValueWithoutNotify(MouseSensitivity.Value);
        UpdateLabel(MouseSensitivity.Value);
        slider.onValueChanged.AddListener(OnSliderChanged);
    }

    private void OnDisable()
    {
        slider.onValueChanged.RemoveListener(OnSliderChanged);
    }

    private void OnSliderChanged(float newValue)
    {
        MouseSensitivity.Value = newValue;
        UpdateLabel(MouseSensitivity.Value);
    }

    private void UpdateLabel(float shown)
    {
        string text = shown.ToString("0.0");
        if (valueLabel != null)
        {
            valueLabel.text = text;
        }

        if (valueLabelLegacy != null)
        {
            valueLabelLegacy.text = text;
        }
    }
}

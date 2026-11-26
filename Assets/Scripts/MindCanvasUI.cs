using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MindCanvasUI : MonoBehaviour
{
    private const int TaskCount = 3;
    private const string StrikeLineName = "StrikeLine";

    [SerializeField] private TMP_Text[] tasks = new TMP_Text[TaskCount];

    [Header("Strike line")]
    [Tooltip("Line thickness in UI units.")]
    [SerializeField, Min(1f)] private float strikeThickness = 6f;
    [Tooltip("How far the line extends past each side of the text.")]
    [SerializeField] private float strikeOverhang = 8f;
    [Tooltip("Moves the line up (+) or down (-) from the middle of the text.")]
    [SerializeField] private float strikeVerticalOffset = 0f;

    private void Awake()
    {
        if (tasks == null || tasks.Length != TaskCount)
        {
            Debug.LogError($"MindCanvasUI requires exactly {TaskCount} task text references.", this);
        }
    }

    public void CompleteTask(int taskIndex)
    {
        if (tasks == null || taskIndex < 0 || taskIndex >= tasks.Length)
        {
            Debug.LogError(
                $"MindCanvasUI cannot complete task index {taskIndex}; valid indices are 0 to {TaskCount - 1}.",
                this);
            return;
        }

        TMP_Text task = tasks[taskIndex];
        if (task == null)
        {
            Debug.LogError($"MindCanvasUI has no text assigned for task {taskIndex + 1}.", this);
            return;
        }

        if (task.transform.Find(StrikeLineName) != null)
        {
            return;
        }

        task.ForceMeshUpdate();
        Bounds bounds = task.textBounds;

        GameObject line = new GameObject(StrikeLineName, typeof(RectTransform), typeof(Image));
        RectTransform lineRect = (RectTransform)line.transform;
        lineRect.SetParent(task.rectTransform, false);
        lineRect.anchorMin = lineRect.anchorMax = task.rectTransform.pivot;
        lineRect.pivot = new Vector2(0.5f, 0.5f);
        lineRect.anchoredPosition = new Vector2(
            bounds.center.x,
            bounds.center.y + strikeVerticalOffset);
        lineRect.sizeDelta = new Vector2(bounds.size.x + strikeOverhang * 2f, strikeThickness);

        Image image = line.GetComponent<Image>();
        image.color = task.color;
        image.raycastTarget = false;
    }
}

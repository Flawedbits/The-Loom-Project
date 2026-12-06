using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MindCanvasUI : MonoBehaviour
{
    private const string StrikeLineName = "StrikeLine";

    [Tooltip("Task labels for this level, in order (Task 1 = element 0). Inactive labels are not required.")]
    [SerializeField] private TMP_Text[] tasks = new TMP_Text[0];

    [Header("Strike line")]
    [Tooltip("Line thickness in UI units.")]
    [SerializeField, Min(1f)] private float strikeThickness = 6f;
    [Tooltip("How far the line extends past each side of the text.")]
    [SerializeField] private float strikeOverhang = 8f;
    [Tooltip("Moves the line up (+) or down (-) from the middle of the text.")]
    [SerializeField] private float strikeVerticalOffset = 0f;

    [System.Serializable]
    private class YourRealityTask
    {
        [Tooltip("Regular task that unlocks this one (e.g. 1 = shows up after task 1 is done). " +
                 "0 = use its place in the list (element 0 → task 1, element 1 → task 2...).")]
        [Min(0)] public int afterTaskNumber;
        [Tooltip("Text shown as the single task.")]
        public string text;
        [Tooltip("Task number the task scripts use to complete it (4, 5, 6... so it does not clash with tasks 1-3).")]
        [Min(1)] public int taskNumber = 4;
    }

    [Header("Your reality tasks")]
    [Tooltip("When on: when one of the tasks above is done, the list switches to the single task linked to it, " +
             "to do in your own reality. Once that is done, the list goes back to the normal tasks.")]
    [SerializeField] private bool useYourRealityTask;
    [Tooltip("Mission title label above the tasks (the 'Do this in the other reality:' text).")]
    [SerializeField] private TMP_Text missionTitle;
    [SerializeField] private string yourRealityTitle = "Do this in your reality:";
    [Tooltip("Each one shows up after its 'After Task Number' is done. " +
             "Regular tasks with no linked task (or an empty text) just stay on the normal list.")]
    [SerializeField] private YourRealityTask[] yourRealityTasks =
    {
        new YourRealityTask { afterTaskNumber = 1, taskNumber = 4 },
        new YourRealityTask { afterTaskNumber = 2, taskNumber = 5 },
        new YourRealityTask { afterTaskNumber = 3, taskNumber = 6 },
    };
    [Tooltip("Seconds the list waits (so the player sees the line struck) before switching.")]
    [SerializeField, Min(0f)] private float switchDelay = 1f;
    [Tooltip("Seconds the title and tasks take to fade out, and then to fade back in, when the list switches.")]
    [SerializeField, Min(0f)] private float switchFadeTime = 0.5f;

    private enum QuestReality
    {
        YourReality,    // reality A: "Do this in your reality:"
        OtherReality,   // reality B: "Do this in the other reality:"
    }

    [System.Serializable]
    private class QuestStep
    {
        [Tooltip("Which reality this quest is done in (sets the title above it).")]
        public QuestReality reality = QuestReality.YourReality;
        [Tooltip("Text of the quest.")]
        public string text;
        [Tooltip("Task number the task scripts use to complete this quest. Give every quest its own number.")]
        [Min(1)] public int taskNumber = 1;
    }

    [Header("Quest sequence (one quest at a time)")]
    [Tooltip("When on: the task list shows ONE quest at a time, in the order below. Completing it shows the next " +
             "one (the title switches between 'your reality' and 'the other reality' as needed). " +
             "After the last one, the level is finished. Replaces the normal list and the 'your reality' tasks.")]
    [SerializeField] private bool useQuestSequence;
    [SerializeField] private string otherRealityTitleText = "Do this in the other reality:";
    [SerializeField] private QuestStep[] questSteps = new QuestStep[0];

    [System.Serializable]
    private class TaskDialogue
    {
        [Tooltip("Task that triggers these lines (1-3 for the normal tasks, 4+ for the 'your reality' tasks).")]
        [Min(1)] public int taskNumber = 1;
        [Tooltip("Lines shown one after another on the text label (GameCanvas/GUI/Text).")]
        [TextArea] public string[] messages = new string[0];
    }

    [Header("Dialogue after a task")]
    [Tooltip("Optional lines shown on the text label when a task is completed. " +
             "Voice lines from the Text Narrator play as usual and decide how long each line stays.")]
    [SerializeField] private TaskDialogue[] taskDialogues = new TaskDialogue[0];

    [Header("All tasks completed")]
    [Tooltip("Label that shows the closing messages (GameCanvas/GUI/Text).")]
    [SerializeField] private Text completionText;
    [SerializeField, TextArea] private string[] completionMessages =
    {
        "Congratulations",
        "You have completed the necessary tasks for this reality",
        "Proceed on to the next one",
    };
    [Tooltip("Only for messages WITHOUT a voice line: seconds each message stays on screen.")]
    [SerializeField, Min(0f)] private float messageHoldTime = 2.5f;
    [SerializeField] private string nextScene = "Scenes/Levels/Level2";
    [Tooltip("Seconds the screen takes to fade to black before loading the next scene.")]
    [SerializeField, Min(0f)] private float screenFadeOutTime = 1.5f;
    [Tooltip("Seconds the new scene takes to fade in from black.")]
    [SerializeField, Min(0f)] private float screenFadeInTime = 1.5f;

    [Header("End of the game (instead of the next scene)")]
    [Tooltip("On: after the closing messages the screen fades to black, the End Sound plays and the " +
             "game closes. Next Scene is not used.")]
    [SerializeField] private bool quitGameAtEnd;
    [Tooltip("Sound played in the dark before the game closes (e.g. a gunshot).")]
    [SerializeField] private AudioClip endSound;
    [SerializeField, Range(0f, 1f)] private float endSoundVolume = 1f;
    [Tooltip("Seconds of silence on the black screen before the End Sound.")]
    [SerializeField, Min(0f)] private float silenceBeforeEndSound = 1f;
    [Tooltip("Seconds to wait after the End Sound before the game closes.")]
    [SerializeField, Min(0f)] private float waitAfterEndSound = 1.5f;
    [Tooltip("Stops every other sound (music, TVs, goggles loop...) once the screen is black.")]
    [SerializeField] private bool stopOtherSoundsAtEnd = true;

    private bool[] completedTasks;
    private readonly System.Collections.Generic.HashSet<int> finishedTasks =
        new System.Collections.Generic.HashSet<int>();

    /// True once the task (regular or "your reality") has been completed.
    public bool IsTaskCompleted(int taskIndex)
    {
        return finishedTasks.Contains(taskIndex);
    }
    private bool levelFinished;

    private enum Stage
    {
        OtherReality,   // the normal task list
        Switching,
        YourReality,    // the single "your reality" task
        Done,
    }

    private Stage stage = Stage.OtherReality;
    private readonly System.Collections.Generic.Queue<string> dialogueQueue =
        new System.Collections.Generic.Queue<string>();
    private bool dialoguePlaying;
    private YourRealityTask currentYourRealityTask;

    private int questIndex = -1;
    private bool questReady;
    private TMP_Text questLabel;

    private void Awake()
    {
        if (tasks == null || tasks.Length == 0)
        {
            Debug.LogError("MindCanvasUI has no task text references assigned.", this);
            tasks = new TMP_Text[0];
        }

        completedTasks = new bool[tasks.Length];
    }

    /// True while the given task is on the list and not done yet.
    /// Task scripts check this so they do not get used up before their task is shown.
    public bool IsTaskAvailable(int taskIndex)
    {
        if (useQuestSequence)
        {
            return questReady && CurrentQuest != null && CurrentQuest.taskNumber - 1 == taskIndex;
        }

        if (IsYourRealityTask(taskIndex))
        {
            return stage == Stage.YourReality && currentYourRealityTask != null &&
                   currentYourRealityTask.taskNumber - 1 == taskIndex;
        }

        return stage == Stage.OtherReality && completedTasks != null &&
               taskIndex >= 0 && taskIndex < completedTasks.Length && !completedTasks[taskIndex];
    }

    private bool IsYourRealityTask(int taskIndex)
    {
        if (!useYourRealityTask || yourRealityTasks == null)
        {
            return false;
        }

        foreach (YourRealityTask step in yourRealityTasks)
        {
            if (step != null && step.taskNumber - 1 == taskIndex)
            {
                return true;
            }
        }

        return false;
    }

    public void CompleteTask(int taskIndex)
    {
        if (useQuestSequence)
        {
            if (IsTaskAvailable(taskIndex))
            {
                questReady = false;
                finishedTasks.Add(taskIndex);
                QueueTaskDialogue(taskIndex);
                StartCoroutine(NextQuest());
            }

            return;
        }

        if (IsYourRealityTask(taskIndex))
        {
            if (IsTaskAvailable(taskIndex))
            {
                finishedTasks.Add(taskIndex);
                QueueTaskDialogue(taskIndex);
                stage = Stage.Switching;
                StartCoroutine(FinishYourRealityTask());
            }

            return;
        }

        if (stage != Stage.OtherReality)
        {
            return;
        }

        if (tasks == null || taskIndex < 0 || taskIndex >= tasks.Length)
        {
            Debug.LogError(
                $"MindCanvasUI cannot complete task {taskIndex + 1}; this level has {tasks.Length} task(s).",
                this);
            return;
        }

        TMP_Text task = tasks[taskIndex];
        if (task == null)
        {
            Debug.LogError($"MindCanvasUI has no text assigned for task {taskIndex + 1}.", this);
            return;
        }

        if (completedTasks[taskIndex])
        {
            return;
        }

        completedTasks[taskIndex] = true;
        DrawStrikeLine(task);
        finishedTasks.Add(taskIndex);
        QueueTaskDialogue(taskIndex);

        // After each normal task, show its "your reality" task (if there is one for this step).
        YourRealityTask step = YourRealityTaskAfter(taskIndex);
        if (step != null)
        {
            currentYourRealityTask = step;
            stage = Stage.Switching;
            StartCoroutine(ShowYourRealityTask());
            return;
        }

        FinishLevelIfAllDone();
    }

    // --- Quest sequence -----------------------------------------------------------------------

    private QuestStep CurrentQuest =>
        questSteps != null && questIndex >= 0 && questIndex < questSteps.Length ? questSteps[questIndex] : null;

    private void Start()
    {
        if (!useQuestSequence)
        {
            return;
        }

        // One label shows the current quest; the other task labels are hidden.
        foreach (TMP_Text task in tasks)
        {
            if (task != null && questLabel == null)
            {
                questLabel = task;
            }
        }

        if (questLabel == null || questSteps == null || questSteps.Length == 0)
        {
            Debug.LogError("MindCanvasUI quest sequence needs at least one task label and one quest step.", this);
            return;
        }

        foreach (TMP_Text task in tasks)
        {
            if (task != null)
            {
                task.gameObject.SetActive(task == questLabel);
            }
        }

        if (missionTitle == null)
        {
            Debug.LogWarning("MindCanvasUI has no Mission Title assigned, so the title will not change.", this);
        }

        questIndex = 0;
        ShowQuest(CurrentQuest);
        questReady = true;
    }

    private void ShowQuest(QuestStep quest)
    {
        if (missionTitle != null)
        {
            missionTitle.text = quest.reality == QuestReality.YourReality ? yourRealityTitle : otherRealityTitleText;
        }

        questLabel.text = quest.text;
    }

    private IEnumerator NextQuest()
    {
        GameObject strike = DrawStrikeLine(questLabel);
        yield return new WaitForSeconds(switchDelay);

        questIndex++;
        if (CurrentQuest == null)
        {
            // That was the last quest.
            stage = Stage.Done;
            StartFinishLevel();
            yield break;
        }

        yield return FadeList(1f, 0f);
        Destroy(strike);
        ShowQuest(CurrentQuest);
        yield return FadeList(0f, 1f);
        questReady = true;
    }

    // The "your reality" task linked to the regular task that was just completed, if any.
    private YourRealityTask YourRealityTaskAfter(int taskIndex)
    {
        if (!useYourRealityTask || yourRealityTasks == null)
        {
            return null;
        }

        for (int i = 0; i < yourRealityTasks.Length; i++)
        {
            YourRealityTask step = yourRealityTasks[i];
            if (step == null || string.IsNullOrWhiteSpace(step.text))
            {
                continue;
            }

            int afterTask = step.afterTaskNumber > 0 ? step.afterTaskNumber : i + 1;
            if (afterTask - 1 == taskIndex)
            {
                return step;
            }
        }

        return null;
    }

    private void FinishLevelIfAllDone()
    {
        if (AllRequiredTasksCompleted())
        {
            stage = Stage.Done;
            StartFinishLevel();
        }
        else
        {
            stage = Stage.OtherReality;
        }
    }

    /// Raised once when the last task of the level is completed (before the closing messages).
    public event System.Action AllTasksCompleted;

    public bool AllTasksDone => levelFinished;

    private void StartFinishLevel()
    {
        if (!levelFinished)
        {
            levelFinished = true;
            AllTasksCompleted?.Invoke();
            StartCoroutine(FinishLevel());
        }
    }

    // --- Your reality task ------------------------------------------------------------------

    private string otherRealityTitle;
    private string[] originalTaskTexts;
    private bool[] originalTaskActive;
    private GameObject yourRealityStrike;

    private IEnumerator ShowYourRealityTask()
    {
        yield return new WaitForSeconds(switchDelay);

        TMP_Text label = FirstTaskLabel();
        if (label == null)
        {
            Debug.LogError("MindCanvasUI has no task label to show the 'your reality' task on.", this);
            FinishLevelIfAllDone();
            yield break;
        }

        yield return FadeList(1f, 0f);

        // Remember the normal list so it can be put back exactly as it was.
        originalTaskTexts = new string[tasks.Length];
        originalTaskActive = new bool[tasks.Length];
        for (int i = 0; i < tasks.Length; i++)
        {
            if (tasks[i] == null)
            {
                continue;
            }

            originalTaskTexts[i] = tasks[i].text;
            originalTaskActive[i] = tasks[i].gameObject.activeSelf;
            SetStrikeLinesVisible(tasks[i], false);
            tasks[i].gameObject.SetActive(tasks[i] == label);
        }

        if (missionTitle != null)
        {
            otherRealityTitle = missionTitle.text;
            missionTitle.text = yourRealityTitle;
        }
        else
        {
            Debug.LogWarning("MindCanvasUI has no Mission Title assigned, so the title will not change.", this);
        }

        label.text = currentYourRealityTask.text;
        yield return FadeList(0f, 1f);
        stage = Stage.YourReality;
    }

    private IEnumerator FinishYourRealityTask()
    {
        TMP_Text label = FirstTaskLabel();
        if (label != null)
        {
            yourRealityStrike = DrawStrikeLine(label);
        }

        yield return new WaitForSeconds(switchDelay);
        yield return FadeList(1f, 0f);

        // Back to the normal list: title, all tasks and their strike lines.
        if (yourRealityStrike != null)
        {
            Destroy(yourRealityStrike);
        }

        if (missionTitle != null && otherRealityTitle != null)
        {
            missionTitle.text = otherRealityTitle;
        }

        for (int i = 0; i < tasks.Length; i++)
        {
            if (tasks[i] == null)
            {
                continue;
            }

            tasks[i].text = originalTaskTexts[i];
            tasks[i].gameObject.SetActive(originalTaskActive[i]);
            SetStrikeLinesVisible(tasks[i], true);
        }

        yield return FadeList(0f, 1f);
        currentYourRealityTask = null;
        FinishLevelIfAllDone();
    }

    // Fades the mission title, the task labels and their strike lines together.
    // Uses the CanvasRenderer alpha, so the texts' own colours are left untouched.
    private IEnumerator FadeList(float from, float to)
    {
        if (switchFadeTime <= 0f)
        {
            SetListAlpha(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < switchFadeTime)
        {
            // Labels can be switched on/off between fades, so set every frame.
            SetListAlpha(Mathf.Lerp(from, to, elapsed / switchFadeTime));
            yield return null;
            elapsed += Time.deltaTime; // scaled: the fade waits while the game is paused
        }

        SetListAlpha(to);
    }

    private void SetListAlpha(float alpha)
    {
        if (missionTitle != null)
        {
            missionTitle.canvasRenderer.SetAlpha(alpha);
        }

        foreach (TMP_Text task in tasks)
        {
            if (task == null)
            {
                continue;
            }

            task.canvasRenderer.SetAlpha(alpha);
            foreach (Transform child in task.rectTransform)
            {
                if (child.name == StrikeLineName && child.TryGetComponent(out Graphic line))
                {
                    line.canvasRenderer.SetAlpha(alpha);
                }
            }
        }
    }

    // The single task is shown on the first task label that is in use.
    private TMP_Text FirstTaskLabel()
    {
        foreach (TMP_Text task in tasks)
        {
            if (task != null && task.gameObject.activeSelf)
            {
                return task;
            }
        }

        return null;
    }

    private static void SetStrikeLinesVisible(TMP_Text task, bool visible)
    {
        foreach (Transform child in task.rectTransform)
        {
            if (child.name == StrikeLineName)
            {
                child.gameObject.SetActive(visible);
            }
        }
    }

    // Every assigned, visible task must be completed. Hidden (inactive) task labels are ignored.
    private bool AllRequiredTasksCompleted()
    {
        for (int i = 0; i < tasks.Length; i++)
        {
            bool required = tasks[i] != null && tasks[i].gameObject.activeInHierarchy;
            if (required && !completedTasks[i])
            {
                return false;
            }
        }

        return true;
    }

    // --- Dialogue after a task ---------------------------------------------------------------

    private void QueueTaskDialogue(int taskIndex)
    {
        if (taskDialogues == null)
        {
            return;
        }

        foreach (TaskDialogue dialogue in taskDialogues)
        {
            if (dialogue == null || dialogue.taskNumber - 1 != taskIndex || dialogue.messages == null)
            {
                continue;
            }

            foreach (string message in dialogue.messages)
            {
                if (!string.IsNullOrWhiteSpace(message))
                {
                    dialogueQueue.Enqueue(message);
                }
            }
        }

        if (dialogueQueue.Count > 0 && !dialoguePlaying)
        {
            if (completionText == null)
            {
                Debug.LogError("MindCanvasUI has no Completion Text label to show task dialogue on.", this);
                dialogueQueue.Clear();
                return;
            }

            dialoguePlaying = true;
            StartCoroutine(PlayTaskDialogue());
        }
    }

    // Lines from several tasks done close together play one after another, not over each other.
    private IEnumerator PlayTaskDialogue()
    {
        IntroMessages.Cancel();
        completionText.gameObject.SetActive(true);

        while (dialogueQueue.Count > 0)
        {
            yield return fadeInOut.ShowText(completionText, dialogueQueue.Dequeue(), messageHoldTime);
        }

        fadeInOut.HideText(completionText);
        dialoguePlaying = false;
    }

    private IEnumerator FinishLevel()
    {
        // Let any task dialogue finish before the closing messages use the same label.
        while (dialoguePlaying)
        {
            yield return null;
        }

        // The completion messages use the same label as the intro, so stop the intro if it is still playing.
        IntroMessages.Cancel();

        if (completionText == null)
        {
            Debug.LogError("MindCanvasUI has no completion text assigned; loading the next scene directly.", this);
        }
        else
        {
            completionText.gameObject.SetActive(true);
            foreach (string message in completionMessages)
            {
                yield return fadeInOut.ShowText(completionText, message, messageHoldTime);
            }

            fadeInOut.HideText(completionText);
        }

        if (quitGameAtEnd)
        {
            SceneFader.FadeOutAndQuit(
                screenFadeOutTime, endSound, endSoundVolume, silenceBeforeEndSound,
                waitAfterEndSound, stopOtherSoundsAtEnd);
            yield break;
        }

        SceneFader.FadeToScene(nextScene, screenFadeOutTime, screenFadeInTime);
    }

    private GameObject DrawStrikeLine(TMP_Text task)
    {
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
        return line;
    }
}

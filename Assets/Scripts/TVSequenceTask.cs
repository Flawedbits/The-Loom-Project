using System.Collections;
using UnityEngine;

/// Put on any object in the scene (e.g. an empty "TV Puzzle"). The player points the remote
/// (a Hand Item in their hand) at the TVs and clicks to switch them off. They must be switched off
/// in the order of the list: a wrong TV switches back on every TV that was already off.
/// When all of them are off, the task is completed.
[DisallowMultipleComponent]
public class TVSequenceTask : MonoBehaviour
{
    [Header("TVs")]
    [Tooltip("The TVs in the order they have to be switched off (first = first to switch off). " +
             "Each needs a TV Video Screen and a collider to aim at.")]
    [SerializeField] private TVVideoScreen[] tvsInOrder = new TVVideoScreen[4];
    [Tooltip("Remote needed in the hand. Leave empty to accept any Hand Item.")]
    [SerializeField] private HandItem requiredRemote;
    [Tooltip("How far (in metres) the remote reaches.")]
    [SerializeField, Min(0.5f)] private float range = 15f;
    [Tooltip("Extra help aiming: a TV counts as aimed at if it is within this many degrees of the " +
             "centre of the view (0 = only exact aim at its collider).")]
    [SerializeField, Range(0f, 15f)] private float aimTolerance = 4f;
    [Tooltip("Seconds the wrong TV stays off before all TVs switch back on.")]
    [SerializeField, Min(0f)] private float wrongResetDelay = 0.6f;

    [Header("Buttons")]
    [Tooltip("Left mouse button presses the remote.")]
    [SerializeField] private bool useMouseClick = true;
    [Tooltip("The interact key (E) also presses the remote.")]
    [SerializeField] private bool useInteractKey = true;

    [Header("Sounds")]
    [Tooltip("Remote button click, every press.")]
    [SerializeField] private AudioClip clickSound;
    [Tooltip("A TV switching off (right order).")]
    [SerializeField] private AudioClip tvOffSound;
    [Tooltip("Wrong order: played when the TVs switch back on.")]
    [SerializeField] private AudioClip wrongSound;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;

    [Header("Task")]
    [Tooltip("Task completed when all TVs are off (1 = first task). 0 = no task.")]
    [SerializeField, Min(0)] private int taskNumber = 1;
    [Tooltip("On: the remote only works on the TVs while this task is on the list.")]
    [SerializeField] private bool onlyWhileTaskAvailable = true;
    [Tooltip("Optional sound when the task is completed.")]
    [SerializeField] private AudioClip completeSound;
    [SerializeField, Range(0f, 1f)] private float completeSoundVolume = 1f;
    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;

    private int nextIndex;
    private bool resetting;
    private bool completed;

    private void Awake()
    {
        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        if (tvsInOrder == null || tvsInOrder.Length == 0)
        {
            Debug.LogError("TVSequenceTask has no TVs assigned.", this);
            enabled = false;
            return;
        }

        foreach (TVVideoScreen tv in tvsInOrder)
        {
            if (tv == null)
            {
                Debug.LogError("TVSequenceTask has an empty slot in 'TVs In Order'.", this);
                enabled = false;
                return;
            }
        }
    }

    private void Start()
    {
        TurnAllOn();
    }

    private void Update()
    {
        if (completed || resetting || Time.timeScale <= 0f || !PressedRemote())
        {
            return;
        }

        HandItem remote = HandItem.Current;
        if (remote == null || remote.View == null || (requiredRemote != null && remote != requiredRemote))
        {
            return; // no remote in the hand
        }

        if (onlyWhileTaskAvailable && taskNumber > 0 && taskUI != null &&
            !taskUI.IsTaskAvailable(taskNumber - 1))
        {
            return;
        }

        PlayAt(clickSound, remote.View.position);

        TVVideoScreen tv = FindAimedTV(remote.View);
        if (tv != null)
        {
            Press(tv);
        }
    }

    private bool PressedRemote()
    {
        if (useMouseClick && Input.GetMouseButtonDown(0))
        {
            return true;
        }

        if (!useInteractKey)
        {
            return false;
        }

        KeyCode interactKey = CustomInputManager.IM != null ? CustomInputManager.IM.grab : KeyCode.E;
        return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(interactKey);
    }

    private TVVideoScreen FindAimedTV(Transform view)
    {
        Camera viewCamera = view.GetComponent<Camera>();
        int mask = viewCamera != null ? viewCamera.cullingMask : Physics.DefaultRaycastLayers;

        // 1) Exact aim: first thing the ray hits (looking through the player's own body).
        RaycastHit[] hits = Physics.RaycastAll(view.position, view.forward, range, mask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<Fragsurf.Movement.SurfCharacter>() != null)
            {
                continue;
            }

            TVVideoScreen hitTV = hit.collider.GetComponentInParent<TVVideoScreen>();
            if (hitTV != null && System.Array.IndexOf(tvsInOrder, hitTV) >= 0)
            {
                return hitTV;
            }

            break; // something else is in the way
        }

        // 2) Close enough to the centre of the view.
        if (aimTolerance <= 0f)
        {
            return null;
        }

        TVVideoScreen best = null;
        float bestAngle = aimTolerance;
        foreach (TVVideoScreen tv in tvsInOrder)
        {
            Vector3 toTV = TVCentre(tv) - view.position;
            if (toTV.magnitude > range)
            {
                continue;
            }

            float angle = Vector3.Angle(view.forward, toTV);
            if (angle <= bestAngle)
            {
                best = tv;
                bestAngle = angle;
            }
        }

        return best;
    }

    private static Vector3 TVCentre(TVVideoScreen tv)
    {
        Renderer[] renderers = tv.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return tv.transform.position;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds.center;
    }

    private void Press(TVVideoScreen tv)
    {
        if (!tv.IsOn)
        {
            return; // already off
        }

        tv.SetOn(false);

        if (tv == tvsInOrder[nextIndex])
        {
            PlayAt(tvOffSound, tv.transform.position);
            nextIndex++;
            if (nextIndex >= tvsInOrder.Length)
            {
                Complete();
            }

            return;
        }

        // Wrong order: everything back on.
        StartCoroutine(ResetAfterWrong());
    }

    private IEnumerator ResetAfterWrong()
    {
        resetting = true;
        yield return new WaitForSeconds(wrongResetDelay);

        TurnAllOn();
        if (wrongSound != null)
        {
            TaskSound.Play(wrongSound, soundVolume);
        }

        resetting = false;
    }

    private void TurnAllOn()
    {
        nextIndex = 0;
        foreach (TVVideoScreen tv in tvsInOrder)
        {
            if (tv != null)
            {
                tv.SetOn(true);
            }
        }
    }

    private void Complete()
    {
        completed = true;
        if (taskNumber > 0 && taskUI != null)
        {
            taskUI.CompleteTask(taskNumber - 1);
        }

        TaskSound.Play(completeSound, completeSoundVolume);
        Debug.Log("TVSequenceTask: all TVs switched off in the right order.", this);
    }

    private void PlayAt(AudioClip clip, Vector3 position)
    {
        if (clip != null)
        {
            AudioSource.PlayClipAtPoint(clip, position, soundVolume * GameVolume.SoundEffects);
        }
    }
}

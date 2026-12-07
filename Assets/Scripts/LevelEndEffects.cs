using System.Collections;
using UnityEngine;

/// Put on any object in the scene. When the last task of the level is done, the chosen objects
/// (e.g. the TVs) explode one after another with the explosion effect, and the skybox changes.
[DisallowMultipleComponent]
public class LevelEndEffects : MonoBehaviour
{
    [Header("Explosions")]
    [Tooltip("Objects that explode and disappear (e.g. the TVs).")]
    [SerializeField] private GameObject[] objectsToExplode = new GameObject[0];
    [Tooltip("Explosion effect (e.g. the Boom prefab from Cartoon explosion BOOM).")]
    [SerializeField] private GameObject explosionEffect;
    [Tooltip("Size of the explosion effect.")]
    [SerializeField, Min(0.01f)] private float effectScale = 1f;
    [Tooltip("Seconds before each explosion effect is removed.")]
    [SerializeField, Min(0.1f)] private float effectLifetime = 3f;
    [Tooltip("Optional explosion sound, played at each object.")]
    [SerializeField] private AudioClip explosionSound;
    [SerializeField, Range(0f, 1f)] private float explosionVolume = 1f;
    [Tooltip("Seconds after the last task before the first explosion.")]
    [SerializeField, Min(0f)] private float delayBeforeExplosions = 0.5f;
    [Tooltip("Seconds between one explosion and the next (0 = all at once).")]
    [SerializeField, Min(0f)] private float timeBetweenExplosions = 0.25f;

    [Header("Reality B")]
    [Tooltip("Before anything explodes, the goggles are put on (reality B view) and can't be taken off.")]
    [SerializeField] private bool forceRealityB = true;
    [Tooltip("Seconds to wait after switching to reality B before the rest starts.")]
    [SerializeField, Min(0f)] private float waitAfterRealityB = 0.5f;

    [Header("Make the player watch")]
    [Tooltip("Turns the player's view to the exploding objects and ignores the mouse meanwhile.")]
    [SerializeField] private bool forceLookAtExplosions = true;
    [Tooltip("On: the view follows each object as it explodes. Off: looks at the middle of all of them.")]
    [SerializeField] private bool followEachExplosion;
    [Tooltip("Seconds the view takes to turn (smaller = faster).")]
    [SerializeField, Min(0.01f)] private float lookTurnTime = 0.4f;
    [Tooltip("The player can't walk, jump or switch goggles while watching.")]
    [SerializeField] private bool lockMovement = true;
    [Tooltip("Seconds the player keeps watching after the last explosion.")]
    [SerializeField, Min(0f)] private float watchTimeAfter = 1.5f;
    [Tooltip("On: the player stays locked until the next level loads. Off: control comes back after watching.")]
    [SerializeField] private bool keepLockedUntilNextLevel;

    [Header("Skybox")]
    [Tooltip("New skybox for reality A (goggles off). Empty = no change.")]
    [SerializeField] private Material newSkyboxRealityA;
    [Tooltip("New skybox for reality B (goggles on). Empty = uses the reality A one.")]
    [SerializeField] private Material newSkyboxRealityB;
    [Tooltip("Seconds after the last task before the skybox changes.")]
    [SerializeField, Min(0f)] private float delayBeforeSkybox = 0.5f;

    [Tooltip("Task list UI. Found automatically in the scene if left empty.")]
    [SerializeField] private MindCanvasUI taskUI;

    private bool started;
    private bool skyboxChanged;

    private void Awake()
    {
        if (taskUI == null)
        {
            taskUI = FindFirstObjectByType<MindCanvasUI>(FindObjectsInactive.Include);
        }

        if (taskUI == null)
        {
            Debug.LogError("LevelEndEffects could not find a MindCanvasUI.", this);
        }
    }

    private void OnEnable()
    {
        if (taskUI != null)
        {
            taskUI.AllTasksCompleted += Play;
            if (taskUI.AllTasksDone)
            {
                Play();
            }
        }
    }

    private void OnDisable()
    {
        if (taskUI != null)
        {
            taskUI.AllTasksCompleted -= Play;
        }

        QuantumGoggles.RealityChanged -= ApplySkybox;
    }

    private void OnDestroy()
    {
        if (started && lockMovement)
        {
            QuantumGoggles.LockControls(false);
        }
    }

    /// Starts the end effects (also callable from elsewhere).
    public void Play()
    {
        if (started)
        {
            return;
        }

        started = true;
        StartCoroutine(Explosions());
        StartCoroutine(ChangeSkybox());
    }

    private IEnumerator Explosions()
    {
        PlayerAiming aiming = forceLookAtExplosions ? FindFirstObjectByType<PlayerAiming>() : null;
        if (forceLookAtExplosions && aiming == null)
        {
            Debug.LogWarning("LevelEndEffects could not find PlayerAiming; the view will not be turned.", this);
        }

        if (lockMovement)
        {
            QuantumGoggles.LockControls(true);
        }

        // Switch to the reality B view first, and keep it there.
        QuantumGoggles goggles = forceRealityB ? FindFirstObjectByType<QuantumGoggles>() : null;
        bool couldToggleGoggles = goggles != null && goggles.CanToggleGoggles;
        if (forceRealityB && goggles == null)
        {
            Debug.LogWarning("LevelEndEffects could not find the QuantumGoggles; staying in the current reality.", this);
        }

        if (goggles != null)
        {
            goggles.CanToggleGoggles = false;
            if (!goggles.GogglesOn)
            {
                goggles.SetGoggles(true);
                yield return new WaitForSeconds(waitAfterRealityB);
            }
        }

        // Turn to the first object (or the middle of all) before anything explodes.
        if (aiming != null)
        {
            aiming.ForceLookAt(followEachExplosion ? FirstTargetCentre() : AllTargetsCentre(), lookTurnTime);
        }

        yield return new WaitForSeconds(delayBeforeExplosions);

        foreach (GameObject target in objectsToExplode)
        {
            if (target == null)
            {
                continue;
            }

            Vector3 position = Centre(target);
            if (aiming != null && followEachExplosion)
            {
                aiming.ForceLookAt(position, lookTurnTime);
                yield return new WaitForSeconds(lookTurnTime);
            }

            ExplosionEffect.Spawn(explosionEffect, position, effectScale, effectLifetime);
            if (explosionSound != null)
            {
                AudioSource.PlayClipAtPoint(explosionSound, position, explosionVolume * GameVolume.SoundEffects);
            }

            Destroy(target);

            if (timeBetweenExplosions > 0f)
            {
                yield return new WaitForSeconds(timeBetweenExplosions);
            }
        }

        yield return new WaitForSeconds(watchTimeAfter);

        if (!keepLockedUntilNextLevel)
        {
            if (goggles != null)
            {
                goggles.CanToggleGoggles = couldToggleGoggles;
            }

            if (aiming != null)
            {
                aiming.ReleaseLook();
            }

            if (lockMovement)
            {
                QuantumGoggles.LockControls(false);
            }
        }
    }

    private Vector3 FirstTargetCentre()
    {
        foreach (GameObject target in objectsToExplode)
        {
            if (target != null)
            {
                return Centre(target);
            }
        }

        return transform.position;
    }

    private Vector3 AllTargetsCentre()
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (GameObject target in objectsToExplode)
        {
            if (target != null)
            {
                sum += Centre(target);
                count++;
            }
        }

        return count > 0 ? sum / count : transform.position;
    }

    private static Vector3 Centre(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return target.transform.position;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds.center;
    }

    private IEnumerator ChangeSkybox()
    {
        if (newSkyboxRealityA == null && newSkyboxRealityB == null)
        {
            yield break;
        }

        yield return new WaitForSeconds(delayBeforeSkybox);

        // The normal reality skybox switcher would put the old skybox back when the goggles change.
        foreach (RealitySkybox switcher in FindObjectsByType<RealitySkybox>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            switcher.enabled = false;
        }

        skyboxChanged = true;
        QuantumGoggles.RealityChanged += ApplySkybox;
        ApplySkybox(QuantumGoggles.IsRealityBActive);
    }

    private void ApplySkybox(bool realityBActive)
    {
        if (!skyboxChanged)
        {
            return;
        }

        Material skybox = realityBActive && newSkyboxRealityB != null ? newSkyboxRealityB : newSkyboxRealityA;
        if (skybox == null)
        {
            skybox = newSkyboxRealityB;
        }

        if (skybox != null && RenderSettings.skybox != skybox)
        {
            RenderSettings.skybox = skybox;
            DynamicGI.UpdateEnvironment();
        }
    }
}

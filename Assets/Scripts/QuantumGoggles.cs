using Fragsurf.Movement;
using System;
using UnityEngine;
using UnityEngine.Video;

[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(SurfCharacter))]
public class QuantumGoggles : MonoBehaviour
{
    private const string RealityALayerName = "RealityA";
    private const string RealityBLayerName = "RealityB";
    private const string RealityBPlayerLayerName = "RealityBPlayer";

    [SerializeField, Tooltip("Keeps the player bodies at the same position in both realities.")]
    private bool keepBodiesTogether;
    [SerializeField, Tooltip("When off, the goggles key (F) does nothing in this scene.")]
    private bool canToggleGoggles = true;
    [SerializeField, Tooltip("TESTING ONLY: lets the player walk and look around while the goggles are on.")]
    private bool allowMovementInRealityB;
    [SerializeField, Tooltip("Lets the player move the mouse to look around while the goggles are on " +
                             "(walking stays locked unless Allow Movement In Reality B is also on).")]
    private bool allowLookInRealityB;
    [SerializeField, Tooltip("Lets the player grab and drop objects while the goggles are on.")]
    private bool allowGrabInRealityB;
    [SerializeField] private Canvas realityBCanvas;
    [SerializeField] private VideoPlayer realityBVideoPlayer;

    private Camera playerCamera;
    private Transform cameraHolder;
    private SurfCharacter movementController;
    private SurfCharacter parallelMovementController;
    private GameObject parallelBody;
    private Transform parallelHoldArea;
    private Vector3 cameraHolderLocalPosition;
    private Quaternion cameraHolderLocalRotation;
    private int realityACullingMask;
    private int realityBCullingMask;
    private int realityALayer;
    private int realityBLayer;
    private int realityBPlayerLayer;
    private int originalPlayerLayer;
    private bool previousRealityACollision;
    private bool previousRealityBPlayerCollision;
    private bool previousCrossRealityCollision;
    private bool previousPlayerAcrossRealityCollision;
    private bool movementWasEnabled;
    private bool initialized;
    private bool parallelBodyNeedsReactivation;

    public bool GogglesOn { get; private set; }
    public bool CanToggleGoggles
    {
        get => canToggleGoggles;
        set => canToggleGoggles = value;
    }
    public Transform ParallelBody => parallelBody != null ? parallelBody.transform : null;
    public static bool IsRealityBActive { get; private set; }
    /// True during a cutscene: the player can't walk, jump or switch the goggles.
    public static bool ControlsLocked { get; private set; }

    /// Locks or unlocks the player's movement keys and the goggles (e.g. for a cutscene).
    public static void LockControls(bool locked)
    {
        ControlsLocked = locked;
        foreach (QuantumGoggles goggles in FindObjectsByType<QuantumGoggles>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (goggles.initialized)
            {
                goggles.ApplyMovementEnabled();
            }
        }
    }
    /// True when the testing toggle allows walking and looking around in reality B.
    public static bool MovementAllowedInRealityB { get; private set; }
    /// True when the camera may be turned while the goggles are on.
    public static bool LookAllowedInRealityB { get; private set; }
    /// True when objects may be grabbed while the goggles are on.
    public static bool GrabAllowedInRealityB { get; private set; }
    public static event Action<bool> RealityChanged;

    private void Awake()
    {
        ControlsLocked = false; // a lock from the previous level does not carry over
        movementController = GetComponent<SurfCharacter>();
        playerCamera = GetComponentInChildren<Camera>(true);

        if (movementController == null)
        {
            Debug.LogError("QuantumGoggles requires a SurfCharacter movement controller.", this);
            enabled = false;
            return;
        }

        if (playerCamera == null)
        {
            Debug.LogError("QuantumGoggles could not find a Camera on the player or its children.", this);
            enabled = false;
            return;
        }

        PlayerAiming playerAiming = playerCamera.GetComponentInParent<PlayerAiming>();
        if (playerAiming == null)
        {
            Debug.LogError("QuantumGoggles could not find PlayerAiming on the camera hierarchy.", this);
            enabled = false;
            return;
        }

        cameraHolder = playerAiming.transform;
        cameraHolderLocalPosition = cameraHolder.localPosition;
        cameraHolderLocalRotation = cameraHolder.localRotation;
        ResolveRealityBCanvas();
        DisableRealityBCanvasRaycasts();
        ConfigureRealityBVideoLoop();
        if (realityBCanvas == null)
        {
            Debug.LogError("QuantumGoggles requires the Reality B goggles Canvas.", this);
        }

        realityALayer = LayerMask.NameToLayer(RealityALayerName);
        realityBLayer = LayerMask.NameToLayer(RealityBLayerName);
        realityBPlayerLayer = LayerMask.NameToLayer(RealityBPlayerLayerName);
        if (realityALayer < 0 || realityBLayer < 0 || realityBPlayerLayer < 0)
        {
            Debug.LogError(
                $"QuantumGoggles requires the '{RealityALayerName}', '{RealityBLayerName}', and " +
                $"'{RealityBPlayerLayerName}' layers.",
                this);
            enabled = false;
            return;
        }

        originalPlayerLayer = gameObject.layer;
        gameObject.layer = realityALayer;
        CreateParallelBody();
        ConfigureRealityCollisions();

        int realityALayerMask = 1 << realityALayer;
        int realityBLayerMask = 1 << realityBLayer;
        int realityBPlayerLayerMask = 1 << realityBPlayerLayer;
        int sharedLayers = playerCamera.cullingMask &
                           ~(realityALayerMask | realityBLayerMask | realityBPlayerLayerMask);
        realityACullingMask = sharedLayers | realityALayerMask;
        realityBCullingMask = sharedLayers | realityBLayerMask;

        movementWasEnabled = movementController.enabled;
        initialized = true;

        PickUpController pickupController = playerCamera.GetComponent<PickUpController>();
        if (pickupController != null)
        {
            pickupController.ConfigureParallelReality(
                this,
                parallelHoldArea,
                realityALayer,
                realityBLayer);
        }
        else
        {
            Debug.LogError("QuantumGoggles requires a PickUpController on the player camera.", this);
        }

        SetGoggles(false);
    }

    private void Update()
    {
        // The goggles' video sound follows the music slider (it can change in the pause menu).
        if (realityBVideoPlayer != null && realityBVideoPlayer.audioOutputMode == VideoAudioOutputMode.Direct)
        {
            for (ushort track = 0; track < realityBVideoPlayer.audioTrackCount; track++)
            {
                realityBVideoPlayer.SetDirectAudioVolume(track, GameVolume.Music);
            }
        }

        // Picks up changes to the testing toggle made in the Inspector during Play mode.
        LookAllowedInRealityB = allowLookInRealityB || allowMovementInRealityB;
        GrabAllowedInRealityB = allowGrabInRealityB;

        if (MovementAllowedInRealityB != allowMovementInRealityB)
        {
            MovementAllowedInRealityB = allowMovementInRealityB;
            if (initialized && GogglesOn)
            {
                ApplyMovementEnabled();
            }
        }

        KeyCode toggleKey = CustomInputManager.IM != null
            ? CustomInputManager.IM.googles
            : KeyCode.F;
        if (canToggleGoggles && !ControlsLocked && Time.timeScale > 0f && Input.GetKeyDown(toggleKey))
        {
            ToggleGoggles();
        }
    }

    private void LateUpdate()
    {
        if (parallelBody == null)
        {
            return;
        }

        parallelBody.transform.rotation = transform.rotation;
        if (keepBodiesTogether)
        {
            Transform activeBody = GogglesOn ? parallelBody.transform : transform;
            Transform inactiveBody = GogglesOn ? transform : parallelBody.transform;
            inactiveBody.position = activeBody.position;
        }

        parallelHoldArea.SetPositionAndRotation(
            GetParallelInteractionOrigin() +
            playerCamera.transform.forward * 2.79f,
            playerCamera.transform.rotation);

        if (parallelMovementController.collider != null)
        {
            parallelMovementController.collider.gameObject.name = "ParallelPlayerCollider";
        }
    }

    private void OnEnable()
    {
        if (!initialized || !parallelBodyNeedsReactivation)
        {
            return;
        }

        cameraHolder.SetParent(transform, false);
        cameraHolder.localPosition = cameraHolderLocalPosition;
        cameraHolder.localRotation = cameraHolderLocalRotation;
        playerCamera.cullingMask = realityACullingMask;
        parallelBody.SetActive(true);
        parallelBodyNeedsReactivation = false;
        movementController.enabled = movementWasEnabled;
        parallelMovementController.enabled = movementWasEnabled;
        movementController.inputEnabled = true;
        parallelMovementController.inputEnabled = true;
    }

    public void ToggleGoggles()
    {
        SetGoggles(!GogglesOn);
    }

    public Vector3 GetParallelInteractionOrigin()
    {
        if (parallelBody == null)
        {
            Debug.LogError("The parallel body has not been initialized.", this);
            return playerCamera.transform.position;
        }

        return GetInteractionOrigin(parallelBody.transform);
    }

    public Vector3 GetRealityAInteractionOrigin()
    {
        return GetInteractionOrigin(transform);
    }

    private Vector3 GetInteractionOrigin(Transform targetBody)
    {
        Transform sourceBody = GogglesOn && parallelBody != null
            ? parallelBody.transform
            : transform;
        Vector3 cameraOffset = Quaternion.Inverse(sourceBody.rotation) *
                               (playerCamera.transform.position - sourceBody.position);
        return targetBody.position + targetBody.rotation * cameraOffset;
    }

    public void SetGoggles(bool gogglesOn)
    {
        if (!initialized)
        {
            Debug.LogError("QuantumGoggles cannot change state before initialization.", this);
            return;
        }

        // Height of the view above the reality A body's feet (lower while crouched)
        float viewHeightAboveFeet = 0f;
        bool keepViewHeight = false;
        if (gogglesOn && !GogglesOn &&
            TryGetFeetHeight(movementController, out float realityAFeet))
        {
            viewHeightAboveFeet = cameraHolder.position.y - realityAFeet;
            keepViewHeight = true;
        }

        GogglesOn = gogglesOn;
        IsRealityBActive = gogglesOn;
        cameraHolder.SetParent(gogglesOn ? parallelBody.transform : transform, false);
        cameraHolder.localPosition = cameraHolderLocalPosition;
        cameraHolder.localRotation = cameraHolderLocalRotation;

        if (keepViewHeight && TryGetFeetHeight(parallelMovementController, out float realityBFeet))
        {
            Vector3 viewPosition = cameraHolder.position;
            viewPosition.y = realityBFeet + viewHeightAboveFeet;
            cameraHolder.position = viewPosition;
        }
        playerCamera.cullingMask = gogglesOn ? realityBCullingMask : realityACullingMask;
        SetRealityBCanvasActive(gogglesOn);

        ApplyMovementEnabled();
        RealityChanged?.Invoke(gogglesOn);
    }

    private void ApplyMovementEnabled()
    {
        // Keep both bodies simulated (so a jump finishes and they fall to the ground);
        // only the player's keys are switched off while the goggles are on.
        bool inputEnabled = (!GogglesOn || allowMovementInRealityB) && !ControlsLocked;
        movementController.enabled = movementWasEnabled;
        parallelMovementController.enabled = movementWasEnabled;
        movementController.inputEnabled = inputEnabled;
        parallelMovementController.inputEnabled = inputEnabled;
    }

    private static bool TryGetFeetHeight(SurfCharacter body, out float feetHeight)
    {
        Collider bodyCollider = body != null ? body.collider : null;
        feetHeight = bodyCollider != null ? bodyCollider.bounds.min.y : 0f;
        return bodyCollider != null;
    }

    private void SetRealityBCanvasActive(bool active)
    {
        if (realityBCanvas != null)
        {
            if (!realityBCanvas.gameObject.activeSelf)
            {
                realityBCanvas.gameObject.SetActive(true);
            }

            realityBCanvas.enabled = active;
        }

        ApplyRealityBVideoMute();
    }

    private void ResolveRealityBCanvas()
    {
        if (realityBCanvas != null)
        {
            return;
        }

        foreach (Canvas candidate in FindObjectsOfType<Canvas>(true))
        {
            string canvasName = candidate.gameObject.name;
            if (canvasName.IndexOf("Googles", StringComparison.OrdinalIgnoreCase) >= 0 ||
                canvasName.IndexOf("Goggles", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                realityBCanvas = candidate;
                return;
            }
        }
    }

    // The goggles overlay is visual only; it must never block clicks on other UI (e.g. the pause menu).
    private void DisableRealityBCanvasRaycasts()
    {
        if (realityBCanvas == null)
        {
            return;
        }

        foreach (UnityEngine.UI.Graphic graphic in
                 realityBCanvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
        {
            graphic.raycastTarget = false;
        }

        foreach (UnityEngine.UI.GraphicRaycaster raycaster in
                 realityBCanvas.GetComponentsInChildren<UnityEngine.UI.GraphicRaycaster>(true))
        {
            raycaster.enabled = false;
        }
    }

    private void ConfigureRealityBVideoLoop()
    {
        if (realityBVideoPlayer == null && realityBCanvas != null)
        {
            realityBVideoPlayer = realityBCanvas.GetComponentInChildren<VideoPlayer>(true);
        }

        if (realityBCanvas != null)
        {
            // Keep the overlay object active (hidden by disabling the Canvas) so the video
            // is already playing the first time the goggles are turned on.
            realityBCanvas.enabled = false;
            realityBCanvas.gameObject.SetActive(true);
        }

        if (realityBVideoPlayer != null)
        {
            realityBVideoPlayer.isLooping = true;
            realityBVideoPlayer.prepareCompleted += _ => ApplyRealityBVideoMute();
            if (!realityBVideoPlayer.isPlaying)
            {
                realityBVideoPlayer.Play();
            }
        }
    }

    // The video runs all the time; its sound is only heard while the goggles are on.
    private void ApplyRealityBVideoMute()
    {
        if (realityBVideoPlayer == null ||
            realityBVideoPlayer.audioOutputMode != VideoAudioOutputMode.Direct)
        {
            return;
        }

        bool mute = !GogglesOn;
        for (ushort track = 0; track < realityBVideoPlayer.audioTrackCount; track++)
        {
            realityBVideoPlayer.SetDirectAudioMute(track, mute);
            realityBVideoPlayer.SetDirectAudioVolume(track, GameVolume.Music); // goggles ambience: music slider
        }
    }

    private void CreateParallelBody()
    {
        parallelBody = new GameObject("Reality B Body");
        parallelBody.SetActive(false);
        parallelBody.layer = realityBPlayerLayer;
        parallelBody.transform.SetPositionAndRotation(transform.position, transform.rotation);

        parallelMovementController = parallelBody.AddComponent<SurfCharacter>();
        parallelMovementController.colliderSize = movementController.colliderSize;
        parallelMovementController.weight = movementController.weight;
        parallelMovementController.rigidbodyPushForce = movementController.rigidbodyPushForce;
        parallelMovementController.solidCollider = movementController.solidCollider;
        parallelMovementController.viewTransform = cameraHolder;
        parallelMovementController.playerRotationTransform = parallelBody.transform;
        parallelMovementController.crouchingHeightMultiplier = movementController.crouchingHeightMultiplier;
        parallelMovementController.crouchingSpeed = movementController.crouchingSpeed;
        parallelMovementController.crouchingEnabled = movementController.crouchingEnabled;
        parallelMovementController.slidingEnabled = movementController.slidingEnabled;
        parallelMovementController.laddersEnabled = movementController.laddersEnabled;
        parallelMovementController.supportAngledLadders = movementController.supportAngledLadders;
        parallelMovementController.useStepOffset = movementController.useStepOffset;
        parallelMovementController.stepOffset = movementController.stepOffset;
        parallelMovementController.movementConfig = movementController.movementConfig;

        GameObject holdAreaObject = new GameObject("ParallelHoldArea");
        holdAreaObject.layer = realityBPlayerLayer;
        parallelHoldArea = holdAreaObject.transform;
        parallelHoldArea.SetParent(parallelBody.transform, false);

        parallelBody.SetActive(true);
    }

    private void ConfigureRealityCollisions()
    {
        previousRealityACollision = Physics.GetIgnoreLayerCollision(realityALayer, realityALayer);
        previousRealityBPlayerCollision =
            Physics.GetIgnoreLayerCollision(realityBPlayerLayer, realityBLayer);
        previousCrossRealityCollision = Physics.GetIgnoreLayerCollision(realityALayer, realityBLayer);
        previousPlayerAcrossRealityCollision =
            Physics.GetIgnoreLayerCollision(realityALayer, realityBPlayerLayer);

        Physics.IgnoreLayerCollision(realityALayer, realityALayer, false);
        Physics.IgnoreLayerCollision(realityBPlayerLayer, realityBLayer, false);
        Physics.IgnoreLayerCollision(realityALayer, realityBLayer, true);
        Physics.IgnoreLayerCollision(realityALayer, realityBPlayerLayer, true);
    }

    private void OnDisable()
    {
        if (!initialized)
        {
            return;
        }

        GogglesOn = false;
        IsRealityBActive = false;
        SetRealityBCanvasActive(false);
        // When the scene is unloading (or Play mode stops), Unity may already have destroyed
        // the camera or the reality B body, so only touch what still exists.
        if (gameObject.activeInHierarchy && cameraHolder != null)
        {
            cameraHolder.SetParent(transform, false);
            cameraHolder.localPosition = cameraHolderLocalPosition;
            cameraHolder.localRotation = cameraHolderLocalRotation;
        }
        else if (parallelBody != null)
        {
            parallelBody.SetActive(false);
            parallelBodyNeedsReactivation = true;
        }

        if (playerCamera != null)
        {
            playerCamera.cullingMask = realityACullingMask;
        }

        if (movementController != null)
        {
            movementController.enabled = movementWasEnabled;
            movementController.inputEnabled = true;
        }

        if (parallelMovementController != null)
        {
            parallelMovementController.enabled = movementWasEnabled;
            parallelMovementController.inputEnabled = true;
        }

        RealityChanged?.Invoke(false);
    }

    private void OnDestroy()
    {
        if (realityALayer >= 0)
        {
            Physics.IgnoreLayerCollision(realityALayer, realityALayer, previousRealityACollision);
        }

        if (realityBPlayerLayer >= 0 && realityBLayer >= 0)
        {
            Physics.IgnoreLayerCollision(
                realityBPlayerLayer,
                realityBLayer,
                previousRealityBPlayerCollision);
        }

        if (realityALayer >= 0 && realityBLayer >= 0)
        {
            Physics.IgnoreLayerCollision(
                realityALayer,
                realityBLayer,
                previousCrossRealityCollision);
        }

        if (realityALayer >= 0 && realityBPlayerLayer >= 0)
        {
            Physics.IgnoreLayerCollision(
                realityALayer,
                realityBPlayerLayer,
                previousPlayerAcrossRealityCollision);
        }

        if (initialized)
        {
            gameObject.layer = originalPlayerLayer;
        }

        if (parallelBody != null)
        {
            Destroy(parallelBody);
        }
    }
}

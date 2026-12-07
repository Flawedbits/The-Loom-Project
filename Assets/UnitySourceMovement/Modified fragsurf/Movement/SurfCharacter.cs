using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;

namespace Fragsurf.Movement {

    /// <summary>
    /// Easily add a surfable character to the scene
    /// </summary>
    [AddComponentMenu ("Fragsurf/Surf Character")]
    public class SurfCharacter : MonoBehaviour, ISurfControllable {

        public enum ColliderType {
            Capsule,
            Box
        }

        ///// Fields /////

        [Header("Physics Settings")]
        public Vector3 colliderSize = new Vector3 (1f, 2f, 1f);
        [HideInInspector] public ColliderType collisionType { get { return ColliderType.Box; } } // Capsule doesn't work anymore; I'll have to figure out why some other time, sorry.
        public float weight = 75f;
        public float rigidbodyPushForce = 2f;
        public bool solidCollider = false;

        /// When false the player's keys are ignored, but gravity and a jump's momentum keep working
        /// (used by the goggles: disabling the whole component froze the player mid-air).
        /// While grounded with input off, the player stops instead of sliding.
        [HideInInspector] public bool inputEnabled = true;

        [Header("View Settings")]
        public Transform viewTransform;
        public Transform playerRotationTransform;

        [Header ("Crouching setup")]
        public float crouchingHeightMultiplier = 0.5f;
        public float crouchingSpeed = 10f;
        float defaultHeight;
        bool allowCrouch = true; // This is separate because you shouldn't be able to toggle crouching on and off during gameplay for various reasons

        [Header ("Features")]
        public bool crouchingEnabled = true;
        public bool slidingEnabled = false;
        public bool laddersEnabled = true;
        public bool supportAngledLadders = true;

        [Header ("Step offset (can be buggy, enable at your own risk)")]
        public bool useStepOffset = false;
        public float stepOffset = 0.35f;

        [Header ("Anti-stuck")]
        [Tooltip ("If the player stays stuck inside furniture/walls, move them to the nearest free spot.")]
        public bool autoUnstuck = true;
        [Tooltip ("Seconds the player has to be stuck before being freed.")]
        public float unstuckAfter = 0.3f;
        [Tooltip ("How deep (metres) the player must be inside something to count as stuck.")]
        public float stuckDepth = 0.05f;

        private float _stuckTime;
        private static readonly Collider[] _stuckOverlaps = new Collider [64];

        [Header ("Movement Config")]
        [SerializeField]
        public MovementConfig movementConfig;
        
        private GameObject _groundObject;
        private Vector3 _baseVelocity;
        private Collider _collider;
        private Vector3 _angles;
        private Vector3 _startPosition;
        private GameObject _colliderObject;
        private GameObject _cameraWaterCheckObject;
        private CameraWaterCheck _cameraWaterCheck;

        private MoveData _moveData = new MoveData ();
        private SurfController _controller = new SurfController ();

        private Rigidbody rb;

        private List<Collider> triggers = new List<Collider> ();
        private int numberOfTriggers = 0;

        private bool underwater = false;

        ///// Properties /////

        public MoveType moveType { get { return MoveType.Walk; } }
        public MovementConfig moveConfig { get { return movementConfig; } }
        public MoveData moveData { get { return _moveData; } }
        public new Collider collider { get { return _collider; } }

        public GameObject groundObject {

            get { return _groundObject; }
            set { _groundObject = value; }

        }

        public Vector3 baseVelocity { get { return _baseVelocity; } }

        public Vector3 forward { get { return viewTransform.forward; } }
        public Vector3 right { get { return viewTransform.right; } }
        public Vector3 up { get { return viewTransform.up; } }

        Vector3 prevPosition;

        ///// Methods /////

		private void OnDrawGizmos()
		{
			Gizmos.color = Color.red;
			Gizmos.DrawWireCube( transform.position, colliderSize );
		}
		
        private void Awake () {
            
            _controller.playerTransform = playerRotationTransform;
            
            if (viewTransform != null) {

                _controller.camera = viewTransform;
                _controller.cameraYPos = viewTransform.localPosition.y;

            }

        }

        private void Start () {
            
            _colliderObject = new GameObject ("PlayerCollider");
            _colliderObject.layer = gameObject.layer;
            _colliderObject.transform.SetParent (transform);
            _colliderObject.transform.rotation = Quaternion.identity;
            _colliderObject.transform.localPosition = Vector3.zero;
            _colliderObject.transform.SetSiblingIndex (0);

            // Water check
            _cameraWaterCheckObject = new GameObject ("Camera water check");
            _cameraWaterCheckObject.layer = gameObject.layer;
            _cameraWaterCheckObject.transform.position = viewTransform.position;

            SphereCollider _cameraWaterCheckSphere = _cameraWaterCheckObject.AddComponent<SphereCollider> ();
            _cameraWaterCheckSphere.radius = 0.1f;
            _cameraWaterCheckSphere.isTrigger = true;

            Rigidbody _cameraWaterCheckRb = _cameraWaterCheckObject.AddComponent<Rigidbody> ();
            _cameraWaterCheckRb.useGravity = false;
            _cameraWaterCheckRb.isKinematic = true;

            _cameraWaterCheck = _cameraWaterCheckObject.AddComponent<CameraWaterCheck> ();

            prevPosition = transform.position;

            if (viewTransform == null)
                viewTransform = Camera.main.transform;

            if (playerRotationTransform == null && transform.childCount > 0)
                playerRotationTransform = transform.GetChild (0);

            _collider = gameObject.GetComponent<Collider> ();

            if (_collider != null)
                GameObject.Destroy (_collider);

            // rigidbody is required to collide with triggers
            rb = gameObject.GetComponent<Rigidbody> ();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody> ();

            allowCrouch = crouchingEnabled;

            rb.isKinematic = true;
            rb.useGravity = false;
            rb.angularDamping = 0f;
            rb.linearDamping = 0f;
            rb.mass = weight;


            switch (collisionType) {

                // Box collider
                case ColliderType.Box:

                _collider = _colliderObject.AddComponent<BoxCollider> ();

                var boxc = (BoxCollider)_collider;
                boxc.size = colliderSize;

                defaultHeight = boxc.size.y;

                break;

                // Capsule collider
                case ColliderType.Capsule:

                _collider = _colliderObject.AddComponent<CapsuleCollider> ();

                var capc = (CapsuleCollider)_collider;
                capc.height = colliderSize.y;
                capc.radius = colliderSize.x / 2f;

                defaultHeight = capc.height;

                break;

            }

            _moveData.slopeLimit = movementConfig.slopeLimit;

            _moveData.rigidbodyPushForce = rigidbodyPushForce;

            _moveData.slidingEnabled = slidingEnabled;
            _moveData.laddersEnabled = laddersEnabled;
            _moveData.angledLaddersEnabled = supportAngledLadders;

            _moveData.playerTransform = transform;
            _moveData.viewTransform = viewTransform;
            _moveData.viewTransformDefaultLocalPos = viewTransform.localPosition;

            _moveData.defaultHeight = defaultHeight;
            _moveData.crouchingHeight = crouchingHeightMultiplier;
            _moveData.crouchingSpeed = crouchingSpeed;
            
            _collider.isTrigger = !solidCollider;
            _moveData.origin = transform.position;
            _startPosition = transform.position;

            _moveData.useStepOffset = useStepOffset;
            _moveData.stepOffset = stepOffset;

        }

        private void Update () {

            _colliderObject.transform.rotation = Quaternion.identity;


            //UpdateTestBinds ();
            if (inputEnabled)
            {
                UpdateMoveData ();
            }
            else
            {
                DisableInput ();
                _moveData.sprinting = false;
                _moveData.viewAngles = _angles;

                // On the ground: stop at once instead of sliding. In the air the jump's
                // momentum is kept, and the player stops as soon as they land.
                if (_groundObject != null)
                    _moveData.velocity = new Vector3 (0f, _moveData.velocity.y, 0f);
            }
            
            // Previous movement code
            Vector3 positionalMovement = transform.position - prevPosition;
            transform.position = prevPosition;
            moveData.origin += positionalMovement;

            // Triggers
            if (numberOfTriggers != triggers.Count) {
                numberOfTriggers = triggers.Count;

                underwater = false;
                triggers.RemoveAll (item => item == null);
                foreach (Collider trigger in triggers) {

                    if (trigger == null)
                        continue;

                    if (trigger.GetComponentInParent<Water> ())
                        underwater = true;

                }

            }

            _moveData.cameraUnderwater = _cameraWaterCheck.IsUnderwater ();
            _cameraWaterCheckObject.transform.position = viewTransform.position;
            moveData.underwater = underwater;
            
            if (allowCrouch)
                _controller.Crouch (this, movementConfig, Time.deltaTime);

            _controller.ProcessMovement (this, movementConfig, Time.deltaTime);

            transform.position = moveData.origin;
            prevPosition = transform.position;

            _colliderObject.transform.rotation = Quaternion.identity;

            CheckStuck ();

        }

        // --- Anti-stuck ----------------------------------------------------------------------

        private void CheckStuck () {

            if (!autoUnstuck || _collider == null || !_collider.enabled || Time.deltaTime <= 0f)
                return;

            int mask = SurfPhysics.GetGroundLayerMask (_collider);
            Bounds bounds = _collider.bounds;
            Vector3 centreOffset = bounds.center - transform.position;
            Vector3 halfSize = bounds.extents;

            if (!IsDeepInside (transform.position, centreOffset, halfSize, mask)) {
                _stuckTime = 0f;
                return;
            }

            _stuckTime += Time.deltaTime;
            if (_stuckTime < unstuckAfter)
                return;

            _stuckTime = 0f;
            if (FindFreeSpot (transform.position, centreOffset, halfSize, mask, out Vector3 freeSpot)) {
                moveData.origin = freeSpot;
                transform.position = freeSpot;
                prevPosition = freeSpot;
                moveData.velocity = new Vector3 (0f, Mathf.Max (0f, moveData.velocity.y), 0f);
                Debug.Log ($"SurfCharacter: '{name}' was stuck; moved to a free spot.", this);
            }

        }

        // Ignores triggers, the player's own colliders and loose physics objects (they get pushed away).
        private bool IgnoreForStuck (Collider other) {

            if (other == null || other == _collider || other.isTrigger || other.transform.IsChildOf (transform))
                return true;

            Rigidbody body = other.attachedRigidbody;
            if (body != null && !body.isKinematic)
                return true;

            return other.GetComponentInParent<SurfCharacter> () != null;

        }

        private bool IsDeepInside (Vector3 position, Vector3 centreOffset, Vector3 halfSize, int mask) {

            int count = Physics.OverlapBoxNonAlloc (position + centreOffset, halfSize, _stuckOverlaps,
                Quaternion.identity, mask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++) {
                Collider other = _stuckOverlaps [i];
                if (IgnoreForStuck (other))
                    continue;

                if (Physics.ComputePenetration (_collider, _collider.transform.position, _collider.transform.rotation,
                        other, other.transform.position, other.transform.rotation, out _, out float depth) &&
                    depth > stuckDepth)
                    return true;
            }

            return false;

        }

        private bool IsFree (Vector3 position, Vector3 centreOffset, Vector3 halfSize, int mask) {

            // Slightly smaller than the player, so standing on the floor or touching a wall still counts as free.
            Vector3 checkSize = Vector3.Max (halfSize - Vector3.one * 0.02f, Vector3.one * 0.01f);
            int count = Physics.OverlapBoxNonAlloc (position + centreOffset, checkSize,
                _stuckOverlaps, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++) {
                if (!IgnoreForStuck (_stuckOverlaps [i]))
                    return false;
            }

            return true;

        }

        // Looks straight up first (e.g. on top of the table), then in growing circles around.
        private bool FindFreeSpot (Vector3 start, Vector3 centreOffset, Vector3 halfSize, int mask, out Vector3 freeSpot) {

            for (float up = 0.1f; up <= 2.51f; up += 0.1f) {
                freeSpot = start + Vector3.up * up;
                if (IsFree (freeSpot, centreOffset, halfSize, mask))
                    return true;
            }

            float[] radii = { 0.3f, 0.6f, 1f, 1.5f, 2f, 3f };
            float[] heights = { 0f, 0.4f, 1f };
            foreach (float radius in radii) {
                foreach (float height in heights) {
                    for (int step = 0; step < 12; step++) {
                        float angle = step * 30f * Mathf.Deg2Rad;
                        Vector3 offset = new Vector3 (Mathf.Cos (angle), 0f, Mathf.Sin (angle)) * radius;
                        freeSpot = start + offset + Vector3.up * height;
                        if (IsFree (freeSpot, centreOffset, halfSize, mask))
                            return true;
                    }
                }
            }

            freeSpot = start;
            return false;

        }
        
        private void UpdateTestBinds () {

            if (Input.GetKeyDown (KeyCode.Backspace))
                ResetPosition ();

        }

        private void ResetPosition () {
            
            moveData.velocity = Vector3.zero;
            moveData.origin = _startPosition;

        }

        private void UpdateMoveData () {

            _moveData.verticalAxis = 0f;

            if (Input.GetKey(CustomInputManager.IM.backward))
            {
                _moveData.verticalAxis = -1f;
            }
            else if (Input.GetKey(CustomInputManager.IM.forward))
            {
                _moveData.verticalAxis = 1f;
            }

            _moveData.horizontalAxis = 0f;

            if (Input.GetKey(CustomInputManager.IM.left))
            {
                _moveData.horizontalAxis = -1f;
            }
            else if (Input.GetKey(CustomInputManager.IM.right))
            {
                _moveData.horizontalAxis = 1f;
            }

            _moveData.sprinting = Input.GetKey (CustomInputManager.IM.sprint);
            
            if (Input.GetKeyDown (CustomInputManager.IM.crouch))
                _moveData.crouching = true;

            if (!Input.GetKey (CustomInputManager.IM.crouch))
                _moveData.crouching = false;

            bool moveLeft = _moveData.horizontalAxis < 0f;
            bool moveRight = _moveData.horizontalAxis > 0f;
            bool moveFwd = _moveData.verticalAxis > 0f;
            bool moveBack = _moveData.verticalAxis < 0f;
            bool jump = Input.GetKey (CustomInputManager.IM.jump);

            if (!moveLeft && !moveRight)
                _moveData.sideMove = 0f;
            else if (moveLeft)
                _moveData.sideMove = -moveConfig.acceleration;
            else if (moveRight)
                _moveData.sideMove = moveConfig.acceleration;

            if (!moveFwd && !moveBack)
                _moveData.forwardMove = 0f;
            else if (moveFwd)
                _moveData.forwardMove = moveConfig.acceleration;
            else if (moveBack)
                _moveData.forwardMove = -moveConfig.acceleration;
            
            if (Input.GetKeyDown (CustomInputManager.IM.jump))
                _moveData.wishJump = true;

            if (!Input.GetKey (CustomInputManager.IM.jump))
                _moveData.wishJump = false;
            
            _moveData.viewAngles = _angles;

        }

        private void DisableInput () {

            _moveData.verticalAxis = 0f;
            _moveData.horizontalAxis = 0f;
            _moveData.sideMove = 0f;
            _moveData.forwardMove = 0f;
            _moveData.wishJump = false;

        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="angle"></param>
        /// <param name="from"></param>
        /// <param name="to"></param>
        /// <returns></returns>
        public static float ClampAngle (float angle, float from, float to) {

            if (angle < 0f)
                angle = 360 + angle;

            if (angle > 180f)
                return Mathf.Max (angle, 360 + from);

            return Mathf.Min (angle, to);

        }

        private void OnTriggerEnter (Collider other) {
            
            if (!triggers.Contains (other))
                triggers.Add (other);

        }

        private void OnTriggerExit (Collider other) {
            
            if (triggers.Contains (other))
                triggers.Remove (other);

        }

        private void OnCollisionStay (Collision collision) {

            if (collision.rigidbody == null)
                return;

            Vector3 relativeVelocity = collision.relativeVelocity * collision.rigidbody.mass / 50f;
            Vector3 impactVelocity = new Vector3 (relativeVelocity.x * 0.0025f, relativeVelocity.y * 0.00025f, relativeVelocity.z * 0.0025f);

            float maxYVel = Mathf.Max (moveData.velocity.y, 10f);
            Vector3 newVelocity = new Vector3 (moveData.velocity.x + impactVelocity.x, Mathf.Clamp (moveData.velocity.y + Mathf.Clamp (impactVelocity.y, -0.5f, 0.5f), -maxYVel, maxYVel), moveData.velocity.z + impactVelocity.z);

            newVelocity = Vector3.ClampMagnitude (newVelocity, Mathf.Max (moveData.velocity.magnitude, 30f));
            moveData.velocity = newVelocity;

        }
        
    }

}


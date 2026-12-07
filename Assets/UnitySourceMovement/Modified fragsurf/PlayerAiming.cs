using UnityEngine;

public class PlayerAiming : MonoBehaviour
{
	[Header("References")]
	public Transform bodyTransform;

	[Header("Sensitivity")]
	public float sensitivityMultiplier = 1f;
	public float horizontalSensitivity = 1f;
	public float verticalSensitivity   = 1f;

	[Header("Restrictions")]
	public float minYRotation = -90f;
	public float maxYRotation = 90f;

	//The real rotation of the camera without recoil
	private Vector3 realRotation;

	[Header("Aimpunch")]
	[Tooltip("bigger number makes the response more damped, smaller is less damped, currently the system will overshoot, with larger damping values it won't")]
	public float punchDamping = 9.0f;

	[Tooltip("bigger number increases the speed at which the view corrects")]
	public float punchSpringConstant = 65.0f;

	[HideInInspector]
	public Vector2 punchAngle;

	[HideInInspector]
	public Vector2 punchAngleVel;

	private void Start()
	{
		// Lock the mouse
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible   = false;

		// Start looking where the player/camera is facing in the scene, instead of always world forward.
		// Rotate the player (Y) and the camera (X, up/down) in the scene to choose the spawn view.
		float pitch = transform.eulerAngles.x;
		if (pitch > 180f)
			pitch -= 360f;
		realRotation = new Vector3(Mathf.Clamp(pitch, minYRotation, maxYRotation), transform.eulerAngles.y, 0f);
	}

	private void Update()
	{
		// Fix pausing
		if (Mathf.Abs(Time.timeScale) <= 0)
			return;

		DecayPunchAngle();

		// Input
		float xMovement = Input.GetAxisRaw("Mouse X") * horizontalSensitivity * sensitivityMultiplier * MouseSensitivity.Value;
		float yMovement = -Input.GetAxisRaw("Mouse Y") * verticalSensitivity  * sensitivityMultiplier * MouseSensitivity.Value;

		// The camera is locked while viewing reality B (unless the goggles allow looking around)
		if ((QuantumGoggles.IsRealityBActive && !QuantumGoggles.LookAllowedInRealityB) || forcedLook)
		{
			xMovement = 0f;
			yMovement = 0f;
		}

		// Calculate real rotation from input
		realRotation   = new Vector3(Mathf.Clamp(realRotation.x + yMovement, minYRotation, maxYRotation), realRotation.y + xMovement, realRotation.z);

		// Forced look (cutscene): the mouse is ignored and the view turns smoothly to the point.
		if (forcedLook)
		{
			Vector3 toPoint = forcedLookPoint - transform.position;
			if (toPoint.sqrMagnitude > 0.0001f)
			{
				float targetYaw   = Mathf.Atan2(toPoint.x, toPoint.z) * Mathf.Rad2Deg;
				float targetPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(toPoint.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, minYRotation, maxYRotation);
				realRotation.x = Mathf.SmoothDampAngle(realRotation.x, targetPitch, ref forcedPitchVelocity, forcedTurnTime);
				realRotation.y = Mathf.SmoothDampAngle(realRotation.y, targetYaw, ref forcedYawVelocity, forcedTurnTime);
			}
		}
		realRotation.z = Mathf.Lerp(realRotation.z, 0f, Time.deltaTime * 3f);

		//Apply real rotation to body
		bodyTransform.eulerAngles = Vector3.Scale(realRotation, new Vector3(0f, 1f, 0f));

		//Apply rotation and recoil
		Vector3 cameraEulerPunchApplied = realRotation;
		cameraEulerPunchApplied.x += punchAngle.x;
		cameraEulerPunchApplied.y += punchAngle.y;

		transform.eulerAngles = cameraEulerPunchApplied;
	}

	private bool forcedLook;
	private Vector3 forcedLookPoint;
	private float forcedTurnTime = 0.5f;
	private float forcedPitchVelocity;
	private float forcedYawVelocity;

	/// Makes the camera turn to a point and stay looking at it (mouse ignored) until ReleaseLook.
	public void ForceLookAt(Vector3 point, float turnTime)
	{
		if (!forcedLook)
		{
			forcedPitchVelocity = 0f;
			forcedYawVelocity = 0f;
		}

		forcedLook = true;
		forcedLookPoint = point;
		forcedTurnTime = Mathf.Max(0.01f, turnTime);
	}

	/// Gives the camera back to the mouse.
	public void ReleaseLook()
	{
		forcedLook = false;
	}

	public void ViewPunch(Vector2 punchAmount)
	{
		//Remove previous recoil
		punchAngle = Vector2.zero;

		//Recoil go up
		punchAngleVel -= punchAmount * 20;
	}

	private void DecayPunchAngle()
	{
		if (punchAngle.sqrMagnitude > 0.001 || punchAngleVel.sqrMagnitude > 0.001)
		{
			punchAngle += punchAngleVel * Time.deltaTime;
			float damping = 1 - (punchDamping * Time.deltaTime);

			if (damping < 0)
				damping = 0;

			punchAngleVel *= damping;

			float springForceMagnitude = punchSpringConstant * Time.deltaTime;
			punchAngleVel -= punchAngle * springForceMagnitude;
		}
		else
		{
			punchAngle    = Vector2.zero;
			punchAngleVel = Vector2.zero;
		}
	}
}

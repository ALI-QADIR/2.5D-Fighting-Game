using System;
using Smash.Player.AbilityStrategies;
using Smash.Player.Components;
using Smash.Player.States;
using TripleA.Utils.Extensions;
using TripleA.StateMachine.FSM;
using TripleA.Timers.ImprovedTimers;
using UnityEngine;

namespace Smash.Player
{
	[RequireComponent(typeof(PlayerMotor))]
	public class CharacterPawn : BasePawn, IEffectReceiver
	{
		#region Fields
		
		[Header("References")]
		[SerializeField] private PlayerMotor m_motor;
		// [SerializeField] private LedgeDetector m_ledgeDetector;
		[SerializeField] private CeilingDetector m_ceilingDetector;
		[SerializeField] private WallDetector m_wallDetector;
		[SerializeField] private PlayerGraphicsController m_graphicsController;
		[SerializeField] private CharacterHealth m_health;
		[SerializeField] private CharacterPropertiesSO m_properties;
		
		[Header("Control Values")]
		[Space(10)]
		[SerializeField] private float m_groundGravity;
		[SerializeField] private float m_groundSpeed = 10f;
		[SerializeField] private float m_groundAcceleration = 200f;
		[Space(10)]
		[SerializeField] private float m_airGravity = 200f;
		[SerializeField] private float m_airSpeed = 10f;
		[SerializeField] private float m_airAcceleration = 100f;
		[SerializeField] private float m_maxFallSpeed = 40f;
		[Space(10)]
		[SerializeField] private float m_jumpPower = 40f;
		[SerializeField] private int m_maxNumberOfJumps = 2;
		[Space(10)]
		[SerializeField] private float m_wallSlideSpeed = 10f;
		// [SerializeField] private float m_climbUpSpeed = 32f;
		// [SerializeField] private float m_climbSideSpeed = 25f;
		// [SerializeField] private float m_wallJumpSideSpeed = 50f;
		[Tooltip("Seconds to turn 180 degrees. Facing turns toward the move direction at a constant angular speed.")]
		[SerializeField] private float m_timeToRotate = 0.15f;
		[Tooltip("Move input is read relative to this transform's ground-plane axes (the gameplay camera). " +
		         "Null = world axes: stick right = +X, stick up = +Z.")]
		[SerializeField] private Transform m_cameraRelativeTo;
		
		[Header("Timer Values")]
		[SerializeField] private float m_jumpBufferTime = 0.1f;
		[SerializeField] private float m_coyoteTime = 0.1f;
		
		[Header("Apex")]
		[SerializeField] private float m_apexTime = 0.05f;
		[SerializeField, Range(0,1)] private float m_apexSpeedBoostRatio = 0.05f;
		
		private float m_currentMoveSpeed;
		private float m_gravity;
		private float m_currentFallSpeed;
		private float m_acceleration;
		private float m_stunDuration;
		private int m_numberOfJumps;
		private bool m_isJumping;
		private bool m_isKnockedBack;
		private bool m_isTossedUp;

		public bool IsStunned { get; set; }

		// private bool m_isLaunching;
		// private bool m_isClimbing;
		private Vector3 m_velocity, m_savedVelocity;
		private Quaternion m_targetRotation;
		private Vector2 m_moveInput;
		private bool m_hasAnalogInput;

		/// <summary>Ground-plane speed below which the pawn counts as standing still (drives Idle/Moving).</summary>
		private const float k_movingSpeedEpsilon = 0.01f;
		
		private int m_targetLayers;
		private Transform m_tr;
		private StateMachine m_stateMachine;
		private CountDownTimer m_jumpBufferTimer;
		private CountDownTimer m_wallJumpBufferTimer;

		private GroundedSubStateMachine m_groundedState;
		private AirborneSubStateMachine m_airborneState;
		private PlayerInit m_initState;

		#endregion Fields

		#region Properties
		
		public float CoyoteTime => m_coyoteTime;
		public float ApexTime => m_apexTime;
		
		/// <summary>World-space ground-plane move direction, magnitude 0..1 (analog tilt preserved).</summary>
		private Vector3 Direction => InputToWorld(m_moveInput);
		
		public IState CurrentState { get; set; }
		public PlayerSubStateMachine CurrentStateMachine { get; set; }

		#endregion Properties

		#region AttackStrategies

		[HideInInspector] public AbilityStrategy mainAbilityStrategy;
		[HideInInspector] public AbilityStrategy sideMainAbilityStrategy;
		[HideInInspector] public AbilityStrategy upMainAbilityStrategy;
		[HideInInspector] public AbilityStrategy downMainAbilityStrategy;
		[HideInInspector] public AbilityStrategy specialAbilityStrategy;
		[HideInInspector] public AbilityStrategy sideSpecialAbilityStrategy;
		[HideInInspector] public AbilityStrategy upSpecialAbilityStrategy;
		[HideInInspector] public AbilityStrategy downSpecialAbilityStrategy;

		#endregion AttackStrategies
		public event Action<bool> OnDash = delegate { };
		
		#region Unity Methods

		public override void Initialise()
		{
			SetUpComponents();

			SetUpVariables();

			SetUpTimers();

			SetUpGraphics();
			
			SetUpAttackStrategies();

			SetUpStateMachine();
		}

		private void Update()
		{
			m_stateMachine.OnUpdate();
		}

		private void FixedUpdate()
		{
			m_stateMachine.OnFixedUpdate();
			
			// CheckForLedge();
			CheckWallSlide();
			CheckForCeiling();
			CheckRotation();
			HandleRotation();
			
			m_motor.CheckForGround();

			m_motor.SetExtendedSensor(m_motor.IsGrounded());
			
			HandleVelocity();
			
			m_motor.SetVelocity(m_savedVelocity);
		}

		#endregion Unity Methods

		#region Public Methods

		public void ResetKnockBackBool() => m_isKnockedBack = false;

		public void ResetTossUpBool()
		{
			m_isKnockedBack = false;
			m_isTossedUp = false;
		}

		#region AbilityEffects

		public void TakeDamage(float damage)
		{
			if (CurrentState is HurtState and not Stun) return;
			m_health.TakeDamage(damage);
			IsStunned = false;
		}

		public void HandleJumpAbility(float power)
		{
			m_motor.ShouldAdjustForGround = false;
			HandleJump(power);
			SetInAir();
		}
		
		public void HandleTossUpAbility(float power, Vector3 direction, float modifier)
		{
			m_graphicsController.SetTossUpParameters(HurtAnimationDirection(direction), 1 / modifier);
			m_isTossedUp = true;
			m_motor.ShouldAdjustForGround = false;
			HandleJump(power);
			SetInAir();
		}

		/// <param name="direction">Ground-plane push direction (normalized).</param>
		public void HandleKnockBackAbility(float force, Vector3 direction, float modifier)
		{
			m_graphicsController.SetKnockBackParameters(HurtAnimationDirection(direction), 1/modifier);
			m_isKnockedBack = true;
			RemoveHorizontalVelocity();
			m_savedVelocity += Vector3Math.RemoveDotVector(direction, m_tr.up).normalized * force;
		}

		/// <summary>
		/// The hurt blend trees hold two clips at -1 / +1. +1 = pushed along the pawn's facing (hit from behind),
		/// -1 = pushed against it (hit from the front). Facing is local +X, so for a pawn facing +X this equals the
		/// old world-X sign. 4-direction reactions are roadmap #10.
		/// </summary>
		private float HurtAnimationDirection(Vector3 pushDirection) =>
			Vector3.Dot(pushDirection, m_tr.right) >= 0f ? 1f : -1f;

		public void HandleStunAbility(float duration)
		{
			CurrentStateMachine.stunDuration = duration;
			IsStunned = true;
		}

		#endregion AbilityEffects

		#region IEffectReceiver

		// Adapter surface only: forwards to the existing ability handlers, no new behaviour.
		public void ReceiveDamage(float amount, in EffectHit hit) => TakeDamage(amount);
		public void ReceiveKnockBack(in EffectHit hit) => HandleKnockBackAbility(hit.Magnitude, hit.Direction, hit.Charge);
		public void ReceiveTossUp(in EffectHit hit) => HandleTossUpAbility(hit.Magnitude, hit.Direction, hit.Charge);
		public void ReceiveStun(float duration, in EffectHit hit) => HandleStunAbility(duration);

		#endregion IEffectReceiver
		
		#region Input Handler

		public override void SetIndex(int index)
		{
			PlayerIndex = index;
		}

		// The discrete DPad channel still fires (it feeds the combo engine until Milestone 8), but once analog Move
		// input has been seen it no longer drives movement: the analog value is the single source of truth, and the
		// delayed, axis-snapped DPad commands would otherwise overwrite it.
		public override void HandleRightInput() => SetDiscreteMoveInput(Vector2.right);

		public override void HandleLeftInput() => SetDiscreteMoveInput(Vector2.left);
		
		public override void HandleDpadNullInput() => SetDiscreteMoveInput(Vector2.zero);

		public override void HandleMoveInput(Vector2 input)
		{
			m_hasAnalogInput = true;
			m_moveInput = Vector2.ClampMagnitude(input, 1f);
		}

		/// <summary>Sets (or clears, with null) the transform move input is read relative to. Milestone 3's camera sets this.</summary>
		public void SetCameraRelativeTo(Transform cameraTransform) => m_cameraRelativeTo = cameraTransform;

		private void SetDiscreteMoveInput(Vector2 input)
		{
			if (m_hasAnalogInput) return;
			m_moveInput = input;
		}

		public override void HandleUpInput()
		{
			/*if (CurrentState is Ledge)
			{
				HandleClimb();
				return;
			}*/
			// else if (CurrentState is WallSlide)
			// {
			//  wall jump
			//  return;
			// }
			HandleJumpInput();
		}

		public override void HandleDownInput()
		{
			// if (m_motor.IsGrounded())
			// {
			// pass through platform
			// return;
			// }
		}
		
		public override void HandleJumpInput()
		{
			if (m_numberOfJumps <= 0)
			{
				if (m_jumpBufferTimer.IsRunning) m_jumpBufferTimer.Reset();	
				m_jumpBufferTimer.Start();
				return;
			}

			if (CurrentState is AttackState)
			{
				if (m_jumpBufferTimer.IsRunning) m_jumpBufferTimer.Reset();
				m_jumpBufferTimer.Start();
				return;
			}
			if (CurrentState is not Coyote && !m_isJumping && m_stateMachine.CurrentState is AirborneSubStateMachine) 
				m_numberOfJumps--;
			
			m_numberOfJumps--;
			m_isJumping = true;
			m_motor.ShouldAdjustForGround = false;
			/* // Wall jumping logic
			 if (CurrentState is WallSlide or Ledge || (CurrentState is Rising or Apex && IsWallDetected()) || m_wallJumpBufferTimer.IsRunning)
			{
				// Fix Z drift when wall Jumping => for now rigid body -> freeze z position
				float jumpDirectionMultiplier = m_wallJumpBufferTimer.IsRunning ? 0.8f : -1f;
				Vector3 horizontalVelocity = m_tr.right * (m_wallJumpSideSpeed * jumpDirectionMultiplier);
				m_savedVelocity += horizontalVelocity;
				float lookAngle = Mathf.Approximately(m_currentLookAngle, 179) ? 1 : -1;
				Rotate(lookAngle);
			}
			*/
			HandleJump(m_jumpPower);
		}

		public override void HandleMainAttackInputStart()
		{
			CurrentStateMachine.MainAttackHold = true;
		}

		public override void HandleMainAttackInputEnd(float heldTime)
		{
			CurrentStateMachine.MainAttackTap = heldTime <= 0.2f; // TODO: remove magic number
			CurrentStateMachine.MainAttackHold = false;
			mainAbilityStrategy.SetAbilityModifier(heldTime);
		}
		
		public override void HandleSideMainAttackInputStart(int direction)
		{
			Rotate(direction);
			CurrentStateMachine.SideMainAttackHold = true;
		}
		
		public override void HandleSideMainAttackInputEnd(float heldTime, int direction)
		{
			Rotate(direction);
			CurrentStateMachine.SideMainAttackTap = heldTime <= 0.2f; // TODO: remove magic number
			CurrentStateMachine.SideMainAttackHold = false;
			sideMainAbilityStrategy.SetAbilityModifier(heldTime);
		}
		
		public override void HandleUpMainAttackInputStart()
		{
			CurrentStateMachine.UpMainAttackHold = true;
		}
		
		public override void HandleUpMainAttackInputEnd(float heldTime)
		{
			CurrentStateMachine.UpMainAttackTap = heldTime <= 0.2f; // TODO: remove magic number
			CurrentStateMachine.UpMainAttackHold = false;
			upMainAbilityStrategy.SetAbilityModifier(heldTime);
		}

		public override void HandleDownMainAttackInputStart()
		{
			CurrentStateMachine.DownMainAttackHold = true;
		}

		public override void HandleDownMainAttackInputEnd(float heldTime)
		{
			CurrentStateMachine.DownMainAttackTap = heldTime <= 0.2f; // TODO: remove magic number
			CurrentStateMachine.DownMainAttackHold = false;
		}

		public override void HandleSpecialAttackInputStart()
		{
			// Debug.Log("Special Attack Input Start");
			CurrentStateMachine.SpecialAttackHold = true;
		}

		public override void HandleSpecialAttackInputEnd(float heldTime)
		{
			// Debug.Log("Special Attack Input End");
			CurrentStateMachine.SpecialAttackTap = heldTime <= 0.2f; // TODO: remove magic number
			CurrentStateMachine.SpecialAttackHold = false;
			specialAbilityStrategy.SetAbilityModifier(heldTime);
		}

		public override void HandleSideSpecialAttackInputStart(int direction)
		{
			Rotate(direction);
			CurrentStateMachine.SideSpecialAttackHold = true;
		}

		public override void HandleSideSpecialAttackInputEnd(float heldTime, int direction)
		{
			Rotate(direction);
			CurrentStateMachine.SideSpecialAttackTap = heldTime <= 0.2f; // TODO: remove magic number
			CurrentStateMachine.SideSpecialAttackHold = false;
		}

		public override void HandleDownSpecialAttackInputStart()
		{
			CurrentStateMachine.DownSpecialAttackHold = true;
		}
		
		public override void HandleDownSpecialAttackInputEnd(float heldTime)
		{
			CurrentStateMachine.DownSpecialAttackTap = heldTime <= 0.2f; // TODO: remove magic number
			CurrentStateMachine.DownSpecialAttackHold = false;
		}
		
		public override void HandleUpSpecialAttackInputStart()
		{
			CurrentStateMachine.UpSpecialAttackHold = true;
		}
		
		public override void HandleUpSpecialAttackInputEnd(float heldTime)
		{
			CurrentStateMachine.UpSpecialAttackTap = heldTime <= 0.2f; // TODO: remove magic number
			CurrentStateMachine.UpSpecialAttackHold = false;
		}
		
		#endregion Input Handler

		#region State Setters

		public void SetInAir()
		{
			m_currentMoveSpeed = m_airSpeed;
			m_gravity = m_airGravity;
			m_acceleration = m_airAcceleration;
			m_currentFallSpeed = m_maxFallSpeed;
		}

		public void SetOnGround()
		{
			m_numberOfJumps = m_maxNumberOfJumps;
			m_currentMoveSpeed = m_groundSpeed;
			m_acceleration = m_groundAcceleration;
			m_gravity = m_groundGravity;
			
			m_currentFallSpeed = 0f;
			
			RemoveVerticalVelocity();
			m_motor.ShouldAdjustForGround = true;
			
			m_isJumping = false;
			// m_isLaunching = false;

			HandleJumpBuffer();
		}

		public void SetMainAttackWindup()
		{
			// Debug.Log("Main Attack Wind Up");
			EnableMovement(false);
			RemoveVerticalVelocity();
			m_gravity = 0f;
		}

		public void SetMainAttackExecute()
		{
			// Debug.Log("Main Attack End");
			EnableMovement(false);
		}

		public void SetMainAttackFinish()
		{
			// Debug.Log("Main Attack Finished");
			EnableMovement(true);
			CurrentStateMachine.MainAttackHold = false;
			CurrentStateMachine.MainAttackTap = false;
			SetGravity();
		}

		public void SetSideMainAttackWindUp()
		{
			// Debug.Log("Side Main Attack Windup");
			EnableMovement(false);
		}
		
		public void SetSideMainAttackExecute()
		{
			// Debug.Log("Side Main Attack Execute");
			EnableMovement(false);
		}

		public void SetSideMainAttackFinish()
		{
			// Debug.Log("Side Main Attack Finish");
			EnableMovement(true);
			CurrentStateMachine.SideMainAttackHold = false;
			CurrentStateMachine.SideMainAttackTap = false;
			SetGravity();
		}
		
		public void SetUpMainAttackWindUp()
		{
			// Debug.Log("Up Main Attack Windup");
			EnableMovement(false);
		}
		
		public void SetUpMainAttackExecute()
		{
			// Debug.Log("up Main Attack Execute");
			EnableMovement(true);
			
		}

		public void SetUpMainAttackFinish()
		{
			// Debug.Log("Up Main Attack Finish");
			EnableMovement(true);
			CurrentStateMachine.UpMainAttackHold = false;
			CurrentStateMachine.UpMainAttackTap = false;
			SetGravity();
		}
		
		public void SetDownMainAttackWindUp()
		{
			// Debug.Log("Down Main Attack Windup");
			EnableMovement(false);
		}
		
		public void SetDownMainAttackExecute()
		{
			// Debug.Log("Down Main Attack Execute");
			EnableMovement(false);
		}

		public void SetDownMainAttackFinish()
		{
			// Debug.Log("Down Main Attack Finish");
			EnableMovement(true);
			CurrentStateMachine.DownMainAttackHold = false;
			CurrentStateMachine.DownMainAttackTap = false;
			SetGravity();
		}
		
		public void SetSpecialAttackWindup()
		{
			// Debug.Log("Special Attack Wind Up");
			EnableMovement(false);
			RemoveVerticalVelocity();
			m_gravity = 0f;
		}

		public void SetSpecialAttackExecute()
		{
			// Debug.Log("Special Attack End");
			EnableMovement(false);
		}

		public void SetSpecialAttackFinish()
		{
			// Debug.Log("Special Attack Finished");
			CurrentStateMachine.SpecialAttackHold = false;
			CurrentStateMachine.SpecialAttackTap = false;
			EnableMovement(true);
			SetGravity();
			HandleJumpBuffer();
		}

		public void SetSideSpecialAttackWindUp()
		{
			// Debug.Log("Side Special Attack Windup");
			EnableMovement(false);
		}
		
		public void SetSideSpecialAttackExecute()
		{
			// Debug.Log("Side Special Attack Execute");
			EnableMovement(false);
		}

		public void SetSideSpecialAttackFinish()
		{
			// Debug.Log("Side Special Attack Finish");
			EnableMovement(true);
			CurrentStateMachine.SideSpecialAttackHold = false;
			CurrentStateMachine.SideSpecialAttackTap = false;
			SetGravity();
		}
		
		public void SetUpSpecialAttackWindUp()
		{
			// Debug.Log("Up Special Attack Windup");
			EnableMovement(false);
		}
		
		public void SetUpSpecialAttackExecute()
		{
			// Debug.Log("up Special Attack Execute");
			EnableMovement(false);
		}

		public void SetUpSpecialAttackFinish()
		{
			// Debug.Log("Up Special Attack Finish");
			EnableMovement(true);
			CurrentStateMachine.UpSpecialAttackHold = false;
			CurrentStateMachine.UpSpecialAttackTap = false;
			SetGravity();
		}
		
		public void SetDownSpecialAttackWindUp()
		{
			// Debug.Log("Down Special Attack Windup");
			EnableMovement(false);
		}
		
		public void SetDownSpecialAttackExecute()
		{
			// Debug.Log("Down Special Attack Execute");
			EnableMovement(false);
		}

		public void SetDownSpecialAttackFinish()
		{
			// Debug.Log("Down Special Attack Finish");
			EnableMovement(true);
			CurrentStateMachine.DownSpecialAttackHold = false;
			CurrentStateMachine.DownSpecialAttackTap = false;
			SetGravity();
		}

		public void SetApex(bool isApex)
		{
			if (isApex)
			{
				m_currentFallSpeed = 5f;
				m_currentMoveSpeed += m_apexSpeedBoostRatio * m_currentMoveSpeed;
			}
			else
			{
				m_currentFallSpeed = m_maxFallSpeed;
				m_currentMoveSpeed = m_airSpeed;
			}
		}

		public void SetFalling()
		{
			m_currentFallSpeed = m_maxFallSpeed;
			m_currentMoveSpeed = m_airSpeed;
		}

		public void SetOnLedge(bool isLedge)
		{
			if (isLedge)
			{
				RemoveVerticalVelocity();
				// m_ledgeDetector.SetOnLedge();
				m_currentFallSpeed = 0;
				m_currentMoveSpeed = 0;
				m_numberOfJumps = 1;
				// m_ledgeDetector.ResetSensorHits();
				m_isJumping = false;
			}
			else
			{
				m_currentFallSpeed = m_maxFallSpeed;
			}
		}

		public void SetWallSliding(bool isWallSliding)
		{
			if (isWallSliding)
			{
				m_currentFallSpeed = m_wallSlideSpeed;
				m_numberOfJumps = 1;
				m_wallJumpBufferTimer.Reset();
				HandleJumpBuffer();
			}
			else
			{
				m_wallJumpBufferTimer.Start();
				m_currentFallSpeed = m_maxFallSpeed;
			}
		}

		#endregion State Setters
		
		public bool IsGrounded() => m_motor.IsGrounded();
		public bool IsRising() => 
			Vector3Math.GetDotProduct(m_savedVelocity, m_tr.up) > 0f && !m_motor.IsGrounded();
		public bool IsFalling() => 
			Vector3Math.GetDotProduct(m_savedVelocity, m_tr.up) <= 0f && !m_motor.IsGrounded();
		public bool IsMoving() =>
			Vector3Math.RemoveDotVector(m_savedVelocity, m_tr.up).sqrMagnitude >
			k_movingSpeedEpsilon * k_movingSpeedEpsilon && m_motor.IsGrounded();
		
		// public bool IsLedgeGrab() => m_ledgeDetector.IsLedgeDetected();
		public bool IsWallDetected() => m_wallDetector.IsWallDetected();

		public bool IsKnockedBack() => m_isKnockedBack;
		public bool IsTossedUp() => m_isTossedUp;

		#endregion Public Methods

		#region Private Methods
		
		/// <summary>Side attacks: face screen/camera left (-1) or right (+1).</summary>
		private void Rotate(int direction)
		{
			if (direction == 0) return;
			/*if (CurrentState is Ledge && !m_isJumping) return;*/
			SetFacingTarget(InputToWorld(new Vector2(direction, 0f)));
		}

		/// <summary>
		/// The character's logical facing axis is its local +X (scanner offsets, projectiles and the wall sensor all
		/// use transform.right), so "face d" means rotate until transform.right == d.
		/// </summary>
		private void SetFacingTarget(Vector3 worldDirection)
		{
			Vector3 up = m_tr.up;
			Vector3 facing = Vector3Math.RemoveDotVector(worldDirection, up);
			if (facing.sqrMagnitude < k_movingSpeedEpsilon * k_movingSpeedEpsilon) return;
			m_targetRotation = Quaternion.LookRotation(Vector3.Cross(facing.normalized, up), up);
		}

		/// <summary>Maps raw stick input onto the ground plane, relative to the camera if one is set.</summary>
		private Vector3 InputToWorld(Vector2 input)
		{
			if (input == Vector2.zero) return Vector3.zero;

			Vector3 up = m_tr != null ? m_tr.up : Vector3.up;
			Vector3 right = Vector3.right, forward = Vector3.forward;
			if (m_cameraRelativeTo != null)
			{
				Vector3 camRight = Vector3Math.RemoveDotVector(m_cameraRelativeTo.right, up);
				Vector3 camForward = Vector3Math.RemoveDotVector(m_cameraRelativeTo.forward, up);
				// A camera looking straight down has no ground-plane forward: derive it from right instead.
				if (camForward.sqrMagnitude < 1e-4f) camForward = Vector3.Cross(camRight, up);
				if (camRight.sqrMagnitude > 1e-4f && camForward.sqrMagnitude > 1e-4f)
				{
					right = camRight.normalized;
					forward = camForward.normalized;
				}
			}
			return Vector3.ClampMagnitude(right * input.x + forward * input.y, 1f);
		}

		/*private void HandleClimb()
		{
			m_isClimbing = true;
			Vector3 verticalVelocity = m_tr.up * m_climbUpSpeed;
			Vector3 horizontalVelocity = m_tr.right * m_climbSideSpeed;
			RemoveVerticalVelocity();
			m_savedVelocity = horizontalVelocity + verticalVelocity;
		}*/

		/*public bool IsClimbing()
		{
			bool temp = m_isClimbing;
			m_isClimbing = false;
			return temp;
		}*/
		
		/*private void CheckForLedge()
		{
			if (CurrentState is Falling or Apex or Coyote)
				m_ledgeDetector.CheckForLedge();
		}*/

		private void CheckWallSlide()
		{
			// if (CurrentState is Ledge) return;
			if (CurrentState is Falling or WallSlide or Rising or Apex)
			{
				m_wallDetector.ResetSensorHits();
				m_wallDetector.CheckForWall();
			}
		}

		private void CheckForCeiling()
		{
			if (CurrentState is not Rising) return;
			
			m_ceilingDetector.ResetSensorHits();
			m_ceilingDetector.CheckForCeiling();
			
			if (!m_ceilingDetector.IsCeilingDetected()) return;
			
			Vector3 verticalVelocity =
				Vector3.Min(Vector3.zero, Vector3Math.ExtractDotVector(m_savedVelocity, m_tr.up));
			RemoveVerticalVelocity();
			m_savedVelocity += verticalVelocity;
		}

		private void SetGravity()
		{
			if (m_motor.IsGrounded())
			{
				m_gravity = m_groundGravity;
				m_currentMoveSpeed = m_groundSpeed;
			}
			else
			{
				m_gravity = m_airGravity;
				m_currentMoveSpeed = m_airSpeed;
			}
		}

		private void HandleRotation()
		{
			// Constant angular speed: a full 180 degree turn takes m_timeToRotate, smaller corrections are quicker.
			float maxDegrees = m_timeToRotate > 0f ? 180f / m_timeToRotate * Time.deltaTime : 360f;
			m_tr.rotation = Quaternion.RotateTowards(m_tr.rotation, m_targetRotation, maxDegrees);
		}

		private void CheckRotation()
		{
			if (!CurrentStateAllowsRotation()) return;
			SetFacingTarget(Direction);
		}
		
		private void HandleJump(float jumpPower)
		{
			// m_isClimbing = false;
			Vector3 verticalVelocity = m_tr.up * jumpPower;
			RemoveVerticalVelocity();
			m_savedVelocity += verticalVelocity;
			// Debug.Log(m_savedVelocity);
		}

		private void HandleLaunch()
		{
			RemoveVerticalVelocity();
			m_isJumping = false;
			Vector3 verticalVelocity = m_tr.up * m_jumpPower;
			m_savedVelocity += verticalVelocity;
		}

		private void HandleJumpBuffer()
		{
			if (!m_jumpBufferTimer.IsRunning) return;
			m_jumpBufferTimer.Reset();
			HandleJumpInput();
		}

		private void HandleVelocity()
		{
			Vector3 verticalVelocity = Vector3Math.ExtractDotVector(m_savedVelocity, m_tr.up);
			Vector3 horizontalVelocity = Vector3Math.RemoveDotVector(m_savedVelocity, m_tr.up);
			
			AdjustHorizontalVelocity(ref horizontalVelocity);
			AdjustVerticalVelocity(ref verticalVelocity);
			
			m_savedVelocity = horizontalVelocity + verticalVelocity;
		}

		private void AdjustVerticalVelocity(ref Vector3 verticalVelocity)
		{
			verticalVelocity = Vector3.MoveTowards(verticalVelocity, m_tr.up * -m_currentFallSpeed,
				m_gravity * Time.fixedDeltaTime);
		}

		private void AdjustHorizontalVelocity(ref Vector3 horizontalVelocity)
		{
			// if (CurrentState is MainAttackStart) return;
			
			m_velocity = GetMovementVelocity();
			horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, m_velocity, 
				m_acceleration * Time.fixedDeltaTime);
		}

		private Vector3 GetMovementVelocity() => Direction * m_currentMoveSpeed;

		private void RemoveVerticalVelocity()
		{
			m_savedVelocity = Vector3Math.RemoveDotVector(m_savedVelocity, m_tr.up);
		}
		
		/// <summary>Clears the whole ground-plane component, keeping only vertical velocity.</summary>
		private void RemoveHorizontalVelocity()
		{
			m_savedVelocity = Vector3Math.ExtractDotVector(m_savedVelocity, m_tr.up);
		}

		private bool CurrentStateAllowsRotation()
		{
			return CurrentState is Idle or Moving or Rising or Falling or Coyote or Apex
				or SideMainAttackEnd or SideSpecialAttackEnd or SideMainAttackStart or SideSpecialAttackStart;
		}
		
		private void EnableMovement(bool enable)
		{
			var speed = m_motor.IsGrounded() ? m_groundSpeed : m_airSpeed;
			m_currentMoveSpeed = enable ? speed: 0f;
		}
		
		private void SetUpGraphics()
		{
			Instantiate(m_properties.characterModel, m_tr.position, Quaternion.identity, m_tr);
			var animator = GetComponent<Animator>();
			animator.avatar = m_properties.avatar;
			animator.runtimeAnimatorController = m_properties.animatorController;
		}

		private void SetUpAttackStrategies()
		{
			if (!TryGetComponent<Collider>(out var myCollider))
			{
				Debug.LogError("No collider found on character");
				Debug.Break();
			}

			mainAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(m_properties.mainAbilityStrategyData.ScanningStrategy, m_tr, m_targetLayers)
				.WithAbilityEffect(m_properties.mainAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
			sideMainAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(m_properties.sideMainAbilityStrategyData.ScanningStrategy, m_tr, m_targetLayers)
				.WithAbilityEffect(m_properties.sideMainAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
			upMainAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(m_properties.upMainAbilityStrategyData.ScanningStrategy, m_tr, m_targetLayers)
				.WithAbilityEffect(m_properties.upMainAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
			specialAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(m_properties.specialAbilityStrategyData.ScanningStrategy, m_tr, m_targetLayers)
				.WithAbilityEffect(m_properties.specialAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
			upSpecialAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(m_properties.upSpecialAbilityStrategyData.ScanningStrategy, m_tr, m_targetLayers)
				.WithAbilityEffect(m_properties.upSpecialAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
		}

		private void SetUpTimers()
		{
			m_jumpBufferTimer = new CountDownTimer(m_jumpBufferTime);
			m_wallJumpBufferTimer = new CountDownTimer(m_jumpBufferTime);
		}

		private void SetUpVariables()
		{
			m_currentMoveSpeed = m_groundSpeed;
			m_gravity = m_airGravity;
			m_currentFallSpeed = m_maxFallSpeed;
			m_acceleration = m_groundAcceleration;
			m_numberOfJumps = m_maxNumberOfJumps;
			m_targetRotation = m_tr.rotation;
		}

		private void SetUpComponents()
		{
			m_tr = transform;
			m_motor ??= GetComponent<PlayerMotor>();
			// m_ledgeDetector ??= GetComponent<LedgeDetector>();
			m_wallDetector ??= GetComponent<WallDetector>();
			m_ceilingDetector ??= GetComponent<CeilingDetector>();
			m_graphicsController ??= GetComponent<PlayerGraphicsController>();
			m_health ??= GetComponent<CharacterHealth>();
			SetSelfLayer();
			SetTargetLayers();
		}

		private void SetUpStateMachine()
		{
			m_stateMachine = new StateMachine();

			m_groundedState = new GroundedSubStateMachine(this, m_graphicsController,
				mainAttackDuration: m_properties.mainAbilityStrategyData.AnimDuration,
				sideMainAttackDuration: m_properties.sideMainAbilityStrategyData.AnimDuration,
				upMainAttackDuration: m_properties.upMainAbilityStrategyData.AnimDuration,
				specialAttackDuration: m_properties.specialAbilityStrategyData.AnimDuration,
				upSpecialAttackDuration: m_properties.upSpecialAbilityStrategyData.AnimDuration);
			
			m_airborneState = new AirborneSubStateMachine(this, m_graphicsController,
				mainAttackDuration: m_properties.mainAbilityStrategyData.AnimDuration,
				sideMainAttackDuration: m_properties.sideMainAbilityStrategyData.AnimDuration,
				upMainAttackDuration: m_properties.upMainAbilityStrategyData.AnimDuration,
				specialAttackDuration: m_properties.specialAbilityStrategyData.AnimDuration,
				upSpecialAttackDuration: m_properties.upSpecialAbilityStrategyData.AnimDuration);
			
			m_initState = new PlayerInit();

			FuncPredicate groundToAirborne = new(() =>
				CurrentStateMachine is GroundedSubStateMachine && !m_motor.IsGrounded() &&
				CurrentState is not (AttackState or HurtState));
			FuncPredicate airborneToGround = new(() => 
				CurrentStateMachine is AirborneSubStateMachine && m_motor.IsGrounded() &&
				CurrentState is not (AttackState or HurtState));
			
			AddTransition(m_initState, m_groundedState, 
				new FuncPredicate(() => m_stateMachine.CurrentState is PlayerInit && m_motor.IsGrounded()));
			AddTransition(m_initState, m_airborneState,
				new FuncPredicate(() => m_stateMachine.CurrentState is PlayerInit && !m_motor.IsGrounded()));
			AddTransition(m_groundedState, m_airborneState, groundToAirborne);
			AddTransition(m_airborneState, m_groundedState, airborneToGround);
			
			m_stateMachine.SetState(m_initState);
		}

		private void SetSelfLayer()
		{
			string layerName = PlayerIndex == -1 ? "TestPlayer" : $"Player {PlayerIndex}";
			var layerMask = LayerMask.NameToLayer(layerName);
			gameObject.layer = layerMask;
		}
		
		private void SetTargetLayers()
		{
			int selfLayer = gameObject.layer;
			int layerMask = Physics.AllLayers;
		    
			for (int i = 0; i < 32; i++)
			{
				if (Physics.GetIgnoreLayerCollision(selfLayer, i))
					layerMask &= ~(1 << i);
			}
		    
			int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
			layerMask &= ~(1 << ignoreLayer);

			m_targetLayers = layerMask;
		}

		private void AddTransition(IState from, IState to, IPredicate condition) =>
			m_stateMachine.AddTransition(from, to, condition);
		
		private void AddAnyTransition(IState to, IPredicate condition) => m_stateMachine.AddAnyTransition(to, condition);
		
		#endregion Private Methods
	}	
}

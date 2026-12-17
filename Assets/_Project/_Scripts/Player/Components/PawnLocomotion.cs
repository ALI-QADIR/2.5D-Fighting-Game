using Smash.Player.States;
using TripleA.Timers.ImprovedTimers;
using TripleA.Utils.Extensions;
using UnityEngine;

namespace Smash.Player.Components
{
	/// <summary>
	/// The pawn's movement: velocity integration, gravity and move-speed modes, jumping (counters, buffer),
	/// facing/rotation, and the wall/ceiling sensor checks. Plain C# owned by <see cref="CharacterPawn"/>.
	/// Tuning values stay serialized on the pawn and are read live through its internal properties, so Inspector
	/// tweaks during Play still apply. <see cref="CharacterPawn"/> keeps the FixedUpdate order and calls in here.
	/// </summary>
	public sealed class PawnLocomotion
	{
		/// <summary>Ground-plane speed below which the pawn counts as standing still (drives Idle/Moving).</summary>
		private const float k_movingSpeedEpsilon = 0.01f;

		private readonly CharacterPawn m_pawn;
		private readonly Transform m_tr;
		private readonly PlayerMotor m_motor;
		private readonly WallDetector m_wallDetector;
		private readonly CeilingDetector m_ceilingDetector;
		private readonly PawnInputRouter m_input;

		private float m_currentMoveSpeed;
		private float m_gravity;
		private float m_currentFallSpeed;
		private float m_acceleration;
		private int m_numberOfJumps;
		private bool m_isJumping;
		private Vector3 m_velocity, m_savedVelocity;
		private Quaternion m_targetRotation;
		private CountDownTimer m_jumpBufferTimer;
		private CountDownTimer m_wallJumpBufferTimer;

		public PawnLocomotion(CharacterPawn pawn, Transform tr, PlayerMotor motor, WallDetector wallDetector,
			CeilingDetector ceilingDetector, PawnInputRouter input)
		{
			m_pawn = pawn;
			m_tr = tr;
			m_motor = motor;
			m_wallDetector = wallDetector;
			m_ceilingDetector = ceilingDetector;
			m_input = input;
		}

		/// <summary>The velocity handed to the motor at the end of each FixedUpdate.</summary>
		public Vector3 Velocity => m_savedVelocity;

		/// <summary>World-space ground-plane move direction, magnitude 0..1 (analog tilt preserved).</summary>
		private Vector3 Direction => InputToWorld(m_input.MoveInput);

		#region Set-up

		public void SetUpVariables()
		{
			m_currentMoveSpeed = m_pawn.GroundSpeed;
			m_gravity = m_pawn.AirGravity;
			m_currentFallSpeed = m_pawn.MaxFallSpeed;
			m_acceleration = m_pawn.GroundAcceleration;
			m_numberOfJumps = m_pawn.MaxNumberOfJumps;
			m_targetRotation = m_tr.rotation;
		}

		public void SetUpTimers()
		{
			m_jumpBufferTimer = new CountDownTimer(m_pawn.JumpBufferTime);
			m_wallJumpBufferTimer = new CountDownTimer(m_pawn.JumpBufferTime);
		}

		#endregion Set-up

		#region Jumping

		/// <summary>Jump press: jumps now, or buffers it while out of jumps / attacking.</summary>
		public void RequestJump()
		{
			if (m_numberOfJumps <= 0)
			{
				if (m_jumpBufferTimer.IsRunning) m_jumpBufferTimer.Reset();
				m_jumpBufferTimer.Start();
				return;
			}

			if (m_pawn.CurrentState is AttackState)
			{
				if (m_jumpBufferTimer.IsRunning) m_jumpBufferTimer.Reset();
				m_jumpBufferTimer.Start();
				return;
			}
			if (m_pawn.CurrentState is not Coyote && !m_isJumping && m_pawn.IsInAirborneStateMachine)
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
			Jump(m_pawn.JumpPower);
		}

		/// <summary>Replaces the vertical velocity with an upward one of <paramref name="jumpPower"/>.</summary>
		public void Jump(float jumpPower)
		{
			// m_isClimbing = false;
			Vector3 verticalVelocity = m_tr.up * jumpPower;
			RemoveVerticalVelocity();
			m_savedVelocity += verticalVelocity;
			// Debug.Log(m_savedVelocity);
		}

		/// <summary>Fires a buffered jump press, if one is pending.</summary>
		public void ConsumeJumpBuffer()
		{
			if (!m_jumpBufferTimer.IsRunning) return;
			m_jumpBufferTimer.Reset();
			RequestJump();
		}

		#endregion Jumping

		#region State Setters

		public void SetInAir()
		{
			m_currentMoveSpeed = m_pawn.AirSpeed;
			m_gravity = m_pawn.AirGravity;
			m_acceleration = m_pawn.AirAcceleration;
			m_currentFallSpeed = m_pawn.MaxFallSpeed;
		}

		public void SetOnGround()
		{
			m_numberOfJumps = m_pawn.MaxNumberOfJumps;
			m_currentMoveSpeed = m_pawn.GroundSpeed;
			m_acceleration = m_pawn.GroundAcceleration;
			m_gravity = m_pawn.GroundGravity;

			m_currentFallSpeed = 0f;

			RemoveVerticalVelocity();
			m_motor.ShouldAdjustForGround = true;

			m_isJumping = false;
			// m_isLaunching = false;

			ConsumeJumpBuffer();
		}

		public void SetApex(bool isApex)
		{
			if (isApex)
			{
				m_currentFallSpeed = 5f;
				m_currentMoveSpeed += m_pawn.ApexSpeedBoostRatio * m_currentMoveSpeed;
			}
			else
			{
				m_currentFallSpeed = m_pawn.MaxFallSpeed;
				m_currentMoveSpeed = m_pawn.AirSpeed;
			}
		}

		public void SetFalling()
		{
			m_currentFallSpeed = m_pawn.MaxFallSpeed;
			m_currentMoveSpeed = m_pawn.AirSpeed;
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
				m_currentFallSpeed = m_pawn.MaxFallSpeed;
			}
		}

		public void SetWallSliding(bool isWallSliding)
		{
			if (isWallSliding)
			{
				m_currentFallSpeed = m_pawn.WallSlideSpeed;
				m_numberOfJumps = 1;
				m_wallJumpBufferTimer.Reset();
				ConsumeJumpBuffer();
			}
			else
			{
				m_wallJumpBufferTimer.Start();
				m_currentFallSpeed = m_pawn.MaxFallSpeed;
			}
		}

		/// <summary>Move speed back to the ground/air value (enable) or zero (disable). Used by attack wind-ups.</summary>
		public void EnableMovement(bool enable)
		{
			var speed = m_motor.IsGrounded() ? m_pawn.GroundSpeed : m_pawn.AirSpeed;
			m_currentMoveSpeed = enable ? speed: 0f;
		}

		/// <summary>No gravity until <see cref="RestoreGravity"/> (attack wind-ups hang in the air).</summary>
		public void SuspendGravity() => m_gravity = 0f;

		/// <summary>Gravity and move speed back to the ground or air mode, whichever the pawn is in.</summary>
		public void RestoreGravity()
		{
			if (m_motor.IsGrounded())
			{
				m_gravity = m_pawn.GroundGravity;
				m_currentMoveSpeed = m_pawn.GroundSpeed;
			}
			else
			{
				m_gravity = m_pawn.AirGravity;
				m_currentMoveSpeed = m_pawn.AirSpeed;
			}
		}

		#endregion State Setters

		#region Queries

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

		#endregion Queries

		#region Facing

		/// <summary>Side attacks: face screen/camera left (-1) or right (+1).</summary>
		public void Rotate(int direction)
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
			Transform cameraRelativeTo = m_pawn.CameraRelativeTo;
			if (cameraRelativeTo != null)
			{
				Vector3 camRight = Vector3Math.RemoveDotVector(cameraRelativeTo.right, up);
				Vector3 camForward = Vector3Math.RemoveDotVector(cameraRelativeTo.forward, up);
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

		public void CheckRotation()
		{
			if (!CurrentStateAllowsRotation()) return;
			SetFacingTarget(Direction);
		}

		public void HandleRotation()
		{
			// Constant angular speed: a full 180 degree turn takes m_timeToRotate, smaller corrections are quicker.
			float timeToRotate = m_pawn.TimeToRotate;
			float maxDegrees = timeToRotate > 0f ? 180f / timeToRotate * Time.deltaTime : 360f;
			m_tr.rotation = Quaternion.RotateTowards(m_tr.rotation, m_targetRotation, maxDegrees);
		}

		private bool CurrentStateAllowsRotation()
		{
			return m_pawn.CurrentState is Idle or Moving or Rising or Falling or Coyote or Apex
				or SideMainAttackEnd or SideSpecialAttackEnd or SideMainAttackStart or SideSpecialAttackStart;
		}

		#endregion Facing

		#region Sensors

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

		public void CheckWallSlide()
		{
			// if (CurrentState is Ledge) return;
			if (m_pawn.CurrentState is Falling or WallSlide or Rising or Apex)
			{
				m_wallDetector.ResetSensorHits();
				m_wallDetector.CheckForWall();
			}
		}

		public void CheckForCeiling()
		{
			if (m_pawn.CurrentState is not Rising) return;

			m_ceilingDetector.ResetSensorHits();
			m_ceilingDetector.CheckForCeiling();

			if (!m_ceilingDetector.IsCeilingDetected()) return;

			Vector3 verticalVelocity =
				Vector3.Min(Vector3.zero, Vector3Math.ExtractDotVector(m_savedVelocity, m_tr.up));
			RemoveVerticalVelocity();
			m_savedVelocity += verticalVelocity;
		}

		#endregion Sensors

		#region Velocity

		public void HandleVelocity()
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

		/// <summary>Adds an instantaneous velocity change (knockback push).</summary>
		public void AddVelocity(Vector3 velocity) => m_savedVelocity += velocity;

		public void RemoveVerticalVelocity()
		{
			m_savedVelocity = Vector3Math.RemoveDotVector(m_savedVelocity, m_tr.up);
		}

		/// <summary>Clears the whole ground-plane component, keeping only vertical velocity.</summary>
		public void RemoveHorizontalVelocity()
		{
			m_savedVelocity = Vector3Math.ExtractDotVector(m_savedVelocity, m_tr.up);
		}

		#endregion Velocity
	}
}

using Smash.Player.States;
using UnityEngine;

namespace Smash.Player.Components
{
	/// <summary>
	/// Turns <c>IInputHandler</c> calls into pawn state: the move vector and the attack
	/// hold/tap flags the sub-state machines read. Plain C# owned by <see cref="CharacterPawn"/>, which keeps
	/// the <c>IInputHandler</c> surface and forwards each call here in one line.
	/// </summary>
	public sealed class PawnInputRouter
	{
		/// <summary>An attack released within this many seconds of its press is a tap, otherwise a held (charged) attack.</summary>
		public const float k_tapThreshold = 0.2f;

		private readonly CharacterPawn m_pawn;
		private Vector2 m_moveInput;
		private bool m_hasAnalogInput;

		public PawnInputRouter(CharacterPawn pawn) => m_pawn = pawn;

		/// <summary>Raw move input, clamped to magnitude 1 (analog tilt preserved). Stick space, not world space.</summary>
		public Vector2 MoveInput => m_moveInput;

		private PlayerSubStateMachine StateMachine => m_pawn.CurrentStateMachine;

		private static bool IsTap(float heldTime) => heldTime <= k_tapThreshold;

		#region Movement

		// The discrete DPad channel still fires (it feeds the combo engine until Milestone 8), but once analog Move
		// input has been seen it no longer drives movement: the analog value is the single source of truth, and the
		// delayed, axis-snapped DPad commands would otherwise overwrite it.
		public void HandleRightInput() => SetDiscreteMoveInput(Vector2.right);

		public void HandleLeftInput() => SetDiscreteMoveInput(Vector2.left);

		public void HandleDpadNullInput() => SetDiscreteMoveInput(Vector2.zero);

		public void HandleMoveInput(Vector2 input)
		{
			m_hasAnalogInput = true;
			m_moveInput = Vector2.ClampMagnitude(input, 1f);
		}

		private void SetDiscreteMoveInput(Vector2 input)
		{
			if (m_hasAnalogInput) return;
			m_moveInput = input;
		}

		public void HandleUpInput()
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

		public void HandleDownInput()
		{
			// if (m_motor.IsGrounded())
			// {
			// pass through platform
			// return;
			// }
		}

		public void HandleJumpInput() => m_pawn.RequestJump();

		#endregion Movement

		#region Attacks

		public void HandleMainAttackInputStart()
		{
			StateMachine.MainAttackHold = true;
		}

		public void HandleMainAttackInputEnd(float heldTime)
		{
			StateMachine.MainAttackTap = IsTap(heldTime);
			StateMachine.MainAttackHold = false;
			m_pawn.mainAbilityStrategy.SetAbilityModifier(heldTime);
		}

		public void HandleSideMainAttackInputStart(int direction)
		{
			m_pawn.Rotate(direction);
			StateMachine.SideMainAttackHold = true;
		}

		public void HandleSideMainAttackInputEnd(float heldTime, int direction)
		{
			m_pawn.Rotate(direction);
			StateMachine.SideMainAttackTap = IsTap(heldTime);
			StateMachine.SideMainAttackHold = false;
			m_pawn.sideMainAbilityStrategy.SetAbilityModifier(heldTime);
		}

		public void HandleUpMainAttackInputStart()
		{
			StateMachine.UpMainAttackHold = true;
		}

		public void HandleUpMainAttackInputEnd(float heldTime)
		{
			StateMachine.UpMainAttackTap = IsTap(heldTime);
			StateMachine.UpMainAttackHold = false;
			m_pawn.upMainAbilityStrategy.SetAbilityModifier(heldTime);
		}

		public void HandleDownMainAttackInputStart()
		{
			StateMachine.DownMainAttackHold = true;
		}

		public void HandleDownMainAttackInputEnd(float heldTime)
		{
			StateMachine.DownMainAttackTap = IsTap(heldTime);
			StateMachine.DownMainAttackHold = false;
		}

		public void HandleSpecialAttackInputStart()
		{
			StateMachine.SpecialAttackHold = true;
		}

		public void HandleSpecialAttackInputEnd(float heldTime)
		{
			StateMachine.SpecialAttackTap = IsTap(heldTime);
			StateMachine.SpecialAttackHold = false;
			m_pawn.specialAbilityStrategy.SetAbilityModifier(heldTime);
		}

		public void HandleSideSpecialAttackInputStart(int direction)
		{
			m_pawn.Rotate(direction);
			StateMachine.SideSpecialAttackHold = true;
		}

		public void HandleSideSpecialAttackInputEnd(float heldTime, int direction)
		{
			m_pawn.Rotate(direction);
			StateMachine.SideSpecialAttackTap = IsTap(heldTime);
			StateMachine.SideSpecialAttackHold = false;
		}

		public void HandleDownSpecialAttackInputStart()
		{
			StateMachine.DownSpecialAttackHold = true;
		}

		public void HandleDownSpecialAttackInputEnd(float heldTime)
		{
			StateMachine.DownSpecialAttackTap = IsTap(heldTime);
			StateMachine.DownSpecialAttackHold = false;
		}

		public void HandleUpSpecialAttackInputStart()
		{
			StateMachine.UpSpecialAttackHold = true;
		}

		public void HandleUpSpecialAttackInputEnd(float heldTime)
		{
			StateMachine.UpSpecialAttackTap = IsTap(heldTime);
			StateMachine.UpSpecialAttackHold = false;
		}

		#endregion Attacks
	}
}

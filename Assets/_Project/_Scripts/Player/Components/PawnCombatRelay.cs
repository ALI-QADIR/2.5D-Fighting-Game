using Smash.Player.AbilityStrategies;
using Smash.Player.States;
using UnityEngine;

namespace Smash.Player.Components
{
	/// <summary>
	/// The pawn's attacks: the eight <see cref="AbilityStrategy"/> instances built from
	/// <see cref="CharacterPropertiesSO"/>, and the 24 wind-up / execute / finish hooks the attack states call.
	/// Plain C# owned by <see cref="CharacterPawn"/>, which keeps same-named forwarders for the state machine and
	/// <see cref="AnimationEventReceiver"/>. Movement side effects go through <see cref="PawnLocomotion"/>.
	/// </summary>
	public sealed class PawnCombatRelay
	{
		private readonly CharacterPawn m_pawn;
		private readonly PawnLocomotion m_locomotion;

		public PawnCombatRelay(CharacterPawn pawn, PawnLocomotion locomotion)
		{
			m_pawn = pawn;
			m_locomotion = locomotion;
		}

		private PlayerSubStateMachine CurrentStateMachine => m_pawn.CurrentStateMachine;

		#region AttackStrategies

		// Side special, down main and down special have no strategy yet (null): completing the grid is Milestone 8.
		public AbilityStrategy MainAbilityStrategy { get; private set; }
		public AbilityStrategy SideMainAbilityStrategy { get; private set; }
		public AbilityStrategy UpMainAbilityStrategy { get; private set; }
		public AbilityStrategy DownMainAbilityStrategy { get; private set; }
		public AbilityStrategy SpecialAbilityStrategy { get; private set; }
		public AbilityStrategy SideSpecialAbilityStrategy { get; private set; }
		public AbilityStrategy UpSpecialAbilityStrategy { get; private set; }
		public AbilityStrategy DownSpecialAbilityStrategy { get; private set; }

		public void SetUpAttackStrategies(CharacterPropertiesSO properties, Transform tr, int targetLayers,
			Collider myCollider)
		{
			MainAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(properties.mainAbilityStrategyData.ScanningStrategy, tr, targetLayers)
				.WithAbilityEffect(properties.mainAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
			SideMainAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(properties.sideMainAbilityStrategyData.ScanningStrategy, tr, targetLayers)
				.WithAbilityEffect(properties.sideMainAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
			UpMainAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(properties.upMainAbilityStrategyData.ScanningStrategy, tr, targetLayers)
				.WithAbilityEffect(properties.upMainAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
			SpecialAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(properties.specialAbilityStrategyData.ScanningStrategy, tr, targetLayers)
				.WithAbilityEffect(properties.specialAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
			UpSpecialAbilityStrategy = AbilityStrategyFactory.CreateAttackStrategy()
				.WithScanner(properties.upSpecialAbilityStrategyData.ScanningStrategy, tr, targetLayers)
				.WithAbilityEffect(properties.upSpecialAbilityStrategyData.AbilityEffects)
				.WithOwningCollider(myCollider);
			
		}

		#endregion AttackStrategies

		#region Attack Setters

		public void SetMainAttackWindup()
		{
			// Debug.Log("Main Attack Wind Up");
			m_locomotion.EnableMovement(false);
			m_locomotion.RemoveVerticalVelocity();
			m_locomotion.SuspendGravity();
		}

		public void SetMainAttackExecute()
		{
			// Debug.Log("Main Attack End");
			m_locomotion.EnableMovement(false);
		}

		public void SetMainAttackFinish()
		{
			// Debug.Log("Main Attack Finished");
			m_locomotion.EnableMovement(true);
			CurrentStateMachine.MainAttackHold = false;
			CurrentStateMachine.MainAttackTap = false;
			m_locomotion.RestoreGravity();
		}

		public void SetSideMainAttackWindUp()
		{
			// Debug.Log("Side Main Attack Windup");
			m_locomotion.EnableMovement(false);
		}
		
		public void SetSideMainAttackExecute()
		{
			// Debug.Log("Side Main Attack Execute");
			m_locomotion.EnableMovement(false);
		}

		public void SetSideMainAttackFinish()
		{
			// Debug.Log("Side Main Attack Finish");
			m_locomotion.EnableMovement(true);
			CurrentStateMachine.SideMainAttackHold = false;
			CurrentStateMachine.SideMainAttackTap = false;
			m_locomotion.RestoreGravity();
		}
		
		public void SetUpMainAttackWindUp()
		{
			// Debug.Log("Up Main Attack Windup");
			m_locomotion.EnableMovement(false);
		}
		
		public void SetUpMainAttackExecute()
		{
			// Debug.Log("up Main Attack Execute");
			m_locomotion.EnableMovement(true);
			
		}

		public void SetUpMainAttackFinish()
		{
			// Debug.Log("Up Main Attack Finish");
			m_locomotion.EnableMovement(true);
			CurrentStateMachine.UpMainAttackHold = false;
			CurrentStateMachine.UpMainAttackTap = false;
			m_locomotion.RestoreGravity();
		}
		
		public void SetDownMainAttackWindUp()
		{
			// Debug.Log("Down Main Attack Windup");
			m_locomotion.EnableMovement(false);
		}
		
		public void SetDownMainAttackExecute()
		{
			// Debug.Log("Down Main Attack Execute");
			m_locomotion.EnableMovement(false);
		}

		public void SetDownMainAttackFinish()
		{
			// Debug.Log("Down Main Attack Finish");
			m_locomotion.EnableMovement(true);
			CurrentStateMachine.DownMainAttackHold = false;
			CurrentStateMachine.DownMainAttackTap = false;
			m_locomotion.RestoreGravity();
		}
		
		public void SetSpecialAttackWindup()
		{
			// Debug.Log("Special Attack Wind Up");
			m_locomotion.EnableMovement(false);
			m_locomotion.RemoveVerticalVelocity();
			m_locomotion.SuspendGravity();
		}

		public void SetSpecialAttackExecute()
		{
			// Debug.Log("Special Attack End");
			m_locomotion.EnableMovement(false);
		}

		public void SetSpecialAttackFinish()
		{
			// Debug.Log("Special Attack Finished");
			CurrentStateMachine.SpecialAttackHold = false;
			CurrentStateMachine.SpecialAttackTap = false;
			m_locomotion.EnableMovement(true);
			m_locomotion.RestoreGravity();
			m_locomotion.ConsumeJumpBuffer();
		}

		public void SetSideSpecialAttackWindUp()
		{
			// Debug.Log("Side Special Attack Windup");
			m_locomotion.EnableMovement(false);
		}
		
		public void SetSideSpecialAttackExecute()
		{
			// Debug.Log("Side Special Attack Execute");
			m_locomotion.EnableMovement(false);
		}

		public void SetSideSpecialAttackFinish()
		{
			// Debug.Log("Side Special Attack Finish");
			m_locomotion.EnableMovement(true);
			CurrentStateMachine.SideSpecialAttackHold = false;
			CurrentStateMachine.SideSpecialAttackTap = false;
			m_locomotion.RestoreGravity();
		}
		
		public void SetUpSpecialAttackWindUp()
		{
			// Debug.Log("Up Special Attack Windup");
			m_locomotion.EnableMovement(false);
		}
		
		public void SetUpSpecialAttackExecute()
		{
			// Debug.Log("up Special Attack Execute");
			m_locomotion.EnableMovement(false);
		}

		public void SetUpSpecialAttackFinish()
		{
			// Debug.Log("Up Special Attack Finish");
			m_locomotion.EnableMovement(true);
			CurrentStateMachine.UpSpecialAttackHold = false;
			CurrentStateMachine.UpSpecialAttackTap = false;
			m_locomotion.RestoreGravity();
		}
		
		public void SetDownSpecialAttackWindUp()
		{
			// Debug.Log("Down Special Attack Windup");
			m_locomotion.EnableMovement(false);
		}
		
		public void SetDownSpecialAttackExecute()
		{
			// Debug.Log("Down Special Attack Execute");
			m_locomotion.EnableMovement(false);
		}

		public void SetDownSpecialAttackFinish()
		{
			// Debug.Log("Down Special Attack Finish");
			m_locomotion.EnableMovement(true);
			CurrentStateMachine.DownSpecialAttackHold = false;
			CurrentStateMachine.DownSpecialAttackTap = false;
			m_locomotion.RestoreGravity();
		}

		#endregion Attack Setters
	}
}

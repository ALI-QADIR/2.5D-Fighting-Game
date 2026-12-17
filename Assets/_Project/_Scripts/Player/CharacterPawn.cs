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
		
		private bool m_isKnockedBack;
		private bool m_isTossedUp;

		public bool IsStunned { get; set; }

		// private bool m_isLaunching;
		// private bool m_isClimbing;
		
		private int m_targetLayers;
		private Transform m_tr;
		private StateMachine m_stateMachine;

		private GroundedSubStateMachine m_groundedState;
		private AirborneSubStateMachine m_airborneState;
		private PlayerInit m_initState;

		private PawnInputRouter m_input;
		private PawnLocomotion m_locomotion;

		#endregion Fields

		#region Properties
		
		public float CoyoteTime => m_coyoteTime;
		public float ApexTime => m_apexTime;
		
		public IState CurrentState { get; set; }
		public PlayerSubStateMachine CurrentStateMachine { get; set; }

		// Tuning read live by PawnLocomotion (the serialized values stay here, so the prefab is untouched).
		internal float GroundGravity => m_groundGravity;
		internal float GroundSpeed => m_groundSpeed;
		internal float GroundAcceleration => m_groundAcceleration;
		internal float AirGravity => m_airGravity;
		internal float AirSpeed => m_airSpeed;
		internal float AirAcceleration => m_airAcceleration;
		internal float MaxFallSpeed => m_maxFallSpeed;
		internal float JumpPower => m_jumpPower;
		internal int MaxNumberOfJumps => m_maxNumberOfJumps;
		internal float WallSlideSpeed => m_wallSlideSpeed;
		internal float TimeToRotate => m_timeToRotate;
		internal float JumpBufferTime => m_jumpBufferTime;
		internal float ApexSpeedBoostRatio => m_apexSpeedBoostRatio;
		internal Transform CameraRelativeTo => m_cameraRelativeTo;
		internal bool IsInAirborneStateMachine => m_stateMachine.CurrentState is AirborneSubStateMachine;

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
			m_locomotion.CheckWallSlide();
			m_locomotion.CheckForCeiling();
			m_locomotion.CheckRotation();
			m_locomotion.HandleRotation();
			
			m_motor.CheckForGround();

			m_motor.SetExtendedSensor(m_motor.IsGrounded());
			
			m_locomotion.HandleVelocity();
			
			m_motor.SetVelocity(m_locomotion.Velocity);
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
			m_locomotion.Jump(power);
			m_locomotion.SetInAir();
		}
		
		public void HandleTossUpAbility(float power, Vector3 direction, float modifier)
		{
			m_graphicsController.SetTossUpParameters(HurtAnimationDirection(direction), 1 / modifier);
			m_isTossedUp = true;
			m_motor.ShouldAdjustForGround = false;
			m_locomotion.Jump(power);
			m_locomotion.SetInAir();
		}

		/// <param name="direction">Ground-plane push direction (normalized).</param>
		public void HandleKnockBackAbility(float force, Vector3 direction, float modifier)
		{
			m_graphicsController.SetKnockBackParameters(HurtAnimationDirection(direction), 1/modifier);
			m_isKnockedBack = true;
			m_locomotion.RemoveHorizontalVelocity();
			m_locomotion.AddVelocity(Vector3Math.RemoveDotVector(direction, m_tr.up).normalized * force);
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

		// IInputHandler surface: one-line forwarders into PawnInputRouter (Milestone 5 pass 5.1).

		public override void SetIndex(int index)
		{
			PlayerIndex = index;
		}

		public override void HandleRightInput() => m_input.HandleRightInput();
		public override void HandleLeftInput() => m_input.HandleLeftInput();
		public override void HandleDpadNullInput() => m_input.HandleDpadNullInput();
		public override void HandleMoveInput(Vector2 input) => m_input.HandleMoveInput(input);
		public override void HandleUpInput() => m_input.HandleUpInput();
		public override void HandleDownInput() => m_input.HandleDownInput();
		public override void HandleJumpInput() => m_input.HandleJumpInput();
		public override void HandleMainAttackInputStart() => m_input.HandleMainAttackInputStart();
		public override void HandleMainAttackInputEnd(float heldTime) => m_input.HandleMainAttackInputEnd(heldTime);
		public override void HandleSideMainAttackInputStart(int direction) => m_input.HandleSideMainAttackInputStart(direction);
		public override void HandleSideMainAttackInputEnd(float heldTime, int direction) => m_input.HandleSideMainAttackInputEnd(heldTime, direction);
		public override void HandleUpMainAttackInputStart() => m_input.HandleUpMainAttackInputStart();
		public override void HandleUpMainAttackInputEnd(float heldTime) => m_input.HandleUpMainAttackInputEnd(heldTime);
		public override void HandleDownMainAttackInputStart() => m_input.HandleDownMainAttackInputStart();
		public override void HandleDownMainAttackInputEnd(float heldTime) => m_input.HandleDownMainAttackInputEnd(heldTime);
		public override void HandleSpecialAttackInputStart() => m_input.HandleSpecialAttackInputStart();
		public override void HandleSpecialAttackInputEnd(float heldTime) => m_input.HandleSpecialAttackInputEnd(heldTime);
		public override void HandleSideSpecialAttackInputStart(int direction) => m_input.HandleSideSpecialAttackInputStart(direction);
		public override void HandleSideSpecialAttackInputEnd(float heldTime, int direction) => m_input.HandleSideSpecialAttackInputEnd(heldTime, direction);
		public override void HandleDownSpecialAttackInputStart() => m_input.HandleDownSpecialAttackInputStart();
		public override void HandleDownSpecialAttackInputEnd(float heldTime) => m_input.HandleDownSpecialAttackInputEnd(heldTime);
		public override void HandleUpSpecialAttackInputStart() => m_input.HandleUpSpecialAttackInputStart();
		public override void HandleUpSpecialAttackInputEnd(float heldTime) => m_input.HandleUpSpecialAttackInputEnd(heldTime);

		/// <summary>Sets (or clears, with null) the transform move input is read relative to. Milestone 3's camera sets this.</summary>
		public void SetCameraRelativeTo(Transform cameraTransform) => m_cameraRelativeTo = cameraTransform;

		/// <summary>Jump press (from <see cref="PawnInputRouter"/>): jumps now, or buffers it while out of jumps / attacking.</summary>
		internal void RequestJump() => m_locomotion.RequestJump();

		#endregion Input Handler

		#region State Setters

		public void SetInAir() => m_locomotion.SetInAir();

		public void SetOnGround() => m_locomotion.SetOnGround();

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

		public void SetApex(bool isApex) => m_locomotion.SetApex(isApex);

		public void SetFalling() => m_locomotion.SetFalling();

		public void SetOnLedge(bool isLedge) => m_locomotion.SetOnLedge(isLedge);

		public void SetWallSliding(bool isWallSliding) => m_locomotion.SetWallSliding(isWallSliding);

		#endregion State Setters
		
		public bool IsGrounded() => m_locomotion.IsGrounded();
		public bool IsRising() => m_locomotion.IsRising();
		public bool IsFalling() => m_locomotion.IsFalling();
		public bool IsMoving() => m_locomotion.IsMoving();
		
		// public bool IsLedgeGrab() => m_ledgeDetector.IsLedgeDetected();
		public bool IsWallDetected() => m_locomotion.IsWallDetected();

		public bool IsKnockedBack() => m_isKnockedBack;
		public bool IsTossedUp() => m_isTossedUp;

		#endregion Public Methods

		#region Private Methods
		
		/// <summary>Side attacks: face screen/camera left (-1) or right (+1).</summary>
		internal void Rotate(int direction) => m_locomotion.Rotate(direction);
		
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

		private void SetUpTimers() => m_locomotion.SetUpTimers();

		private void SetUpVariables() => m_locomotion.SetUpVariables();

		private void SetUpComponents()
		{
			m_tr = transform;
			m_input = new PawnInputRouter(this);
			m_motor ??= GetComponent<PlayerMotor>();
			// m_ledgeDetector ??= GetComponent<LedgeDetector>();
			m_wallDetector ??= GetComponent<WallDetector>();
			m_ceilingDetector ??= GetComponent<CeilingDetector>();
			m_graphicsController ??= GetComponent<PlayerGraphicsController>();
			m_health ??= GetComponent<CharacterHealth>();
			m_locomotion = new PawnLocomotion(this, m_tr, m_motor, m_wallDetector, m_ceilingDetector, m_input);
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

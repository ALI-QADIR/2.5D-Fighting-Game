using Smash.Player.CommandPattern;
using Smash.Player.CommandPattern.ActionCommands;
using Smash.Player.CommandPattern.Controllers;
using Smash.Player.Input;
using Smash.System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Smash.Player
{
	[RequireComponent(typeof(PlayerInput))]
	[RequireComponent(typeof(PlayerInputActionsController))]
	public class PlayerController : BaseController
	{
		[SerializeField] protected PlayerInputActionsController _inputActionsController;
		[SerializeField] protected PlayerInput _playerInputComponent;
		[field: SerializeField] private ButtonActionController ButtonActionControllerComponent { get; set; }
		[field: SerializeField] private DPadActionController DPadActionControllerComponent { get; set; }
		[field: SerializeField] private UiActionController UiActionControllerComponent { get; set; }


		[Header("Debug")] 
		[SerializeField] private bool m_enableInvokerDebug = true;
		[SerializeField] private bool m_enableQueueDebug = true;
		
		protected PlayerInputActions _inputActions;
		protected UiActionCommandInvoker UiCommandInvoker { get; private set; }
		
		[field:SerializeField] public int PlayerIndex { get; private set; }

		/// <summary>This player's input events (e.g. analog Move/Look) for systems outside the command pipeline.</summary>
		public PlayerInputActionsController InputActions => _inputActionsController;

		protected override void Awake()
		{
			base.Awake();
			transform.SetParent(PlayerControllerManager.Instance.transform);
			_inputActionsController ??= GetComponent<PlayerInputActionsController>();
			_playerInputComponent ??= GetComponent<PlayerInput>();
			ButtonActionControllerComponent ??= GetComponent<ButtonActionController>();
			DPadActionControllerComponent ??= GetComponent<DPadActionController>();
			UiActionControllerComponent ??= GetComponent<UiActionController>();
			
			// PlayerInput raises *either* the C# events or the Unity events, depending on its Notification Behavior.
			// The PlayerController prefab uses Invoke Unity Events, under which onDeviceLost/onDeviceRegained never
			// fire, so listen to both to stay correct whichever behavior the prefab uses.
			_playerInputComponent.onDeviceLost += DeviceLost;
			_playerInputComponent.onDeviceRegained += DeviceRegained;
			_playerInputComponent.deviceLostEvent.AddListener(DeviceLost);
			_playerInputComponent.deviceRegainedEvent.AddListener(DeviceRegained);
			
			GameplayCommandInvoker.Debugging = m_enableInvokerDebug;
			ComboQueueManager.Debugging = m_enableQueueDebug;
			
			Initialise();
		}

		protected override void InitialiseCommandInvoker()
		{
			base.InitialiseCommandInvoker();
			UiCommandInvoker ??= new UiActionCommandInvoker();
			UiCommandInvoker.OnCommandExecutionStarted += OnUiCommandExecutionFinished;
		}

		public override void Dispose()
		{
			UiCommandInvoker.OnCommandExecutionStarted -= OnUiCommandExecutionFinished;
			base.Dispose();
		}

		private void OnDisable()
		{
			_playerInputComponent.onDeviceLost -= DeviceLost;
			_playerInputComponent.onDeviceRegained -= DeviceRegained;
			_playerInputComponent.deviceLostEvent.RemoveListener(DeviceLost);
			_playerInputComponent.deviceRegainedEvent.RemoveListener(DeviceRegained);
		}

		private void Initialise()
		{
			_inputActionsController.InitialiseInputActions(_playerInputComponent);
			PlayerIndex = _playerInputComponent.playerIndex;
			Debug.Log("Initialising player " + PlayerIndex);
			InitialiseActionControllers();
		}

		public void EnablePlayerInput()
		{
			_inputActionsController.SetPlayerInputEnabled();
		}

		public void EnableUiInput()
		{
			_inputActionsController.SetUiInputEnabled();
		}

		public void DisableAllInput()
		{
			_inputActionsController.DisableAllInput();
		}
		
		private void InitialiseActionControllers()
		{
			ButtonActionControllerComponent.Initialise(_inputActionsController, ComboQueueManager);
			DPadActionControllerComponent.Initialise(_inputActionsController, ComboQueueManager);
			UiActionControllerComponent.Initialise(_inputActionsController, ComboQueueManager);
		}

		protected override void OnGameplayCommandExecutionStarted(IGameplayActionCommand command)
		{
			// Debug.Log("Command " + command.ActionName + " started.\nPlayer index: " + PlayerIndex, gameObject);
			command.SetCommandParameters(PlayerIndex);
			SetEventArgs(command);
			InvokeEvent();
		}

		protected override void OnGameplayCommandExecutionFinished(IGameplayActionCommand command)
		{
			// Debug.Log("Command " + command.ActionName + " finished.\nPlayer index: " + PlayerIndex, gameObject);
			command.SetCommandParameters(PlayerIndex, true);
			SetEventArgs(command);
			InvokeEvent();
		}

		protected override void OnUiCommandExecutionFinished(IGameplayActionCommand command)
		{
			Debug.Log("Command " + command.ActionName + " finished.\nPlayer index: " + PlayerIndex, gameObject);
			command.SetCommandParameters(PlayerIndex, true);
			SetEventArgs(command);
			InvokeEvent();
		}
		
		private void DeviceLost(PlayerInput _)
		{
			PlayerControllerManager.Instance.PlayerDeviceLost(PlayerIndex);
			Debug.Log("Device lost");
		}

		private void DeviceRegained(PlayerInput _)
		{
			PlayerControllerManager.Instance.PlayerDeviceRegained(PlayerIndex);
			Debug.Log("Device regained");
		}
	}
}

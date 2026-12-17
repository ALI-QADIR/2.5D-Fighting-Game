using System.Collections.Generic;
using System.Linq;
using TripleA.Utils.Singletons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Smash.System
{
	public class PlayerDevicesManager : PersistentSingleton<PlayerDevicesManager>
	{
		[Header("Debug")]
		[SerializeField] private bool m_debug;

		private InputAction m_joinInputAction;
		private List<InputDevice> m_activeInputDevices;

		private int m_currentAllowedPlayerCount;
		private int CurrentAllowedPlayerCount
		{
			get => m_currentAllowedPlayerCount;
			set =>
				m_currentAllowedPlayerCount = PlayerInputManager.instance.maxPlayerCount >= value
					? value
					: PlayerInputManager.instance.maxPlayerCount;
		}

		protected override void Awake()
		{
			base.Awake();
			m_activeInputDevices = new List<InputDevice>();

			m_joinInputAction = new InputAction(binding: "/*/*");
			EnablePlayerJoining(0);
		}

		private void Start()
		{
			m_joinInputAction.started += JoinPerformed;
		}

		private void OnDisable()
		{
			m_joinInputAction.started -= JoinPerformed;
		}

		private void OnDestroy()
		{
			m_joinInputAction.Dispose();
		}

		public void EnablePlayerJoining(int newCurrentAllowedPlayerCount)
		{
			if (CurrentAllowedPlayerCount != newCurrentAllowedPlayerCount)
			{
				CurrentAllowedPlayerCount = newCurrentAllowedPlayerCount;
				RefreshDevices();
			}
			m_joinInputAction.Enable();
		}

		public void DisablePlayerJoining()
		{
			m_joinInputAction.Disable();
		}
		
		/// <summary>
		/// Removes a joined device and its player. Destroying the player's PlayerInput raises
		/// <see cref="PlayerControllerManager.OnPlayerRemoved"/>, which tears down any pawn.
		/// </summary>
		public void RemoveDevice(InputDevice device)
		{
			if (!m_activeInputDevices.Remove(device)) return;

			PlayerInput input = PlayerInput.all.FirstOrDefault(p => p.devices.Contains(device))
			                    ?? PlayerInput.all.FirstOrDefault(p => p.user.lostDevices.Contains(device));
			if (input != null)
			{
				// Deactivate first so PlayerInput's leave notification fires now, not at end of frame,
				// and callers that read joined players straight after see the removal.
				input.gameObject.SetActive(false);
				Destroy(input.gameObject);
			}
			Log($"Removed device {device.displayName}");
		}

		private void JoinPerformed(InputAction.CallbackContext context)
		{
			CheckAndAddInputDevices(context.control.device);
		}

		/// <summary>Trims joined players down to the allowed count, removing the most recently joined first.</summary>
		private void RefreshDevices()
		{
			while (m_activeInputDevices.Count > CurrentAllowedPlayerCount)
				RemoveDevice(m_activeInputDevices[^1]);
		}

		/// <summary>Lowest player index not held by a live PlayerInput, so a freed slot is reused.</summary>
		private static int NextFreePlayerIndex()
		{
			var used = PlayerInput.all.Select(p => p.playerIndex).ToHashSet();
			int index = 0;
			while (used.Contains(index)) index++;
			return index;
		}

		private void Log(string message)
		{
			if (m_debug) Debug.Log($"[PlayerDevicesManager] {message}");
		}

		private void CheckAndAddInputDevices(InputDevice device)
		{
			if (PlayerInput.all.SelectMany(input => input.devices).Contains(device))
			{
				Log("Device already in use");
				return;
			}

			// ignore mouse input (sanity check)
			if (device is Mouse)
			{
				Log("Ignoring mouse input");
				return;
			}

			if (m_activeInputDevices.Count >= CurrentAllowedPlayerCount)
			{
				Log("Max player count reached");
				return;
			}

			if (m_activeInputDevices.Contains(device))
			{
				Log("Device already added");
				return;
			}

			int playerIndex = NextFreePlayerIndex();
			m_activeInputDevices.Add(device);
			if (!PlayerControllerManager.Instance.AddInputDeviceAndJoinPlayer(playerIndex, device))
			{
				m_activeInputDevices.Remove(device);
				return;
			}
			Debug.Log($"Joined player {playerIndex}, device: {device.displayName}");
		}
	}
}

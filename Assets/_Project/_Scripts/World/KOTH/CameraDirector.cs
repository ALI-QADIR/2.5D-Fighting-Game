using System.Collections.Generic;
using Smash.Player;
using Smash.Player.Input;
using Unity.Cinemachine;
using UnityEngine;

namespace Smash.World.KOTH
{
	/// <summary>
	/// Owns the KOTH cameras. Each local player gets a <see cref="PlayerCameraRig"/> (their own Unity camera +
	/// CinemachineBrain + 3rd-person climb camera on a private Cinemachine channel). The summit camera is one
	/// shared, static CinemachineCamera visible on every player's channel, so everyone on the summit renders the
	/// same frame (Milestone 10's shared-feed split-screen depends on that).
	/// Switching a player to the summit disables their climb camera; their brain then blends to the summit camera.
	/// Rigs and the summit camera are built at runtime, so the scene only needs this component and a summit anchor.
	/// </summary>
	public class CameraDirector : MonoBehaviour
	{
		private const int k_climbPriority = 20;
		private const int k_summitPriority = 10;
		private const int k_maxPlayers = 8; // Cinemachine Channel01..Channel08

		[Header("Scene")]
		[Tooltip("Camera used before any player joins; disabled while player cameras exist. Defaults to Camera.main.")]
		[SerializeField] private Camera m_sceneCamera;
		[Tooltip("Centre of the summit plane. The summit camera frames this, drifting gently toward summited players.")]
		[SerializeField] private Transform m_summitAnchor;
		[Tooltip("Optional hand-placed summit camera. If empty, one is built at the anchor + offset below.")]
		[SerializeField] private CinemachineCamera m_summitCamera;

		[Header("Summit camera (when built at runtime)")]
		[Tooltip("World-space offset from the summit anchor. Should look in from the non-gate side.")]
		[SerializeField] private Vector3 m_summitCameraOffset = new(0f, 14f, -20f);
		[SerializeField] private float m_summitFieldOfView = 45f;
		[Tooltip("How strongly summited players pull the framing off the anchor (0 = static, 1 = full centroid).")]
		[SerializeField, Range(0f, 1f)] private float m_summitTrackingWeight = 0.35f;
		[SerializeField] private Vector2 m_summitDamping = new(1.5f, 1.5f);

		[Header("Climb camera")]
		[SerializeField] private float m_climbRadius = 7f;
		[SerializeField] private Vector3 m_climbTargetOffset = new(0f, 1.5f, 0f);
		[SerializeField] private float m_climbFieldOfView = 60f;
		[Tooltip("Degrees per second at full right-stick deflection (x = yaw, y = pitch).")]
		[SerializeField] private Vector2 m_lookSpeed = new(180f, 110f);
		[SerializeField] private Vector2 m_pitchRange = new(-10f, 60f);
		[SerializeField] private float m_startPitch = 18f;
		[SerializeField] private bool m_invertY;
		[Tooltip("Layers the climb camera won't pass through. Player layers are always removed at runtime.")]
		[SerializeField] private LayerMask m_cameraCollision = ~0;

		[Header("Blend")]
		[SerializeField] private CinemachineBlendDefinition m_blend =
			new(CinemachineBlendDefinition.Styles.EaseInOut, 1.2f);

		private readonly Dictionary<int, PlayerCameraRig> m_rigs = new();
		private CinemachineTargetGroup m_summitGroup;
		private OutputChannels m_allPlayerChannels;

		public CinemachineBlendDefinition Blend => m_blend;

		#region Unity Methods

		private void Awake()
		{
			if (m_sceneCamera == null) m_sceneCamera = Camera.main;
			for (int i = 0; i < k_maxPlayers; i++) m_allPlayerChannels |= ChannelFor(i);
			m_cameraCollision &= ~PlayerLayerMask();
			SetUpSummitCamera();
		}

		#endregion Unity Methods

		#region Public Methods

		public void AddPlayer(int playerIndex, CharacterPawn pawn, PlayerInputActionsController input)
		{
			if (playerIndex is < 0 or >= k_maxPlayers)
			{
				Debug.LogError($"[CameraDirector] Player index {playerIndex} out of range (max {k_maxPlayers}).");
				return;
			}
			RemovePlayer(playerIndex);

			var rigObject = new GameObject($"PlayerCameraRig (P{playerIndex})");
			rigObject.transform.SetParent(transform, false);
			var rig = rigObject.AddComponent<PlayerCameraRig>();
			rig.Build(this, playerIndex, ChannelFor(playerIndex), pawn, input, m_sceneCamera);
			m_rigs.Add(playerIndex, rig);

			if (m_sceneCamera != null) m_sceneCamera.gameObject.SetActive(false);
			EnsureAudioListener();
		}

		public void RemovePlayer(int playerIndex)
		{
			if (!m_rigs.Remove(playerIndex, out PlayerCameraRig rig)) return;
			if (rig != null)
			{
				if (m_summitGroup != null && rig.Pawn != null) m_summitGroup.RemoveMember(rig.Pawn.transform);
				Destroy(rig.gameObject);
			}
			if (m_rigs.Count == 0 && m_sceneCamera != null) m_sceneCamera.gameObject.SetActive(true);
			EnsureAudioListener();
		}

		/// <summary>Blend this player's view to the shared summit camera. Milestone 7's gate calls this.</summary>
		public void SwitchToSummit(int playerIndex)
		{
			if (!m_rigs.TryGetValue(playerIndex, out PlayerCameraRig rig) || rig.OnSummit) return;
			if (m_summitCamera == null)
			{
				Debug.LogWarning("[CameraDirector] No summit camera (assign a summit anchor or camera).");
				return;
			}
			rig.SetOnSummit(true);
			if (m_summitGroup != null && rig.Pawn != null)
				m_summitGroup.AddMember(rig.Pawn.transform, m_summitTrackingWeight, 1f);
		}

		/// <summary>Blend this player's view back to their climb camera.</summary>
		public void SwitchToClimb(int playerIndex)
		{
			if (!m_rigs.TryGetValue(playerIndex, out PlayerCameraRig rig) || !rig.OnSummit) return;
			rig.SetOnSummit(false);
			if (m_summitGroup != null && rig.Pawn != null) m_summitGroup.RemoveMember(rig.Pawn.transform);
		}

		public bool IsOnSummit(int playerIndex) => m_rigs.TryGetValue(playerIndex, out PlayerCameraRig rig) && rig.OnSummit;

		/// <summary>Climb camera settings, read by each rig when it builds.</summary>
		public ClimbSettings GetClimbSettings() => new()
		{
			Radius = m_climbRadius,
			TargetOffset = m_climbTargetOffset,
			FieldOfView = m_climbFieldOfView,
			LookSpeed = m_lookSpeed,
			PitchRange = m_pitchRange,
			StartPitch = m_startPitch,
			InvertY = m_invertY,
			Collision = m_cameraCollision,
			Priority = k_climbPriority,
		};

		#endregion Public Methods

		#region Debug

		[ContextMenu("Debug/All Players → Summit")]
		private void DebugAllToSummit()
		{
			foreach (int index in new List<int>(m_rigs.Keys)) SwitchToSummit(index);
		}

		[ContextMenu("Debug/All Players → Climb")]
		private void DebugAllToClimb()
		{
			foreach (int index in new List<int>(m_rigs.Keys)) SwitchToClimb(index);
		}

		#endregion Debug

		#region Private Methods

		private void SetUpSummitCamera()
		{
			if (m_summitCamera == null && m_summitAnchor == null)
			{
				Debug.LogWarning("[CameraDirector] No summit anchor or camera assigned; summit view disabled.");
				return;
			}

			var groupObject = new GameObject("SummitTargetGroup");
			groupObject.transform.SetParent(transform, false);
			m_summitGroup = groupObject.AddComponent<CinemachineTargetGroup>();
			m_summitGroup.PositionMode = CinemachineTargetGroup.PositionModes.GroupAverage;
			Transform anchor = m_summitAnchor != null ? m_summitAnchor : m_summitCamera.transform;
			m_summitGroup.AddMember(anchor, 1f, 1f);

			if (m_summitCamera == null)
			{
				var cameraObject = new GameObject("SummitCamera");
				cameraObject.transform.SetParent(transform, false);
				cameraObject.transform.position = m_summitAnchor.position + m_summitCameraOffset;
				cameraObject.transform.rotation =
					Quaternion.LookRotation(m_summitAnchor.position - cameraObject.transform.position, Vector3.up);
				m_summitCamera = cameraObject.AddComponent<CinemachineCamera>();
				m_summitCamera.Lens.FieldOfView = m_summitFieldOfView;
				var composer = cameraObject.AddComponent<CinemachineRotationComposer>();
				composer.Damping = m_summitDamping;
				composer.Composition = ScreenComposerSettings.Default;
			}

			// No position component: the summit camera never moves, it only re-aims gently.
			if (m_summitCamera.Target.TrackingTarget == null)
				m_summitCamera.Target.TrackingTarget = m_summitGroup.transform;
			m_summitCamera.Priority = k_summitPriority;
			m_summitCamera.OutputChannel = m_allPlayerChannels;
		}

		/// <summary>Exactly one active AudioListener: the scene camera's, else the lowest-index player rig's.</summary>
		private void EnsureAudioListener()
		{
			PlayerCameraRig owner = null;
			foreach (PlayerCameraRig rig in m_rigs.Values)
				if (rig != null && (owner == null || rig.PlayerIndex < owner.PlayerIndex)) owner = rig;

			foreach (PlayerCameraRig rig in m_rigs.Values)
			{
				if (rig == null) continue;
				var listener = rig.GetComponent<AudioListener>();
				bool wants = rig == owner && (m_sceneCamera == null || !m_sceneCamera.gameObject.activeSelf);
				if (wants && listener == null) rig.gameObject.AddComponent<AudioListener>();
				else if (!wants && listener != null) Destroy(listener);
			}
		}

		private static OutputChannels ChannelFor(int playerIndex) => (OutputChannels)(2 << playerIndex);

		private static int PlayerLayerMask()
		{
			int mask = 0;
			int testLayer = LayerMask.NameToLayer("TestPlayer");
			if (testLayer >= 0) mask |= 1 << testLayer;
			for (int i = 0; i < k_maxPlayers; i++)
			{
				int layer = LayerMask.NameToLayer($"Player {i}");
				if (layer >= 0) mask |= 1 << layer;
			}
			return mask;
		}

		#endregion Private Methods

		public struct ClimbSettings
		{
			public float Radius;
			public Vector3 TargetOffset;
			public float FieldOfView;
			public Vector2 LookSpeed;
			public Vector2 PitchRange;
			public float StartPitch;
			public bool InvertY;
			public LayerMask Collision;
			public int Priority;
		}
	}
}

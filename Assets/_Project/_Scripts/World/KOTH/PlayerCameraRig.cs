using Smash.Player;
using Smash.Player.Input;
using Unity.Cinemachine;
using UnityEngine;

namespace Smash.World.KOTH
{
	/// <summary>
	/// One local player's view: a Unity Camera + CinemachineBrain listening only to this player's Cinemachine
	/// channel, and a 3rd-person orbit climb camera on that channel. The right stick (Look) orbits the climb
	/// camera, and does nothing while on the summit. Built by <see cref="CameraDirector"/>.
	/// Viewports are full-screen for now; Milestone 10's ViewportManager owns split-screen rects.
	/// </summary>
	public class PlayerCameraRig : MonoBehaviour
	{
		private CinemachineCamera m_climbCamera;
		private CinemachineOrbitalFollow m_orbit;
		private PlayerInputActionsController m_input;
		private CameraDirector.ClimbSettings m_settings;
		private Vector2 m_look;

		public int PlayerIndex { get; private set; }
		public CharacterPawn Pawn { get; private set; }
		public Camera OutputCamera { get; private set; }
		public bool OnSummit { get; private set; }

		public void Build(CameraDirector director, int playerIndex, OutputChannels channel, CharacterPawn pawn,
			PlayerInputActionsController input, Camera template)
		{
			PlayerIndex = playerIndex;
			Pawn = pawn;
			m_settings = director.GetClimbSettings();

			BuildOutputCamera(director, channel, template);
			BuildClimbCamera(channel);

			// Movement reads relative to what this player actually sees, including mid-blend.
			pawn.SetCameraRelativeTo(OutputCamera.transform);

			m_input = input;
			if (m_input != null) m_input.Look += OnLook;
		}

		public void SetOnSummit(bool onSummit)
		{
			OnSummit = onSummit;
			m_look = Vector2.zero;
			// Disabling the climb camera leaves the shared summit camera as this brain's best candidate,
			// so the brain blends to it with the director's blend; re-enabling blends back.
			m_climbCamera.gameObject.SetActive(!onSummit);
		}

		#region Unity Methods

		private void LateUpdate()
		{
			if (OnSummit || m_orbit == null || m_look == Vector2.zero) return;

			float dt = Time.deltaTime;
			float pitchSign = m_settings.InvertY ? 1f : -1f;
			m_orbit.HorizontalAxis.Value =
				m_orbit.HorizontalAxis.ClampValue(m_orbit.HorizontalAxis.Value + m_look.x * m_settings.LookSpeed.x * dt);
			m_orbit.VerticalAxis.Value =
				m_orbit.VerticalAxis.ClampValue(m_orbit.VerticalAxis.Value + pitchSign * m_look.y * m_settings.LookSpeed.y * dt);
		}

		private void OnDestroy()
		{
			if (m_input != null) m_input.Look -= OnLook;
			if (m_climbCamera != null) Destroy(m_climbCamera.gameObject);
		}

		#endregion Unity Methods

		#region Private Methods

		private void OnLook(Vector2 value) => m_look = value;

		private void BuildOutputCamera(CameraDirector director, OutputChannels channel, Camera template)
		{
			OutputCamera = gameObject.AddComponent<Camera>();
			if (template != null)
			{
				OutputCamera.CopyFrom(template);
				OutputCamera.depth = template.depth + 1 + PlayerIndex;
			}
			OutputCamera.rect = new Rect(0f, 0f, 1f, 1f);

			var brain = gameObject.AddComponent<CinemachineBrain>();
			brain.ChannelMask = channel;
			brain.DefaultBlend = director.Blend;
		}

		private void BuildClimbCamera(OutputChannels channel)
		{
			var cameraObject = new GameObject($"ClimbCamera (P{PlayerIndex})");
			cameraObject.transform.SetParent(transform.parent, false);

			m_climbCamera = cameraObject.AddComponent<CinemachineCamera>();
			m_climbCamera.OutputChannel = channel;
			m_climbCamera.Priority = m_settings.Priority;
			m_climbCamera.Lens.FieldOfView = m_settings.FieldOfView;
			m_climbCamera.Target.TrackingTarget = Pawn.transform;

			m_orbit = cameraObject.AddComponent<CinemachineOrbitalFollow>();
			m_orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
			m_orbit.Radius = m_settings.Radius;
			m_orbit.TargetOffset = m_settings.TargetOffset;
			m_orbit.VerticalAxis.Range = m_settings.PitchRange;
			m_orbit.VerticalAxis.Value = m_settings.StartPitch;
			// Start behind the pawn. Its facing axis is local +X, so look along transform.right.
			m_orbit.HorizontalAxis.Value =
				Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(Pawn.transform.right, Vector3.up), Vector3.up);

			var composer = cameraObject.AddComponent<CinemachineRotationComposer>();
			composer.TargetOffset = m_settings.TargetOffset;
			composer.Damping = new Vector2(0.2f, 0.2f);
			composer.Composition = ScreenComposerSettings.Default;

			// Keeps the camera out of the hill: pulls it forward when geometry is between it and the pawn.
			var deoccluder = cameraObject.AddComponent<CinemachineDeoccluder>();
			deoccluder.CollideAgainst = m_settings.Collision;
			deoccluder.IgnoreTag = string.Empty;
			deoccluder.TransparentLayers = 0;
			deoccluder.MinimumDistanceFromTarget = 0.3f;
			deoccluder.AvoidObstacles = new CinemachineDeoccluder.ObstacleAvoidance
			{
				Enabled = true,
				DistanceLimit = 0f,
				MinimumOcclusionTime = 0f,
				CameraRadius = 0.4f,
				Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward,
				MaximumEffort = 4,
				SmoothingTime = 0f,
				Damping = 0.4f,
				DampingWhenOccluded = 0.2f,
			};
		}

		#endregion Private Methods
	}
}

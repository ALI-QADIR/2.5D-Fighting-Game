using System.Collections.Generic;
using System.Linq;
using Smash.Player;
using Smash.System;
using UnityEngine;

namespace Smash.World.KOTH
{
	/// <summary>
	/// Scene-scoped owner of the KOTH pawns. Spawns a <see cref="CharacterPawn"/> at a <see cref="SpawnPoint"/>
	/// when a player joins (or is already joined when the scene loads), removes it when the player's device is
	/// lost or the player is removed, and respawns it when the device is regained.
	/// Lives in the scene rather than in the persistent <see cref="PlayerControllerManager"/> so menus and the
	/// Test scene (which spawn their own pawns) are unaffected.
	/// </summary>
	public class KothPlayerSpawner : MonoBehaviour
	{
		[SerializeField] private CharacterPawn m_pawnPrefab;
		[SerializeField, Min(1)] private int m_maxPlayers = 4;
		[Tooltip("Optional. Found in the scene if left empty; without one, pawns get no player cameras.")]
		[SerializeField] private CameraDirector m_cameraDirector;

		private readonly Dictionary<int, BasePawn> m_pawns = new();
		private SpawnPointProvider m_spawnPoints;

		public IReadOnlyDictionary<int, BasePawn> Pawns => m_pawns;

		public bool TryGetPawn(int playerIndex, out BasePawn pawn) => m_pawns.TryGetValue(playerIndex, out pawn);

		#region Unity Methods

		private void Start()
		{
			m_spawnPoints = new SpawnPointProvider();
			if (m_cameraDirector == null) m_cameraDirector = FindFirstObjectByType<CameraDirector>();

			var controllers = PlayerControllerManager.Instance;
			controllers.OnPlayerJoined += SpawnPawn;
			controllers.OnPlayerRegained += SpawnPawn;
			controllers.OnPlayerLeft += DespawnPawn;
			controllers.OnPlayerRemoved += RemovePlayer;

			// Players who joined in an earlier scene (e.g. character select) get a pawn immediately.
			// EnablePlayerJoining runs first so anyone it trims past m_maxPlayers is never spawned.
			PlayerDevicesManager.Instance.EnablePlayerJoining(m_maxPlayers);
			foreach (int index in controllers.JoinedPlayerIndices.ToList())
				SpawnPawn(index);
		}

		private void OnDisable()
		{
			if (!PlayerControllerManager.HasInstance) return;

			var controllers = PlayerControllerManager.Instance;
			controllers.OnPlayerJoined -= SpawnPawn;
			controllers.OnPlayerRegained -= SpawnPawn;
			controllers.OnPlayerLeft -= DespawnPawn;
			controllers.OnPlayerRemoved -= RemovePlayer;
		}

		#endregion Unity Methods

		#region Private Methods

		private void SpawnPawn(int playerIndex)
		{
			if (m_pawns.ContainsKey(playerIndex)) return;
			if (!m_spawnPoints.TryGetSpawnPose(playerIndex, out Pose pose)) return;

			CharacterPawn pawn = Instantiate(m_pawnPrefab, pose.position, pose.rotation);
			pawn.name = $"{m_pawnPrefab.name} (P{playerIndex})";
			pawn.SetIndex(playerIndex); // must precede Initialise — BasePawn.OnCommand filters on it
			pawn.Initialise();
			m_pawns.Add(playerIndex, pawn);

			var controllers = PlayerControllerManager.Instance;
			controllers.EnableControllerPlayerInputWithPlayerIndex(playerIndex);
			if (m_cameraDirector != null)
			{
				controllers.TryGetController(playerIndex, out PlayerController controller);
				m_cameraDirector.AddPlayer(playerIndex, pawn, controller != null ? controller.InputActions : null);
			}
		}

		/// <summary>Device lost: pawn goes away, but the spawn point stays reserved for when the device returns.</summary>
		private void DespawnPawn(int playerIndex)
		{
			if (!m_pawns.Remove(playerIndex, out BasePawn pawn)) return;
			if (m_cameraDirector != null) m_cameraDirector.RemovePlayer(playerIndex);
			if (pawn != null) Destroy(pawn.gameObject);
		}

		/// <summary>Player removed entirely: pawn goes away and the spawn point is freed.</summary>
		private void RemovePlayer(int playerIndex)
		{
			DespawnPawn(playerIndex);
			m_spawnPoints.Release(playerIndex);
		}

		#endregion Private Methods
	}
}

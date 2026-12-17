using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Smash.World.KOTH
{
	/// <summary>
	/// Hands out the scene's <see cref="SpawnPoint"/>s to player indices. One point per player; a point is
	/// held until <see cref="Release"/> so a rejoining/respawning player gets the same point back.
	/// Scenes without any spawn points fall back to the origin, so non-KOTH scenes keep working.
	/// </summary>
	public class SpawnPointProvider
	{
		private readonly List<SpawnPoint> m_points;
		private readonly Dictionary<int, SpawnPoint> m_assigned = new();

		public SpawnPointProvider()
		{
			// Sorted by name so Spawn_01 is always player 0's first choice, independent of hierarchy order.
			m_points = Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None)
				.OrderBy(p => p.name)
				.ToList();
		}

		public bool HasSpawnPoints => m_points.Count > 0;

		/// <summary>Returns the pose for <paramref name="playerIndex"/>, reserving a free point if it has none yet.</summary>
		public bool TryGetSpawnPose(int playerIndex, out Pose pose)
		{
			if (!HasSpawnPoints)
			{
				pose = Pose.identity;
				return true;
			}

			if (!m_assigned.TryGetValue(playerIndex, out SpawnPoint point))
			{
				point = m_points.FirstOrDefault(p => !m_assigned.ContainsValue(p));
				if (point == null)
				{
					Debug.LogError($"[SpawnPointProvider] No free spawn point for player {playerIndex} " +
					               $"({m_points.Count} points, all assigned).");
					pose = Pose.identity;
					return false;
				}
				m_assigned.Add(playerIndex, point);
			}

			pose = new Pose(point.transform.position, point.transform.rotation);
			return true;
		}

		public void Release(int playerIndex) => m_assigned.Remove(playerIndex);
	}
}

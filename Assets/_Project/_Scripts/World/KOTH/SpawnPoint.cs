using UnityEngine;

namespace Smash.World.KOTH
{
	/// <summary>
	/// Empty marker component tagging a transform as a valid player spawn location.
	/// Consumed by Pass 1's spawn-point provider — this component only marks the point.
	/// </summary>
	public class SpawnPoint : MonoBehaviour
	{
		private const float k_gizmoRadius = 0.5f;

		private void OnDrawGizmos()
		{
			Gizmos.color = Color.cyan;
			Gizmos.DrawWireSphere(transform.position, k_gizmoRadius);
			Gizmos.DrawLine(transform.position, transform.position + transform.forward);
		}
	}
}

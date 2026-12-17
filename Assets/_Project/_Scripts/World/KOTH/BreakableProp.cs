using Smash.Player.AbilityStrategies;
using UnityEngine;

namespace Smash.World.KOTH
{
	/// <summary>
	/// First non-pawn <see cref="IEffectReceiver"/>: proof that combat effects reach world objects. A debug prop that
	/// logs each hit, takes impulse from knock back / toss up, and breaks (is destroyed) when its health runs out.
	/// Milestone 9's throwables build on this. Put it on the same GameObject as the collider the attack hits.
	/// </summary>
	[RequireComponent(typeof(Rigidbody))]
	public class BreakableProp : MonoBehaviour, IEffectReceiver
	{
		[SerializeField] private float m_health = 30f;
		[Tooltip("Scales knock back / toss up magnitudes into impulses for this prop's mass.")]
		[SerializeField] private float m_impulseScale = 0.5f;
		[SerializeField] private bool m_logHits = true;

		private Rigidbody m_rb;

		public float Health => m_health;

		private void Awake()
		{
			m_rb = GetComponent<Rigidbody>();
		}

		public void ReceiveDamage(float amount, in EffectHit hit)
		{
			m_health -= amount;
			Log($"damage {amount:F1} → health {m_health:F1}", hit);
			if (m_health > 0f) return;

			Log("broke", hit);
			Destroy(gameObject);
		}

		public void ReceiveKnockBack(in EffectHit hit)
		{
			m_rb.AddForce(hit.Direction * (hit.Magnitude * m_impulseScale), ForceMode.Impulse);
			Log($"knock back {hit.Magnitude:F1} along {hit.Direction:F2}", hit);
		}

		public void ReceiveTossUp(in EffectHit hit)
		{
			m_rb.AddForce(Vector3.up * (hit.Magnitude * m_impulseScale), ForceMode.Impulse);
			Log($"toss up {hit.Magnitude:F1}", hit);
		}

		public void ReceiveStun(float duration, in EffectHit hit)
		{
			Log($"stun {duration:F2}s (props ignore stun)", hit);
		}

		private void Log(string message, in EffectHit hit)
		{
			if (!m_logHits) return;
			string source = hit.Source != null ? hit.Source.name : "?";
			Debug.Log($"[BreakableProp] {name} hit by {source}: {message}", this);
		}
	}
}

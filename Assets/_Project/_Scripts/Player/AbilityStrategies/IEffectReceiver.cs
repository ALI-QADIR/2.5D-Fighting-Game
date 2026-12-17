using UnityEngine;

namespace Smash.Player.AbilityStrategies
{
	/// <summary>One effect's hit on one receiver.</summary>
	public readonly struct EffectHit
	{
		/// <summary>Normalized ground-plane direction, attacker → target (attacker's facing if they overlap).</summary>
		public readonly Vector3 Direction;
		/// <summary>Effect strength after charge scaling (force, impulse, ...).</summary>
		public readonly float Magnitude;
		/// <summary>Charge multiplier, 0.5 (tap) .. 1 (full charge). Pawns use it to speed up hurt animations.</summary>
		public readonly float Charge;
		public readonly float HeldDuration;
		/// <summary>The attacker's collider (null for self-effects).</summary>
		public readonly Collider Source;

		public EffectHit(Vector3 direction, float magnitude, float charge, float heldDuration, Collider source)
		{
			Direction = direction;
			Magnitude = magnitude;
			Charge = charge;
			HeldDuration = heldDuration;
			Source = source;
		}
	}

	/// <summary>
	/// Anything an <see cref="AbilityEffect"/> can act on: pawns, props, hazards, NPCs. Effects look this up on the hit
	/// collider's GameObject; colliders without one but with a Rigidbody still get a plain physics push.
	/// </summary>
	public interface IEffectReceiver
	{
		void ReceiveDamage(float amount, in EffectHit hit);
		void ReceiveKnockBack(in EffectHit hit);
		void ReceiveTossUp(in EffectHit hit);
		void ReceiveStun(float duration, in EffectHit hit);
	}
}

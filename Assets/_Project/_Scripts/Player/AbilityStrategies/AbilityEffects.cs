using System;
using UnityEngine;

namespace Smash.Player.AbilityStrategies
{
	[Serializable]
	public abstract class AbilityEffect
	{
		/// <summary>Hold time (seconds) that counts as a full charge for every effect.</summary>
		protected const float k_fullChargeSeconds = 3f;

		public int Priority { get; protected set; }
		[field: SerializeField, InspectorReadOnly] public bool IsSelfEffect { get; protected set; }
		public float HeldDuration { protected get; set; }
		protected float _modifier;

		/// <summary>0 (tap) .. 1 (held for <see cref="k_fullChargeSeconds"/> or longer).</summary>
		protected float ChargeRatio => Mathf.Clamp01(HeldDuration / k_fullChargeSeconds);

		public abstract void Execute(Collider collider, Collider effectOwner);
		protected virtual void ModifyEffect(){}

		/// <summary>
		/// Ground-plane direction from the attacker to the target. If they overlap (no usable direction), falls back
		/// to the attacker's facing, which is its local +X (transform.right).
		/// </summary>
		protected static Vector3 GroundPlaneDirection(Vector3 targetPos, Collider effectOwner, Vector3 up)
		{
			if (effectOwner == null) return Vector3.zero;
			Vector3 direction = Vector3.ProjectOnPlane(targetPos - effectOwner.transform.position, up);
			if (direction.sqrMagnitude < 1e-4f)
				direction = Vector3.ProjectOnPlane(effectOwner.transform.right, up);
			return direction.normalized;
		}

		protected EffectHit MakeHit(Collider target, Collider effectOwner, float magnitude) =>
			new(GroundPlaneDirection(target.transform.position, effectOwner, Vector3.up), magnitude, _modifier,
				HeldDuration, effectOwner);
	}


	[Serializable]
	public class DamageEffect : AbilityEffect
	{
		[SerializeField] private int m_maxDamage = 10;
		[SerializeField] private AnimationCurve m_damageCurve;

		public DamageEffect()
		{
			Priority = 0;
		}
		public override void Execute(Collider collider, Collider effectOwner)
		{
			ModifyEffect();
			if (collider.TryGetComponent(out IEffectReceiver receiver))
			{
				float amount = m_maxDamage * _modifier;
				receiver.ReceiveDamage(amount, MakeHit(collider, effectOwner, amount));
			}
		}

		protected override void ModifyEffect()
		{
			_modifier = m_damageCurve.Evaluate(ChargeRatio);
		}
	}

	/// <summary>Self-effect: the attacker's own jump. Pawn-only by nature, so it stays on CharacterPawn.</summary>
	[Serializable]
	public class JumpEffect : AbilityEffect
	{
		[SerializeField] private float m_maxJumpForce;

		public JumpEffect()
		{
			IsSelfEffect = true;
			Priority = 0;
		}

		public override void Execute(Collider collider, Collider effectOwner)
		{
			ModifyEffect();
			if (collider.TryGetComponent<CharacterPawn>(out var pawn))
			{
				pawn.HandleJumpAbility(m_maxJumpForce * _modifier);
			}
		}

		protected override void ModifyEffect()
		{
			_modifier = Mathf.Lerp(0.5f, 1, ChargeRatio);
		}
	}

	[Serializable]
	public class KnockBackEffect : AbilityEffect
	{
		[SerializeField] private float m_force;

		public KnockBackEffect()
		{
			Priority = 9; // lower priority than toss up for animation to work
		}

		public override void Execute(Collider collider, Collider effectOwner)
		{
			ModifyEffect();
			EffectHit hit = MakeHit(collider, effectOwner, m_force * _modifier);
			if (collider.TryGetComponent(out IEffectReceiver receiver))
			{
				receiver.ReceiveKnockBack(hit);
			}
			else if (collider.TryGetComponent<Rigidbody>(out var rb))
			{
				rb.AddForce(hit.Direction * m_force, ForceMode.Impulse);
			}
		}

		protected override void ModifyEffect()
		{
			_modifier = Mathf.Lerp(0.5f, 1, ChargeRatio);
		}
	}

	[Serializable]
	public class TossUpEffect : AbilityEffect
	{
		[SerializeField] private float m_force;

		public TossUpEffect()
		{
			Priority = 11; // higher priority than knock back for animation to work
		}

		public override void Execute(Collider collider, Collider effectOwner)
		{
			ModifyEffect();
			// Toss height is not charge-scaled (unchanged from before); the charge only speeds the hurt animation.
			EffectHit hit = MakeHit(collider, effectOwner, m_force);
			if (collider.TryGetComponent(out IEffectReceiver receiver))
			{
				receiver.ReceiveTossUp(hit);
			}
			else if (collider.TryGetComponent(out Rigidbody rb))
			{
				rb.AddForce(Vector3.up * m_force, ForceMode.Impulse);
			}
		}

		protected override void ModifyEffect()
		{
			_modifier = Mathf.Lerp(0.5f, 1, ChargeRatio);
		}
	}

	[Serializable]
	public class StunEffect : AbilityEffect
	{
		[SerializeField] private float m_stunDuration;

		public StunEffect()
		{
			Priority = -1; // lower priority than damage so that stun effect doesn't get overridden. See CharacterPawn.TakeDamage()
		}

		public override void Execute(Collider collider, Collider effectOwner)
		{
			ModifyEffect();
			if (collider.TryGetComponent(out IEffectReceiver receiver))
			{
				receiver.ReceiveStun(m_stunDuration, MakeHit(collider, effectOwner, m_stunDuration));
			}
		}

		protected override void ModifyEffect()
		{
			_modifier = Mathf.Lerp(0.5f, 1, ChargeRatio);
		}
	}

	[Serializable]
	public class NoEffect : AbilityEffect
	{
		public NoEffect()
		{
			Priority = Int32.MaxValue;
		}
		public override void Execute(Collider collider, Collider effectOwner)
		{
			Debug.Log("No effect");
		}
	}
}

using Smash.Player.AbilityStrategies;
using System;
using UnityEngine;

namespace Smash.Player.Components
{
	public abstract class Scanner : MonoBehaviour
	{
		/// <summary>Max colliders one scan can report. Sized for an 8-player summit brawl plus props.</summary>
		public const int k_bufferSize = 16;

		// NonSerialized so scanner prefabs saved with the old 6-slot array can't shrink it back.
		[NonSerialized] public Collider[] results = new Collider[k_bufferSize];
		[HideInInspector] public int layerMask;
		public AbilityContext context;

		public abstract void Scan();

		public void OnScan(int hits)
		{
			if (hits >= results.Length)
				Debug.LogWarning($"[{GetType().Name}] scan filled its {results.Length}-collider buffer; extra hits were dropped.", this);
			for (int i = 0; i < hits; i++)
			{
				var result = results[i];
				if (result)
				{
					context.ApplyEffects(result);
				}
			}
		}

		public abstract void Emit();
	}
}

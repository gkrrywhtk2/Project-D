using UnityEngine;

namespace ProjectD.Combat
{
    [CreateAssetMenu(fileName = "MortarProjectileData", menuName = "Project D/Combat/Mortar Projectile Data")]
    public sealed class MortarProjectileData : ProjectileData
    {
        [Header("Flight and blast")]
        [SerializeField, Min(0.05f)] private float flightDuration = 0.7f;
        [SerializeField, Min(0f)] private float arcHeight = 2f;
        [SerializeField, Min(0f)] private float blastRadius = 1.8f;
        [Header("Impact effect")]
        [SerializeField] private GameObject impactEffect;
        [Tooltip("Visual radius of the impact effect prefab at its original scale, in world units. " +
                 "The effect is scaled automatically to match Blast Radius.")]
        [SerializeField, Min(0.01f)] private float impactEffectReferenceRadius = 1f;
        [SerializeField, Min(0)] private int initialEffectPoolSize = 4;
        [SerializeField, Min(1)] private int maxRetainedEffects = 16;

        public float FlightDuration => Mathf.Max(0.05f, flightDuration);
        public float ArcHeight => Mathf.Max(0f, arcHeight);
        public float BlastRadius => Mathf.Max(0f, blastRadius);
        public GameObject ImpactEffect => impactEffect;
        public float ImpactEffectScaleForRadius(float radius) =>
            Mathf.Max(0f, radius) / Mathf.Max(0.01f, impactEffectReferenceRadius);
        public int InitialEffectPoolSize => Mathf.Min(Mathf.Max(0, initialEffectPoolSize), MaxRetainedEffects);
        public int MaxRetainedEffects => Mathf.Max(1, maxRetainedEffects);
    }
}

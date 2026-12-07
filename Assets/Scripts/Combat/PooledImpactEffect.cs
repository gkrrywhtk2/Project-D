using UnityEngine;

namespace ProjectD.Combat
{
    public sealed class PooledImpactEffect : MonoBehaviour
    {
        private ProjectilePool pool;
        private MortarProjectileData data;
        private ParticleSystem[] systems;
        private bool playing;

        private void Awake()
        {
            systems = GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem system in systems)
            {
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                if (renderer != null)
                    renderer.sortingOrder += 10;
            }
        }

        internal void Play(ProjectilePool owner, MortarProjectileData effectData, Vector3 position, float blastRadius)
        {
            pool = owner;
            data = effectData;
            transform.SetPositionAndRotation(position, effectData.ImpactEffect.transform.rotation);
            transform.localScale = effectData.ImpactEffect.transform.localScale *
                effectData.ImpactEffectScaleForRadius(blastRadius);
            gameObject.SetActive(true);
            foreach (ParticleSystem system in systems)
            {
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.loop = false;
                main.stopAction = ParticleSystemStopAction.None;
            }
            foreach (ParticleSystem system in systems)
                system.Play(false);
            playing = true;
        }

        private void Update()
        {
            if (!playing)
                return;
            foreach (ParticleSystem system in systems)
                if (system.IsAlive(false))
                    return;
            ReturnToPool();
        }

        private void ReturnToPool()
        {
            if (!playing)
                return;
            playing = false;
            ProjectilePool previousPool = pool;
            MortarProjectileData previousData = data;
            pool = null;
            data = null;
            if (previousPool != null)
                previousPool.ReturnImpact(this, previousData);
            else if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void OnDisable() => ReturnToPool();
    }
}

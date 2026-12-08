using ProjectD.Combat;
using UnityEngine;

namespace ProjectD.Monsters
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class MonsterHitbox : MonoBehaviour
    {
        private MonsterUnit owner;
        private BoxCollider2D hitbox;

        public MonsterUnit Owner => owner != null ? owner : owner = GetComponentInParent<MonsterUnit>();
        public BoxCollider2D Collider => hitbox != null ? hitbox : hitbox = GetComponent<BoxCollider2D>();
        public bool IsDamageable => Owner != null && Owner.IsAlive;

        public void TakeDamage(float amount)
        {
            if (IsDamageable)
                Owner.TakeDamage(amount);
        }

        public DamageResult TakeAttack(AttackSnapshot attack) =>
            IsDamageable ? Owner.TakeAttack(attack) : default;
    }
}

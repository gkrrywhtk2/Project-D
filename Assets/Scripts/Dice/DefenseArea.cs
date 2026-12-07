using ProjectD.Monsters;
using UnityEngine;

namespace ProjectD.DicePlacement
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class DefenseArea : MonoBehaviour
    {
        [SerializeField] private DiceUnit diceUnit;

        public DiceUnit DiceUnit => diceUnit != null ? diceUnit : GetComponentInParent<DiceUnit>();
        public bool CanBlock => isActiveAndEnabled && DiceUnit != null &&
                                (DiceUnit.IsAlive || DiceUnit.IsDying);

        private void OnEnable() => MonsterUnit.InvalidateDefenseSync();
        private void OnDisable() => MonsterUnit.InvalidateDefenseSync();
    }
}

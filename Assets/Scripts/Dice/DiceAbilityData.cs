using ProjectD.Monsters;
using UnityEngine;

namespace ProjectD.DicePlacement
{
    /// <summary>Shared authoring data. Mutable ability state belongs to the runtime instance.</summary>
    public abstract class DiceAbilityData : ScriptableObject
    {
        public abstract DiceAbility CreateRuntime(DiceUnit owner);
    }

    public abstract class DiceAbility
    {
        protected DiceUnit Owner { get; }
        protected DiceAbility(DiceUnit owner) => Owner = owner;

        public virtual bool RequiresTarget => true;
        public abstract bool CanActivate { get; }
        public virtual void Prewarm() { }
        public virtual void OnEnable() { }
        public virtual void OnDisable() { }
        public virtual void Dispose() { }
        public abstract bool TryActivate(MonsterUnit target);
    }
}

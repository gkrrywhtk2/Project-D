using System.Collections.Generic;
using ProjectD.Monsters;
using UnityEngine;

namespace ProjectD.DicePlacement
{
    public static class DiceTargeting
    {
        public static MonsterUnit SelectTarget(Vector2 origin, float range, DiceTargetPriority priority,
            IReadOnlyList<MonsterUnit> monsters)
        {
            if (monsters == null || range <= 0f)
                return null;

            MonsterUnit best = null;
            float bestScore = float.NegativeInfinity;
            float bestDistance = float.PositiveInfinity;
            float rangeSquared = range * range;

            // IReadOnlyList's enumerator can allocate when it wraps a List on every search.
            for (int index = 0; index < monsters.Count; index++)
            {
                MonsterUnit monster = monsters[index];
                if (monster == null || !monster.IsAlive || !monster.isActiveAndEnabled)
                    continue;

                Vector2 position = monster.transform.position;
                float distance = (position - origin).sqrMagnitude;
                if (distance > rangeSquared)
                    continue;

                float score;
                switch (priority)
                {
                    case DiceTargetPriority.Last:
                        score = position.x;
                        break;
                    case DiceTargetPriority.Strongest:
                        score = monster.CurrentHealth;
                        break;
                    case DiceTargetPriority.Weakest:
                        score = -monster.CurrentHealth;
                        break;
                    case DiceTargetPriority.Closest:
                        score = -distance;
                        break;
                    default:
                        score = -position.x;
                        break;
                }

                if (best == null || score > bestScore ||
                    (score == bestScore && distance < bestDistance))
                {
                    best = monster;
                    bestScore = score;
                    bestDistance = distance;
                }
            }

            return best;
        }
    }
}

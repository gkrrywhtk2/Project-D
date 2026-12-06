using System;
using ProjectD.Combat;
using UnityEngine;

namespace ProjectD.DicePlacement
{
    public enum DiceTargetPriority
    {
        First,
        Last,
        Strongest,
        Weakest,
        Closest
    }

    [Serializable]
    public struct DiceFaceData
    {
        [Range(1, 6)] public int pips;
        public Sprite sprite;
        [Min(0f)] public float damage;
        [Min(0.01f)] public float cooldown;
    }

    [CreateAssetMenu(fileName = "DiceData", menuName = "Project D/Dice Data")]
    public sealed class DiceData : ScriptableObject
    {
        [SerializeField] private string diceName = "Normal Dice";
        [SerializeField] private string grade = "Normal";
        [SerializeField] private DiceTargetPriority targetPriority = DiceTargetPriority.First;
        [SerializeField, Min(0f)] private float attackRange = 7.5f;
        [SerializeField, Min(1f)] private float maxHealth = 3f;
        [SerializeField] private DiceFaceData[] faces = new DiceFaceData[6];
        [SerializeField] private ProjectileData projectile;
        [SerializeField] private AudioClip attackSound;
        [SerializeField, Range(0f, 1f)] private float attackSoundVolume = 0.12f;

        public string DiceName => diceName;
        public string Grade => grade;
        public DiceTargetPriority TargetPriority => targetPriority;
        public float AttackRange => Mathf.Max(0f, attackRange);
        public float MaxHealth => Mathf.Max(1f, maxHealth);
        public ProjectileData Projectile => projectile;
        public AudioClip AttackSound => attackSound;
        public float AttackSoundVolume => Mathf.Clamp01(attackSoundVolume);

        public bool HasAllFaces()
        {
            for (int pips = 1; pips <= 6; pips++)
            {
                if (!TryGetFace(pips, out _))
                    return false;
            }
            return true;
        }

        public bool TryGetFace(int pips, out DiceFaceData face)
        {
            if (pips >= 1 && pips <= 6 && faces != null)
            {
                foreach (DiceFaceData candidate in faces)
                {
                    if (candidate.pips == pips && candidate.sprite != null &&
                        candidate.damage >= 0f && candidate.cooldown > 0f)
                    {
                        face = candidate;
                        return true;
                    }
                }
            }

            face = default;
            return false;
        }
    }
}

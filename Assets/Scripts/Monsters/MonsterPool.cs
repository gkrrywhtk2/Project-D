using System.Collections.Generic;
using UnityEngine;

namespace ProjectD.Monsters
{
    /// <summary>Reuses initialized monster roots and their visual children by monster definition.</summary>
    [DisallowMultipleComponent]
    public sealed class MonsterPool : MonoBehaviour
    {
        private static MonsterPool instance;
        private readonly Dictionary<MonsterData, Stack<MonsterUnit>> available =
            new Dictionary<MonsterData, Stack<MonsterUnit>>();

        public int CreatedCount { get; private set; }
        public int ReusedCount { get; private set; }
        public int PoolMissCount { get; private set; }
        public int ActiveCount { get; private set; }
        public int PeakActiveCount { get; private set; }

        public static MonsterPool Instance
        {
            get
            {
                if (instance == null)
                    instance = new GameObject("Monster Pool").AddComponent<MonsterPool>();
                return instance;
            }
        }

        private void Awake()
        {
            if (instance == null)
                instance = this;
        }

        public void Prewarm(MonsterData data)
        {
            if (data == null || data.Prefab == null || available.ContainsKey(data))
                return;

            var stack = new Stack<MonsterUnit>(data.InitialPoolSize);
            available.Add(data, stack);
            for (int i = 0; i < data.InitialPoolSize; i++)
            {
                MonsterUnit monster = Create(data);
                if (monster == null)
                    break;
                stack.Push(monster);
            }
        }

        internal void Adopt(MonsterUnit monster)
        {
            if (monster == null || monster.BelongsToPool(this) || monster.Data == null ||
                monster.Data.Prefab == null || !monster.IsAlive)
                return;
            Prewarm(monster.Data);
            monster.AttachPool(this, false);
            ActiveCount++;
            PeakActiveCount = Mathf.Max(PeakActiveCount, ActiveCount);
        }

        public bool TryRent(MonsterData data, Vector3 position, Quaternion rotation, Vector3 scale,
            out MonsterUnit monster)
        {
            monster = null;
            if (!isActiveAndEnabled || data == null || data.Prefab == null)
                return false;

            Prewarm(data);
            Stack<MonsterUnit> stack = available[data];
            while (stack.Count > 0 && monster == null)
                monster = stack.Pop();
            if (monster == null)
            {
                PoolMissCount++;
                monster = Create(data);
                if (monster == null)
                    return false;
            }
            else
            {
                ReusedCount++;
            }

            Transform monsterTransform = monster.transform;
            // A scene-placed monster may have been returned from OnDisable, where reparenting is unsafe.
            if (monsterTransform.parent != transform)
                monsterTransform.SetParent(transform, false);
            monsterTransform.SetPositionAndRotation(position, rotation);
            monsterTransform.localScale = scale;
            MonsterUnit.InvalidateDefenseSync();
            if (!monster.PrepareForSpawn(data))
            {
                Destroy(monster.gameObject);
                monster = null;
                return false;
            }

            monster.enabled = true;
            monster.AttachPool(this, false);
            ActiveCount++;
            PeakActiveCount = Mathf.Max(PeakActiveCount, ActiveCount);
            monster.gameObject.SetActive(true);
            return true;
        }

        public void Return(MonsterUnit monster) => ReturnInternal(monster, true);

        internal void ReturnFromDisable(MonsterUnit monster) => ReturnInternal(monster, false);

        private void ReturnInternal(MonsterUnit monster, bool canReparent)
        {
            if (monster == null || !monster.BelongsToPool(this) || monster.IsInPool)
                return;

            MonsterData data = monster.Data;
            monster.AttachPool(this, true);
            ActiveCount = Mathf.Max(0, ActiveCount - 1);
            if (monster.gameObject.activeSelf)
                monster.gameObject.SetActive(false);
            if (canReparent && monster.transform.parent != transform)
                monster.transform.SetParent(transform, true);
            if (data == null || !available.TryGetValue(data, out Stack<MonsterUnit> stack) ||
                stack.Count >= data.MaxRetained)
            {
                Destroy(monster.gameObject);
                return;
            }
            stack.Push(monster);
        }

        private MonsterUnit Create(MonsterData data)
        {
            MonsterUnit monster = Instantiate(data.Prefab, transform);
            monster.gameObject.SetActive(false);
            if (!monster.Initialize(data))
            {
                Destroy(monster.gameObject);
                return null;
            }
            monster.AttachPool(this, true);
            CreatedCount++;
            return monster;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}

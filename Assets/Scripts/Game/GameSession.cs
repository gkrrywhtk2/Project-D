using System;
using ProjectD.DicePlacement;
using ProjectD.Shop;
using UnityEngine;

namespace ProjectD.Gameplay
{
    /// <summary>Owns the current match's economy and manually controlled wave state.</summary>
    [DisallowMultipleComponent]
    public sealed class GameSession : MonoBehaviour
    {
        [SerializeField] private DiceShopConfig economyConfig;
        private bool initialized;
        private float combatTime;

        public static GameSession Active { get; private set; }
        public static bool IsCombatRunning => Active == null || !Active.initialized ||
            Active.Phase == BattlePhase.Combat;
        public static bool IsPreparation => Active != null && Active.initialized &&
            Active.Phase == BattlePhase.Preparation;
        public static float CurrentCombatTime => Active != null && Active.initialized ? Active.combatTime : Time.time;

        public int Gold { get; private set; }
        public int Level { get; private set; }
        public int Experience { get; private set; }
        public int Wave { get; private set; }
        public BattlePhase Phase { get; private set; }
        public float GlobalCriticalChanceBonusPercentPoints { get; private set; }
        public float GlobalCriticalDamageBonusPercentPoints { get; private set; }

        public event Action EconomyChanged;
        public event Action<BattlePhase> PhaseChanged;
        public event Action<int> WaveCompleted;

        private void Awake()
        {
            if (Active != null && Active != this)
            {
                Debug.LogError("Only one active game session is supported per scene.", this);
                enabled = false;
                return;
            }
            Active = this;
            if (economyConfig != null)
                Initialize(economyConfig);
        }

        public bool Initialize(DiceShopConfig config)
        {
            if (config == null)
                return false;
            if (initialized)
                return economyConfig == config;

            economyConfig = config;
            Gold = config.StartingGold;
            Level = 1;
            Experience = 0;
            Wave = 1;
            Phase = BattlePhase.Preparation;
            combatTime = 0f;
            initialized = true;
            return true;
        }

        private void Update()
        {
            if (initialized && Phase == BattlePhase.Combat)
                combatTime += Time.deltaTime;
        }

        public bool TrySpendGold(int amount)
        {
            if (!initialized || amount < 0 || Gold < amount)
                return false;
            Gold -= amount;
            EconomyChanged?.Invoke();
            return true;
        }

        /// <summary>Sets the match-wide total critical bonuses for current and future dice.</summary>
        public bool SetGlobalCriticalBonuses(float chanceBonusPercentPoints, float damageBonusPercentPoints)
        {
            if (!initialized || float.IsNaN(chanceBonusPercentPoints) || float.IsInfinity(chanceBonusPercentPoints) ||
                float.IsNaN(damageBonusPercentPoints) || float.IsInfinity(damageBonusPercentPoints))
                return false;
            GlobalCriticalChanceBonusPercentPoints = chanceBonusPercentPoints;
            GlobalCriticalDamageBonusPercentPoints = damageBonusPercentPoints;
            var dice = DiceUnit.ActiveDice;
            for (int i = 0; i < dice.Count; i++)
                if (dice[i] != null)
                    dice[i].RefreshCriticalStats();
            return true;
        }

        public void AddGold(int amount)
        {
            if (!initialized || amount <= 0)
                return;
            Gold = (int)Math.Min(int.MaxValue, (long)Gold + amount);
            EconomyChanged?.Invoke();
        }

        public bool TryBuyExperience()
        {
            if (!initialized || Level >= economyConfig.MaxLevel || Gold < economyConfig.XpCost)
                return false;
            Gold -= economyConfig.XpCost;
            Experience = (int)Math.Min(int.MaxValue, (long)Experience + economyConfig.XpPerPurchase);
            while (Level < economyConfig.MaxLevel && Experience >= economyConfig.RequiredXp(Level))
            {
                Experience -= economyConfig.RequiredXp(Level);
                Level++;
            }
            EconomyChanged?.Invoke();
            return true;
        }

        public bool StartWave()
        {
            if (!initialized || Phase != BattlePhase.Preparation)
                return false;
            Phase = BattlePhase.Combat;
            PhaseChanged?.Invoke(Phase);
            return true;
        }

        public bool CompleteWave()
        {
            if (!initialized || Phase != BattlePhase.Combat)
                return false;
            int completedWave = Wave;
            if (Wave < int.MaxValue)
                Wave++;
            Phase = BattlePhase.Preparation;
            var dice = DiceUnit.ActiveDice;
            for (int i = 0; i < dice.Count; i++)
                if (dice[i] != null)
                    dice[i].RecoverFullHealth();
            PhaseChanged?.Invoke(Phase);
            WaveCompleted?.Invoke(completedWave);
            return true;
        }

        private void OnDestroy()
        {
            if (Active == this)
                Active = null;
        }
    }
}

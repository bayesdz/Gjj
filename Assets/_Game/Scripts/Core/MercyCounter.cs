using System;
using System.Collections.Generic;
using UnityEngine;

namespace FalseParadise
{
    public enum Ending
    {
        A_Home,       // высокое милосердие: спасён, вернулся домой, печать цела
        B_Prisoner,   // среднее: спасён, но ранен и заперт в этом мире, печать сломана
        C_HerBlade    // низкое: порабощён богиней, печать сломана
    }

    /// <summary>
    /// Скрытый счётчик милосердия (docs/STORY.md, раздел 6).
    /// Каждое действие засчитывается один раз (по id), поэтому нафармить нельзя.
    ///
    /// Под 5 обычных врагов, 4 предмета и 1 диалог через Око: максимум 5×2 + 4 + 1 + 3 = 18.
    ///   А: огр-вождь пощажён и не меньше 13 очков.
    ///   Б: не меньше 8 очков.
    ///   В: меньше 8.
    /// </summary>
    public static class MercyCounter
    {
        public const string OgreChiefId = "ogre_chief";

        public const int PointsSpare = 2;
        public const int PointsItem = 1;
        public const int PointsNpcTalk = 1;
        public const int PointsOgreChief = 3;

        /// <summary>Пороги концовок. Подстраиваем на плейтесте.</summary>
        public static int ThresholdHome = 13;
        public static int ThresholdPrisoner = 8;

        /// <summary>Печать мира цела только в концовке А.</summary>
        public static bool SealIntact => GetEnding() == Ending.A_Home;

        public static int Score { get; private set; }
        public static bool OgreChiefSpared { get; private set; }
        public static int SparedCount { get; private set; }
        public static int KilledCount { get; private set; }

        public static event Action<int> ScoreChanged;

        static readonly HashSet<string> counted = new HashSet<string>();

        public static Ending GetEnding()
        {
            if (OgreChiefSpared && Score >= ThresholdHome) return Ending.A_Home;
            if (Score >= ThresholdPrisoner) return Ending.B_Prisoner;
            return Ending.C_HerBlade;
        }

        public static void Reset()
        {
            counted.Clear();
            Score = 0;
            OgreChiefSpared = false;
            SparedCount = 0;
            KilledCount = 0;
            ScoreChanged?.Invoke(Score);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ScoreChanged = null;
        }

        // Выполняется после GameEvents.ResetStatics, поэтому подписка не дублируется.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Reset();
            GameEvents.EnemySpared += OnEnemySpared;
            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.ItemInspected += OnItemInspected;
            GameEvents.NpcTalked += OnNpcTalked;
        }

        static void OnEnemySpared(string enemyId)
        {
            if (!counted.Contains("spare:" + enemyId)) SparedCount++;
            if (enemyId == OgreChiefId)
            {
                OgreChiefSpared = true;
                Add("spare:" + enemyId, PointsOgreChief);
            }
            else
            {
                Add("spare:" + enemyId, PointsSpare);
            }
        }

        static void OnEnemyKilled(string enemyId)
        {
            KilledCount++;
        }

        static void OnItemInspected(string itemId) => Add("item:" + itemId, PointsItem);
        // Разговор с огром-вождём очков не даёт: его выбор — пощада (STORY.md, раздел 6).
        static void OnNpcTalked(string npcId)
        {
            if (npcId == OgreChiefId) return;
            Add("npc:" + npcId, PointsNpcTalk);
        }

        static void Add(string key, int points)
        {
            if (!counted.Add(key)) return;
            Score += points;
            ScoreChanged?.Invoke(Score);
        }
    }
}

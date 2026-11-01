using System.Collections.Generic;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DesertFighters.Presentation
{
    /// <summary>Holds the expedition for now. A save or a scene-persistent holder will replace the creation here.</summary>
    public sealed class ExpeditionController : MonoBehaviour
    {
        [Header("Starting characters")]
        [Tooltip("Character JSON files from Resources/Data/Characters. All of them are owned at the start; as many as the player has slots are drawn at random into the lineup, the rest go on the bench.")]
        [SerializeField] private List<TextAsset> startingCharacters = new List<TextAsset>();

        [Header("References")]
        [SerializeField] private BattleHud hud;

        private readonly System.Random random = new System.Random();

        /// <summary>Null until StartExpedition has run.</summary>
        public Expedition Expedition { get; private set; }

        private void OnEnable()
        {
            hud.RestartClicked += Restart;
        }

        private void OnDisable()
        {
            hud.RestartClicked -= Restart;
        }

        /// <summary>Does nothing when the expedition already exists. Returns an error message, or null.</summary>
        public string StartExpedition(int lineupCapacity)
        {
            if (Expedition != null)
            {
                return null;
            }

            var ids = new List<string>(startingCharacters.Count);

            for (var i = 0; i < startingCharacters.Count; i++)
            {
                if (startingCharacters[i] == null)
                {
                    return $"Starting characters slot {i} has no character file assigned.";
                }

                ids.Add(startingCharacters[i].name);
            }

            Expedition = Expedition.Start(ids, Draw(ids.Count, lineupCapacity));
            return null;
        }

        /// <summary>Returns true when the expedition is over.</summary>
        public bool ApplyResult(BattleResult result, IReadOnlyList<string> enemyCharacterIds)
        {
            switch (result)
            {
                case BattleResult.PlayerWins:
                    Expedition.Win(enemyCharacterIds);
                    break;
                case BattleResult.EnemyWins:
                    Expedition.Lose();
                    break;
                default:
                    Expedition.Draw();
                    break;
            }

            return Expedition.IsOver;
        }

        /// <summary>The expedition is not saved yet, so a new scene starts a new one.</summary>
        public void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Distinct random positions, as many as fit in the lineup.</summary>
        private List<int> Draw(int ownedCount, int lineupCapacity)
        {
            var pool = new List<int>(ownedCount);

            for (var i = 0; i < ownedCount; i++)
            {
                pool.Add(i);
            }

            var drawn = new List<int>();

            while (drawn.Count < lineupCapacity && pool.Count > 0)
            {
                var pick = random.Next(pool.Count);
                drawn.Add(pool[pick]);
                pool.RemoveAt(pick);
            }

            return drawn;
        }
    }
}

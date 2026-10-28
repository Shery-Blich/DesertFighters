using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using UnityEngine;

namespace DesertFighters.Presentation
{
    public sealed class Lineups
    {
        private readonly System.Random random = new System.Random();

        /// <summary>Null until Prepare has built it.</summary>
        public IReadOnlyList<string> Player { get; private set; }

        /// <summary>Null until Prepare has built it.</summary>
        public IReadOnlyList<string> Enemy { get; private set; }

        /// <summary>A lineup that is already built keeps its arranged order.</summary>
        public string Prepare(IReadOnlyList<TextAsset> playerFiles, IReadOnlyList<TextAsset> enemyFiles, CharacterRepository repository, int playerSize, int enemySize)
        {
            if (Player == null)
            {
                var error = Read("Player team", playerFiles, repository, playerSize, out var ids);

                if (error != null)
                {
                    return error;
                }

                Player = ids;
            }

            if (Enemy == null)
            {
                var error = Read("Enemy team", enemyFiles, repository, enemySize, out var ids);

                if (error != null)
                {
                    return error;
                }

                Enemy = ids;
            }

            return null;
        }

        public void MovePlayerUnit(int from, int to)
        {
            var ids = Player.ToList();
            var id = ids[from];
            ids.RemoveAt(from);
            ids.Insert(to, id);
            Player = ids;
        }

        private string Read(string teamName, IReadOnlyList<TextAsset> files, CharacterRepository repository, int rollSize, out List<string> lineup)
        {
            lineup = null;

            if (files.Count == 0)
            {
                lineup = Roll(repository, rollSize);
                return null;
            }

            var ids = new List<string>(files.Count);

            for (var i = 0; i < files.Count; i++)
            {
                if (files[i] == null)
                {
                    return $"{teamName} slot {i} has no character file assigned.";
                }

                ids.Add(files[i].name);
            }

            lineup = ids;
            return null;
        }

        /// <summary>The same character may appear more than once.</summary>
        private List<string> Roll(CharacterRepository repository, int size)
        {
            var lineup = new List<string>(size);

            if (repository.Ids.Count == 0)
            {
                return lineup;
            }

            for (var i = 0; i < size; i++)
            {
                lineup.Add(repository.Ids[random.Next(repository.Ids.Count)]);
            }

            return lineup;
        }
    }
}

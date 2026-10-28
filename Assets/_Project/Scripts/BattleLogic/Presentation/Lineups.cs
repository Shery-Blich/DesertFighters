using System.Collections.Generic;
using DesertFighters.Data;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The two teams as character ids, front first. Turns the inspector's character files into ids, rolls a random team for an empty list, and keeps the order the player arranged. It holds no scene objects, so a future map or camp screen can supply or receive a lineup the same way.</summary>
    public sealed class Lineups
    {
        private readonly System.Random random = new System.Random();
        private List<string> player;
        private List<string> enemy;

        /// <summary>The player's ids, front first. Null until Prepare has built it.</summary>
        public IReadOnlyList<string> Player => player;

        /// <summary>The enemy's ids, front first. Null until Prepare has built it.</summary>
        public IReadOnlyList<string> Enemy => enemy;

        /// <summary>Builds each lineup once: from its character files, or a random team (maxTeamSize characters from the repository) when its list is empty. A lineup that is already built keeps its arranged order. Returns an error text when a slot has no file assigned, otherwise null.</summary>
        public string Prepare(IReadOnlyList<TextAsset> playerFiles, IReadOnlyList<TextAsset> enemyFiles, CharacterRepository repository, int maxTeamSize)
        {
            return Read("Player team", playerFiles, repository, maxTeamSize, ref player) ?? Read("Enemy team", enemyFiles, repository, maxTeamSize, ref enemy);
        }

        /// <summary>Moves the player's unit at slot from to slot to, shifting the units in between.</summary>
        public void MovePlayerUnit(int from, int to)
        {
            var id = player[from];
            player.RemoveAt(from);
            player.Insert(to, id);
        }

        /// <summary>Turns the assigned character files into ids (the asset name, which is the file name). An empty list rolls a random team.</summary>
        private string Read(string teamName, IReadOnlyList<TextAsset> files, CharacterRepository repository, int maxTeamSize, ref List<string> lineup)
        {
            if (lineup != null)
            {
                return null;
            }

            if (files.Count == 0)
            {
                lineup = Roll(repository, maxTeamSize);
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

        /// <summary>A full team of characters picked at random from every loaded character; the same character may appear more than once.</summary>
        private List<string> Roll(CharacterRepository repository, int maxTeamSize)
        {
            var lineup = new List<string>(maxTeamSize);

            if (repository.Ids.Count == 0)
            {
                return lineup;
            }

            for (var i = 0; i < maxTeamSize; i++)
            {
                lineup.Add(repository.Ids[random.Next(repository.Ids.Count)]);
            }

            return lineup;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>What the main menu knows about the player's party: the saves, the default crew for a new or emptied party, the lockout after losing everyone, and the party as the inventory shows it. The controller only asks.</summary>
    public sealed class MainMenuCharacterController
    {
        private readonly RunSaves saves;
        private readonly IReadOnlyList<string> defaultCrewIds;
        private readonly int randomCrewCount;
        private readonly TimeSpan lockout;
        private readonly System.Random random = new System.Random();
        private CharacterRepository characters;

        /// <summary>The default crew ids come from the character files named in the scene; when none are named, a random few are picked from all characters.</summary>
        public MainMenuCharacterController(string saveFolder, IReadOnlyList<string> defaultCrewIds, int randomCrewCount, TimeSpan lockout)
        {
            saves = new RunSaves(saveFolder);
            this.defaultCrewIds = defaultCrewIds;
            this.randomCrewCount = randomCrewCount;
            this.lockout = lockout;
        }

        public CharacterRepository Characters => characters;

        public bool IsLockedOut => saves.Party != null && saves.Party.IsLockedOut(DateTime.UtcNow, lockout);

        public TimeSpan LockoutRemaining => saves.Party.LockoutRemaining(DateTime.UtcNow, lockout);

        /// <summary>Loads the characters and the party, and gives the default crew to a player who needs one.</summary>
        public void Load()
        {
            characters = CharacterLibrary.Load();
            saves.LoadParty();

            if (saves.NeedsCrew(DateTime.UtcNow, lockout))
            {
                GiveDefaultCrew();
            }
        }

        public bool HasRunInProgress()
        {
            return saves.HasRunInProgress();
        }

        /// <summary>The character ids in party order (lineup, then bench).</summary>
        public IReadOnlyList<string> PartyIds()
        {
            var party = saves.Party;
            return party == null ? new List<string>() : party.Lineup.Concat(party.Bench).ToList();
        }

        /// <summary>The slots the inventory opens with: the saved preference, else the party in order. Edits made while choosing are not saved until Go.</summary>
        public int?[] StartingSlots()
        {
            return saves.Party == null ? ExpeditionSlots.Default(0) : saves.Party.ResolveSlots();
        }

        /// <summary>The player pressed Go with these slots.</summary>
        public void StoreSelection(IReadOnlyList<int?> slots)
        {
            saves.StoreSelection(slots);
        }

        /// <summary>The listed files, or a random few of all characters when nothing usable is listed. The random pick is the only randomness in the menu and never touches the simulation.</summary>
        public void GiveDefaultCrew()
        {
            var ids = defaultCrewIds.Where(characters.Contains).ToList();

            if (defaultCrewIds.Count > 0 && ids.Count == 0)
            {
                Debug.LogError("None of the default crew files could be loaded. Giving a random crew instead.");
            }

            if (ids.Count == 0)
            {
                var pool = characters.Ids.ToList();

                while (ids.Count < randomCrewCount && pool.Count > 0)
                {
                    var index = random.Next(pool.Count);
                    ids.Add(pool[index]);
                    pool.RemoveAt(index);
                }
            }

            saves.GiveDefaultCrew(ids);
        }
    }
}

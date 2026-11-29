using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using UnityEngine;

namespace DesertFighters.Presentation
{
    public sealed class MainMenuCharacterController
    {
        private readonly RunSaves saves;
        private readonly IReadOnlyList<string> defaultCrewIds;
        private readonly int randomCrewCount;
        private readonly TimeSpan lockout;
        private readonly System.Random random = new System.Random();
        private CharacterRepository characters;

        public MainMenuCharacterController(string saveFolder, IReadOnlyList<string> defaultCrewIds, int randomCrewCount, TimeSpan lockout)
        {
            saves = new RunSaves(saveFolder);
            this.defaultCrewIds = defaultCrewIds;
            this.randomCrewCount = randomCrewCount;
            this.lockout = lockout;
        }

        public CharacterRepository Characters => characters;

        public bool IsLockedOut => saves.Party != null && saves.Party.IsLockedOut(DateTime.UtcNow, lockout);

        public TimeSpan GetLockoutRemaining() => saves.Party.GetLockoutRemaining(DateTime.UtcNow, lockout);

        public void LoadSavedCharacters()
        {
            characters = CharacterLibrary.LoadAllCharacters();
            saves.LoadParty();

            if (saves.NeedsDefaultCrew(DateTime.UtcNow, lockout))
            {
                GiveDefaultCrew();
            }
        }

        public void ResetToDefault()
        {
            saves.ResetToDefault();
        }

        public bool CanResumeExpedition()
        {
            return saves.CanResumeExpedition();
        }

        public IReadOnlyList<string> GetOwnedCharacterIds()
        {
            var party = saves.Party;
            return party == null ? new List<string>() : party.Lineup.Concat(party.Bench).ToList();
        }

        public int?[] GetSavedSlotsOrDefault()
        {
            return saves.Party == null ? SavedCharacters.CreateDefaultSlots(0) : saves.Party.GetSavedSlotsOrDefault();
        }

        public void SaveSelectedSlots(IReadOnlyList<int?> slots)
        {
            saves.SaveSelectedSlots(slots);
        }

        /// <summary>The random pick is the only randomness in the menu and never touches the simulation.</summary>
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

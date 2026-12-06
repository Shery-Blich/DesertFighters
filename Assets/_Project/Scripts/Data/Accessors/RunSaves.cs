using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DesertFighters.Data
{
    /// <summary>Owns the three saves (party, expedition party, map progress) and the rules that tie them together: resume, discard, and the run-end merge. The run manager calls it and keeps the draw and the screens.</summary>
    public sealed class RunSaves
    {
        public const string PROGRESS_FILE_NAME = "MapProgress.json";
        private const string CHARACTERS_FILE_NAME = "Characters.json";
        private const string EXPEDITION_FILE_NAME = "Expedition.json";

        private readonly SavedCharactersAccessor charactersAccessor;
        private readonly ExpeditionSaveAccessor expeditionAccessor;
        private readonly MapRunAccessor progressAccessor;
        private List<string> departed;
        private int runId;

        public RunSaves(string folder)
        {
            charactersAccessor = new SavedCharactersAccessor(Path.Combine(folder, CHARACTERS_FILE_NAME));
            expeditionAccessor = new ExpeditionSaveAccessor(Path.Combine(folder, EXPEDITION_FILE_NAME));
            progressAccessor = new MapRunAccessor(Path.Combine(folder, PROGRESS_FILE_NAME));
        }

        public SavedCharacters Party { get; private set; }

        /// <summary>The crew of the run in progress. The run manager also sets it for the debug skip-map battles, which never save.</summary>
        public Expedition Expedition { get; set; }

        /// <summary>No party yet, or the party has nobody and no lockout is running: the default crew is due. The lockout length belongs to the menu and is passed in.</summary>
        public bool NeedsDefaultCrew(DateTime utcNow, TimeSpan lockout)
        {
            return Party == null || (Party.IsEmpty && !Party.IsLockedOut(utcNow, lockout));
        }

        /// <summary>The first part of the resume rule, without the map list: both run files load and the run is newer than the party's last finished run.</summary>
        public bool CanResumeExpedition()
        {
            return expeditionAccessor.TryLoad(out var savedExpedition) && progressAccessor.TryLoad(out var savedRun) && IsRunInProgress(savedExpedition, savedRun);
        }

        private bool IsRunInProgress(ExpeditionSave savedExpedition, MapRun savedRun)
        {
            return savedExpedition != null && savedRun != null && Party != null && savedExpedition.RunId > Party.LastFinishedRunId;
        }

        public void SaveSelectedSlots(IReadOnlyList<int?> slots)
        {
            Party.SaveSelectedSlots(slots);
            charactersAccessor.Save(Party);
        }

        public void GiveDefaultCrew(IEnumerable<string> characterIds)
        {
            Party = SavedCharacters.GenerateDefaultCrew(characterIds, Party == null ? 0 : Party.LastFinishedRunId, Party == null ? 0 : Party.MapsCleared);
            charactersAccessor.Save(Party);
        }

        /// <summary>The index in the browse list of the map the party is on. No party means the first.</summary>
        public int GetProgressionMapIndex(int mapCount)
        {
            return Party == null ? 0 : Party.GetProgressionMapIndex(mapCount);
        }

        public void LoadParty()
        {
            charactersAccessor.TryLoad(out var party);
            Party = party;
        }

        /// <summary>Resumes only when the expedition party and the map progress both load, the run is not already finished, and the map is in the list and matches. Otherwise both are discarded and the party stays as it was.</summary>
        public bool TryResume(IReadOnlyList<MapDefinition> maps, out MapDefinition map, out MapRun run)
        {
            map = null;
            var hasExpedition = expeditionAccessor.TryLoad(out var savedExpedition);
            var hasProgress = progressAccessor.TryLoad(out var savedRun);
            run = null;

            if (!hasExpedition && !hasProgress)
            {
                return false;
            }

            var resumed = hasExpedition && hasProgress && IsRunInProgress(savedExpedition, savedRun);
            var mapId = savedRun?.MapId;
            var savedMap = resumed ? maps.FirstOrDefault(definition => definition.Id == mapId) : null;
            var restored = resumed ? Expedition.Restore(savedExpedition.Lineup, savedExpedition.Bench) : null;

            if (savedMap == null || !savedRun.Matches(savedMap) || restored.IsOver)
            {
                expeditionAccessor.Delete();
                progressAccessor.Delete();
                return false;
            }

            map = savedMap;
            run = savedRun;
            Expedition = restored;
            departed = savedExpedition.Departed;
            runId = savedExpedition.RunId;
            return true;
        }

        /// <summary>Filled slots 1-3 in order are the lineup, filled slots 4-9 in order the bench. The party must exist.</summary>
        public void StartExpedition()
        {
            var slots = Party.GetSavedSlotsOrDefault();
            var lineup = new List<string>();
            var bench = new List<string>();

            for (var i = 0; i < slots.Length; i++)
            {
                if (slots[i].HasValue)
                {
                    (i < SavedCharacters.LINEUP_SLOT_COUNT ? lineup : bench).Add(Party.GetCharacterIdAt(slots[i].Value));
                }
            }

            Expedition = Expedition.Restore(lineup, bench);
            departed = lineup.Concat(bench).ToList();
            runId = Party.LastFinishedRunId + 1;
        }

        public void SaveRun(MapRun run)
        {
            expeditionAccessor.Save(ExpeditionSave.From(runId, departed, Expedition));
            progressAccessor.Save(run);
        }

        /// <summary>The developer reset cheat. The run files go first and the party last, so a crash in between never leaves a run that beats a fresh party's last finished run id.</summary>
        public void ResetToDefault()
        {
            expeditionAccessor.Delete();
            progressAccessor.Delete();
            charactersAccessor.Delete();
            Party = null;
            Expedition = null;
        }

        /// <summary>Merges the expedition back into the party. The party is written first, then the expedition and map files are deleted, so a crash in between never merges twice.</summary>
        public void FinishExpedition(RunEnd end, DateTime utcNow)
        {
            Party = Party.Merge(ExpeditionSave.From(runId, departed, Expedition), end, utcNow);
            charactersAccessor.Save(Party);
            expeditionAccessor.Delete();
            progressAccessor.Delete();
        }
    }
}

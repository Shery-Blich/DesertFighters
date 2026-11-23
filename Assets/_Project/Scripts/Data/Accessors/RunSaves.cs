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

        /// <summary>No party yet, or it was lost in a defeat: Go needs a freshly drawn crew.</summary>
        public bool NeedsCrew => Party == null || Party.IsEmpty;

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

            var resumed = hasExpedition && hasProgress && Party != null && savedExpedition.RunId > Party.LastFinishedRunId;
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

        /// <summary>The whole party departs. When there is none, the drawn crew becomes the party and is written first.</summary>
        public void BeginRun(Expedition drawnCrew)
        {
            if (NeedsCrew)
            {
                Party = SavedCharacters.From(drawnCrew, Party == null ? 0 : Party.LastFinishedRunId);
                charactersAccessor.Save(Party);
            }

            Expedition = Expedition.Restore(Party.Lineup, Party.Bench);
            departed = Party.Lineup.Concat(Party.Bench).ToList();
            runId = Party.LastFinishedRunId + 1;
        }

        public void SaveRun(MapRun run)
        {
            expeditionAccessor.Save(ExpeditionSave.From(runId, departed, Expedition));
            progressAccessor.Save(run);
        }

        /// <summary>Merges the expedition back into the party. The party is written first, then the expedition and map files are deleted, so a crash in between never merges twice.</summary>
        public void FinishRun(RunEnd end)
        {
            Party = Party.Merge(ExpeditionSave.From(runId, departed, Expedition), end);
            charactersAccessor.Save(Party);
            expeditionAccessor.Delete();
            progressAccessor.Delete();
        }
    }
}

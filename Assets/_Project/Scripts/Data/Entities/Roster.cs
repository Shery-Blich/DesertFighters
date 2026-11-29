using System;
using System.Collections.Generic;

namespace DesertFighters.Data
{
    /// <summary>The bench: owned characters that are not in the lineup, sorted by character id, then instance id. Also hands out the instance ids.</summary>
    public sealed class Roster
    {
        private readonly List<OwnedCharacter> bench = new List<OwnedCharacter>();

        public IReadOnlyList<OwnedCharacter> Bench => bench;

        public int NextInstanceId { get; private set; } = 1;

        /// <summary>Gets a new instance id but is not on the bench until added.</summary>
        public OwnedCharacter Create(string characterId)
        {
            var entry = new OwnedCharacter(NextInstanceId, characterId);
            NextInstanceId++;
            return entry;
        }

        public void Add(OwnedCharacter entry)
        {
            bench.Insert(GetInsertIndex(entry), entry);
        }

        /// <summary>Puts the owned character last, keeping the given order instead of the sort.</summary>
        public void AddToBenchInOrder(OwnedCharacter ownedCharacter)
        {
            bench.Add(ownedCharacter);
        }

        /// <summary>Null when no entry has that instance id.</summary>
        public OwnedCharacter Take(int instanceId)
        {
            for (var i = 0; i < bench.Count; i++)
            {
                if (bench[i].InstanceId == instanceId)
                {
                    var entry = bench[i];
                    bench.RemoveAt(i);
                    return entry;
                }
            }

            return null;
        }

        public OwnedCharacter Find(int instanceId)
        {
            return bench.Find(entry => entry.InstanceId == instanceId);
        }

        /// <summary>Where the entry lands when added. The entry with ignoreInstanceId is counted as already gone.</summary>
        public int GetInsertIndex(OwnedCharacter entry, int ignoreInstanceId = -1)
        {
            var index = 0;

            foreach (var other in bench)
            {
                if (other.InstanceId == ignoreInstanceId)
                {
                    continue;
                }

                if (Compare(other, entry) > 0)
                {
                    break;
                }

                index++;
            }

            return index;
        }

        private static int Compare(OwnedCharacter a, OwnedCharacter b)
        {
            var byCharacter = string.Compare(a.CharacterId, b.CharacterId, StringComparison.Ordinal);

            return byCharacter != 0 ? byCharacter : a.InstanceId.CompareTo(b.InstanceId);
        }
    }
}

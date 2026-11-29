using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Presentation
{
    /// <summary>The edits the inventory makes to the nine expedition slots. Every edit returns a new array.</summary>
    public static class InventorySlotEdits
    {
        /// <summary>The previous occupant goes back to the sidebar. An owned character index already in another slot leaves that slot.</summary>
        public static int?[] DropCharacterIntoPosition(IReadOnlyList<int?> slots, int targetSlotIndex, int ownedCharacterIndex)
        {
            var result = slots.ToArray();

            for (var i = 0; i < result.Length; i++)
            {
                if (result[i] == ownedCharacterIndex)
                {
                    result[i] = null;
                }
            }

            result[targetSlotIndex] = ownedCharacterIndex;
            return result;
        }

        /// <summary>A taken target swaps the two. An empty source changes nothing.</summary>
        public static int?[] SwapCharactersPosition(IReadOnlyList<int?> slots, int fromSlotIndex, int toSlotIndex)
        {
            var result = slots.ToArray();

            if (!result[fromSlotIndex].HasValue || fromSlotIndex == toSlotIndex)
            {
                return result;
            }

            (result[fromSlotIndex], result[toSlotIndex]) = (result[toSlotIndex], result[fromSlotIndex]);
            return result;
        }

        public static int?[] RemoveCharacterFromPositionToSidebar(IReadOnlyList<int?> slots, int slotIndex)
        {
            var result = slots.ToArray();
            result[slotIndex] = null;
            return result;
        }

        public static bool CanStartExpedition(IReadOnlyList<int?> slots)
        {
            return slots.Take(SavedCharacters.LINEUP_SLOT_COUNT).Any(ownedCharacterIndex => ownedCharacterIndex.HasValue);
        }
    }
}

using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>How the curse entered the resolution queue.</summary>
    public enum CurseOrigin
    {
        PlayerPlayed,
        KickOpenDoor,
        CardEffect
    }

    /// <summary>Matches an active protection item's catalog handler to the authoritative curse origin.</summary>
    public static class CurseOriginFilter
    {
        /// <summary>Returns whether a protection blocks this origin. The caller supplies active equipment only.</summary>
        public static bool IsBlocked(CurseOrigin origin, IReadOnlyList<CardDefinition> activeEquipment)
        {
            if (activeEquipment == null)
                throw new ArgumentNullException(nameof(activeEquipment));
            string handler = origin switch
            {
                CurseOrigin.PlayerPlayed => "block_player_played_curses",
                CurseOrigin.KickOpenDoor => "block_kick_open_door_curses",
                _ => null
            };
            if (handler == null)
                return false;
            for (int index = 0; index < activeEquipment.Count; index++)
            {
                CardDefinition item = activeEquipment[index];
                if (item.Category == CardCategory.Equipment &&
                    string.Equals(item.SpecialHandlerId, handler, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }
    }
}

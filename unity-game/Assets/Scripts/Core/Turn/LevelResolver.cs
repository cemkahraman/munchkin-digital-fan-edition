using System;

namespace Munchkin.Core.Turn
{
    /// <summary>Records why the server is changing a participant's level.</summary>
    public enum LevelChangeSource
    {
        Ordinary,
        MonsterKill,
        DivineIntervention,
        ForcedElfVictory
    }

    /// <summary>Calculates a level change and all source-specific winning limits.</summary>
    public static class LevelResolver
    {
        public const int MinimumLevel = 1;
        public const int WinningLevel = 10;
        public const int GoldPerLevel = 1000;

        /// <summary>Applies the level floor and source-specific ceiling without integer overflow.</summary>
        public static int Resolve(int currentLevel, int delta, LevelChangeSource source = LevelChangeSource.Ordinary)
        {
            if (currentLevel < MinimumLevel || currentLevel > WinningLevel)
                throw new ArgumentOutOfRangeException(nameof(currentLevel));
            if (delta == 0 || currentLevel == WinningLevel)
                return currentLevel;

            int ceiling = source is LevelChangeSource.MonsterKill or LevelChangeSource.DivineIntervention
                or LevelChangeSource.ForcedElfVictory ? WinningLevel : WinningLevel - 1;
            return (int)Math.Max(MinimumLevel, Math.Min(ceiling, (long)currentLevel + delta));
        }

        /// <summary>Evaluates a complete sale independently. Remainder gold does not carry over.</summary>
        public static bool TryResolveSale(int currentLevel, int transactionGold, out int newLevel)
        {
            newLevel = currentLevel;
            int levels = transactionGold / GoldPerLevel;
            if (levels < 1 || (long)currentLevel + levels >= WinningLevel)
                return false;

            newLevel = Resolve(currentLevel, levels);
            return true;
        }

        /// <summary>Checks an Elf's voluntary offer against monsters active when the offer is made.</summary>
        public static bool AllowsVoluntaryHelp(bool isElf, int level, int activeMonsters) =>
            !isElf || (long)level + activeMonsters < WinningLevel;

        /// <summary>Returns the extra level for an Orc's qualifying solo combat win.</summary>
        public static int OrcOverkillBonus(bool isOrc, bool foughtAlone, int playerStrength, int monsterStrength) =>
            isOrc && foughtAlone && (long)playerStrength - monsterStrength > 10 ? 1 : 0;
    }
}

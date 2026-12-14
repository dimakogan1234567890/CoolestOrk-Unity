using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CoolestOrc.Core
{
    // Store the deal and accepted actions, not a second writable copy of the game state.
    // Changing the deck, shuffle or rules requires a new version and an explicit migration.
    public sealed class MatchArchive
    {
        public const int CurrentRulesVersion = 1;
        public int RulesVersion { get; private set; }
        public int Seed { get; private set; }
        public ReadOnlyCollection<string> PlayerNames { get; private set; }
        public ReadOnlyCollection<PlayCardCommand> Commands { get; private set; }
        public MatchArchive(int rulesVersion, int seed, IEnumerable<string> names, IEnumerable<PlayCardCommand> commands)
        {
            RulesVersion = rulesVersion; Seed = seed;
            PlayerNames = new List<string>(names).AsReadOnly();
            Commands = new List<PlayCardCommand>(commands).AsReadOnly();
        }
    }
}

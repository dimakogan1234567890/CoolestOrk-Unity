using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CoolestOrc.Core
{
    // Read-only explanation of an accepted move. Derived during play/replay, never used as rule state.
    public sealed class TurnRecord
    {
        public int Number { get; private set; }
        public int PlayerId { get; private set; }
        public Card Card { get; private set; }
        public int Side { get; private set; }
        public int TerritoryId { get; private set; }
        public bool RepeatedWeapon { get; private set; }
        public bool ClosedTerritory { get; private set; }
        public bool FinishedMatch { get; private set; }
        public ReadOnlyCollection<int> TerritoryWinners { get; private set; }
        public ReadOnlyCollection<int> NewlyWaitingPlayers { get; private set; }

        internal TurnRecord(PlayCardCommand command, MatchView before, MatchView after)
        {
            Number = after.Version; PlayerId = command.PlayerId; Side = command.Side; TerritoryId = command.TerritoryId;
            foreach (Card card in before.Players[PlayerId].Hand) if (card.Id == command.CardId) Card = card;
            if (Card == null) throw new InvalidOperationException("An accepted move must refer to a card in the previous hand.");
            TerritoryView oldTerritory = before.Territories[TerritoryId];
            TerritoryView newTerritory = after.Territories[TerritoryId];
            RepeatedWeapon = Card.Kind == CardKind.Superweapon && (oldTerritory.Disabled & Card.Weapon) != 0;
            ClosedTerritory = !oldTerritory.IsClosed && newTerritory.IsClosed;
            FinishedMatch = after.Finished;
            TerritoryWinners = (ClosedTerritory ? new List<int>(newTerritory.Winners) : new List<int>()).AsReadOnly();
            var waiting = new List<int>();
            foreach (PlayerView player in after.Players)
                if (player.WaitingForEnd && !before.Players[player.Id].WaitingForEnd) waiting.Add(player.Id);
            NewlyWaitingPlayers = waiting.AsReadOnly();
        }
    }
}

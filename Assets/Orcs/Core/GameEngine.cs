using System;
using System.Collections.Generic;

namespace CoolestOrc.Core
{
    public enum MoveError
    { None, InvalidCommand, CommandIdConflict, StaleVersion, MatchFinished, WrongPlayer, CardNotInHand, InvalidTerritory, TerritoryClosed, TerritoryFull, InvalidSide }

    public sealed class PlayCardCommand
    {
        public string CommandId { get; private set; }
        public int ExpectedVersion { get; private set; }
        public int PlayerId { get; private set; }
        public int CardId { get; private set; }
        public int TerritoryId { get; private set; }
        public int Side { get; private set; }
        public PlayCardCommand(string commandId, int version, int player, int card, int territory, int side)
        { CommandId = commandId; ExpectedVersion = version; PlayerId = player; CardId = card; TerritoryId = territory; Side = side; }
        internal bool SameAs(PlayCardCommand other)
        { return ExpectedVersion == other.ExpectedVersion && PlayerId == other.PlayerId && CardId == other.CardId && TerritoryId == other.TerritoryId && Side == other.Side; }
    }

    public sealed class MoveResult
    {
        public MoveError Error { get; private set; }
        public bool Duplicate { get; private set; }
        public bool Success { get { return Error == MoveError.None; } }
        internal MoveResult(MoveError error, bool duplicate = false) { Error = error; Duplicate = duplicate; }
    }

    public sealed class GameEngine
    {
        private readonly GameState state;
        private readonly Dictionary<string, PlayCardCommand> accepted = new Dictionary<string, PlayCardCommand>();

        public GameEngine(IList<string> playerNames, int seed)
        {
            if (playerNames == null || playerNames.Count < 2 || playerNames.Count > 4)
                throw new ArgumentException("A match requires 2 to 4 players.", "playerNames");
            state = new GameState();
            for (int p = 0; p < playerNames.Count; p++)
            {
                string name = playerNames[p] == null ? "" : playerNames[p].Trim();
                if (name.Length < 1 || name.Length > 24) throw new ArgumentException("Player name must contain 1 to 24 characters.");
                state.Players.Add(new Player(p, name));
            }
            var random = new SeededRandom(seed);
            state.Deck = new Deck(CardCatalog.CreateStandardDeck(), random);
            for (int t = 0; t < 5; t++) state.Territories.Add(new Territory(t, playerNames.Count));
            for (int round = 0; round < 5; round++) foreach (Player player in state.Players) player.Hand.Add(state.Deck.Draw());
            state.ActivePlayerId = random.Next(playerNames.Count);
            BeginTurn();
        }

        // Internal test fixture constructor; not accessible from the Unity presentation assembly.
        internal GameEngine(GameState preparedState) { state = preparedState; }

        public MatchView GetView() { return new MatchView(state); }

        public MoveError CanPlay(int playerId, int cardId, int territoryId, int side)
        {
            if (state.Finished) return MoveError.MatchFinished;
            if (playerId != state.ActivePlayerId) return MoveError.WrongPlayer;
            Card card = state.Players[playerId].Hand.Find(cardId);
            if (card == null) return MoveError.CardNotInHand;
            if (territoryId < 0 || territoryId >= 5) return MoveError.InvalidTerritory;
            Territory territory = state.Territories[territoryId];
            if (territory.IsClosed) return MoveError.TerritoryClosed;
            if (card.Kind == CardKind.Superweapon) return side == 0 ? MoveError.None : MoveError.InvalidSide;
            if (territory.Rows[playerId].Count >= 4) return MoveError.TerritoryFull;
            if (side != 1 && !(card.Kind == CardKind.Twins && side == 2)) return MoveError.InvalidSide;
            return MoveError.None;
        }

        public MoveResult Play(PlayCardCommand command)
        {
            if (command == null || string.IsNullOrWhiteSpace(command.CommandId) || command.CommandId.Length > 64)
                return new MoveResult(MoveError.InvalidCommand);
            PlayCardCommand previous;
            if (accepted.TryGetValue(command.CommandId, out previous))
                return previous.SameAs(command) ? new MoveResult(MoveError.None, true) : new MoveResult(MoveError.CommandIdConflict);
            if (command.ExpectedVersion != state.Version) return new MoveResult(MoveError.StaleVersion);
            MoveError error = CanPlay(command.PlayerId, command.CardId, command.TerritoryId, command.Side);
            if (error != MoveError.None) return new MoveResult(error);

            Player player = state.Players[command.PlayerId];
            Card card = player.Hand.Find(command.CardId);
            Territory territory = state.Territories[command.TerritoryId];
            player.Hand.Remove(card);
            if (card.Kind == CardKind.Superweapon)
            { territory.Disabled |= card.Weapon; state.Discard.Add(card); }
            else territory.Rows[player.Id].Add(new PlacedOrc(card, command.Side));

            CloseIfFull(territory);
            state.Version++;
            accepted.Add(command.CommandId, command);
            if (state.Territories.TrueForAll(t => t.IsClosed)) Finish();
            else AdvanceTurn();
            return new MoveResult(MoveError.None);
        }

        public List<PlayCardCommand> LegalMoves()
        {
            var moves = new List<PlayCardCommand>();
            if (state.Finished) return moves;
            foreach (Card card in state.Players[state.ActivePlayerId].Hand.Cards)
            for (int t = 0; t < 5; t++)
            for (int side = card.Kind == CardKind.Superweapon ? 0 : 1; side <= (card.Kind == CardKind.Twins ? 2 : card.Kind == CardKind.Superweapon ? 0 : 1); side++)
                if (CanPlay(state.ActivePlayerId, card.Id, t, side) == MoveError.None)
                    moves.Add(new PlayCardCommand(Guid.NewGuid().ToString("N"), state.Version, state.ActivePlayerId, card.Id, t, side));
            return moves;
        }

        private void BeginTurn()
        {
            Player player = state.Players[state.ActivePlayerId];
            while (player.Hand.Cards.Count < 6) player.Hand.Add(state.Deck.Draw());
            player.WaitingForEnd = LegalMoves().Count == 0;
        }

        private void AdvanceTurn()
        {
            for (int attempt = 0; attempt < state.Players.Count; attempt++)
            {
                state.ActivePlayerId = (state.ActivePlayerId + 1) % state.Players.Count;
                if (state.Players[state.ActivePlayerId].WaitingForEnd) continue;
                BeginTurn();
                if (!state.Players[state.ActivePlayerId].WaitingForEnd) return;
            }
            throw new InvalidOperationException("Open territories cannot remain when every standard-deck player is unable to act.");
        }

        private void CloseIfFull(Territory territory)
        {
            foreach (var row in territory.Rows) if (row.Count != 4) return;
            territory.IsClosed = true;
            CombinationProfile best = null;
            for (int p = 0; p < state.Players.Count; p++)
            {
                var profile = new CombinationProfile(territory.Rows[p], territory.Disabled);
                int comparison = profile.CompareTo(best);
                if (comparison > 0) { best = profile; territory.Winners.Clear(); }
                if (comparison >= 0) territory.Winners.Add(p);
            }
            foreach (int winner in territory.Winners) state.Players[winner].Score++;
        }

        private void Finish()
        {
            state.Finished = true; state.ActivePlayerId = -1;
            int maximum = -1;
            foreach (Player player in state.Players)
            {
                if (player.Score > maximum) { maximum = player.Score; state.Winners.Clear(); }
                if (player.Score == maximum) state.Winners.Add(player.Id);
            }
        }
    }
}

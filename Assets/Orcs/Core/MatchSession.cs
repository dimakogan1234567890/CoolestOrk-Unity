using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CoolestOrc.Core
{
    public interface IMatchSession
    {
        MatchView View { get; }
        event Action<MatchView> Changed;
        MoveResult Submit(PlayCardCommand command);
        MoveError CanPlay(int playerId, int cardId, int territoryId, int side);
        List<PlayCardCommand> LegalMoves();
    }

    public sealed class LocalMatchSession : IMatchSession
    {
        private readonly GameEngine engine;
        private readonly int seed;
        private readonly List<string> names;
        private readonly List<PlayCardCommand> history = new List<PlayCardCommand>();
        private readonly List<TurnRecord> turns = new List<TurnRecord>();
        public ReadOnlyCollection<TurnRecord> TurnHistory { get { return new List<TurnRecord>(turns).AsReadOnly(); } }
        public TurnRecord LastTurn { get { return turns.Count == 0 ? null : turns[turns.Count - 1]; } }
        public MatchView View { get; private set; }
        public event Action<MatchView> Changed;
        public LocalMatchSession(IList<string> names, int seed)
        {
            engine = new GameEngine(names, seed); this.seed = seed;
            this.names = new List<string>();
            View = engine.GetView();
            foreach (PlayerView player in View.Players) this.names.Add(player.Name);
        }
        public MatchArchive ExportArchive() { return new MatchArchive(MatchArchive.CurrentRulesVersion, seed, names, history); }
        public static LocalMatchSession Restore(MatchArchive archive)
        {
            if (archive == null || archive.RulesVersion != MatchArchive.CurrentRulesVersion)
                throw new ArgumentException("Unsupported saved rules version.", "archive");
            if (archive.Commands.Count > 90) throw new ArgumentException("Too many saved moves.", "archive");
            var session = new LocalMatchSession(archive.PlayerNames, archive.Seed);
            foreach (PlayCardCommand command in archive.Commands)
            {
                MoveResult result = session.Submit(command);
                if (!result.Success || result.Duplicate) throw new ArgumentException("Invalid saved move history.", "archive");
            }
            return session;
        }
        public MoveResult Submit(PlayCardCommand command)
        {
            MoveResult result = engine.Play(command);
            if (result.Success && !result.Duplicate)
            {
                MatchView next = engine.GetView();
                turns.Add(new TurnRecord(command, View, next));
                history.Add(command); View = next;
                Action<MatchView> handler = Changed; if (handler != null) handler(View);
            }
            return result;
        }
        public MoveError CanPlay(int playerId, int cardId, int territoryId, int side)
        { return engine.CanPlay(playerId, cardId, territoryId, side); }
        public List<PlayCardCommand> LegalMoves() { return engine.LegalMoves(); }
    }
}

using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CoolestOrc.Core
{
    // Detached read-only snapshots: the UI can see every hand but cannot change the match or inspect the deck.
    public sealed class PlayerView
    {
        public int Id { get; private set; }
        public string Name { get; private set; }
        public int Score { get; private set; }
        public bool WaitingForEnd { get; private set; }
        public ReadOnlyCollection<Card> Hand { get; private set; }
        internal PlayerView(Player player)
        {
            Id = player.Id; Name = player.Name; Score = player.Score; WaitingForEnd = player.WaitingForEnd;
            Hand = new List<Card>(player.Hand.Cards).AsReadOnly();
        }
    }
    public sealed class FormationView
    {
        public int PlayerId { get; private set; }
        public ReadOnlyCollection<PlacedOrc> Cards { get; private set; }
        public CombinationProfile Profile { get; private set; }
        internal FormationView(int id, IEnumerable<PlacedOrc> cards, Trait disabled)
        { PlayerId = id; Cards = new List<PlacedOrc>(cards).AsReadOnly(); Profile = new CombinationProfile(Cards, disabled); }
    }
    public sealed class TerritoryView
    {
        public int Id { get; private set; }
        public bool IsClosed { get; private set; }
        public Trait Disabled { get; private set; }
        public ReadOnlyCollection<FormationView> Formations { get; private set; }
        public ReadOnlyCollection<int> Winners { get; private set; }
        internal TerritoryView(Territory territory)
        {
            Id = territory.Id; IsClosed = territory.IsClosed; Disabled = territory.Disabled;
            Winners = new List<int>(territory.Winners).AsReadOnly();
            var rows = new List<FormationView>();
            for (int p = 0; p < territory.Rows.Length; p++) rows.Add(new FormationView(p, territory.Rows[p], Disabled));
            Formations = rows.AsReadOnly();
        }
        public List<FormationView> RankedFormations()
        {
            var ranked = new List<FormationView>(Formations);
            ranked.Sort((a, b) => { int order = b.Profile.CompareTo(a.Profile); return order != 0 ? order : a.PlayerId.CompareTo(b.PlayerId); });
            return ranked;
        }
    }
    public sealed class MatchView
    {
        public int Version { get; private set; }
        public int ActivePlayerId { get; private set; }
        public int DeckCount { get; private set; }
        public int DiscardCount { get; private set; }
        public bool Finished { get; private set; }
        public ReadOnlyCollection<PlayerView> Players { get; private set; }
        public ReadOnlyCollection<TerritoryView> Territories { get; private set; }
        public ReadOnlyCollection<int> Winners { get; private set; }
        internal MatchView(GameState state)
        {
            Version = state.Version; ActivePlayerId = state.ActivePlayerId; DeckCount = state.Deck.Count;
            DiscardCount = state.Discard.Count; Finished = state.Finished;
            Players = state.Players.ConvertAll(p => new PlayerView(p)).AsReadOnly();
            Territories = state.Territories.ConvertAll(t => new TerritoryView(t)).AsReadOnly();
            Winners = new List<int>(state.Winners).AsReadOnly();
        }
    }
}

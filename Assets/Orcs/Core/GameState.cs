using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CoolestOrc.Core
{
    public sealed class PlacedOrc
    {
        public Card Card { get; private set; }
        public int Side { get; private set; }
        public Trait Traits { get { return Card.TraitsForSide(Side); } }
        internal PlacedOrc(Card card, int side) { Card = card; Side = side; }
    }

    public sealed class Player
    {
        public int Id { get; private set; }
        public string Name { get; private set; }
        public Hand Hand { get; private set; }
        public int Score { get; internal set; }
        public bool WaitingForEnd { get; internal set; }
        internal Player(int id, string name) { Id = id; Name = name; Hand = new Hand(); }
    }

    public sealed class Territory
    {
        internal readonly List<PlacedOrc>[] Rows;
        internal readonly List<int> Winners = new List<int>();
        public int Id { get; private set; }
        public Trait Disabled { get; internal set; }
        public bool IsClosed { get; internal set; }
        internal Territory(int id, int players)
        {
            Id = id; Rows = new List<PlacedOrc>[players];
            for (int p = 0; p < players; p++) Rows[p] = new List<PlacedOrc>();
        }
        public ReadOnlyCollection<PlacedOrc> CardsFor(int playerId) { return Rows[playerId].AsReadOnly(); }
    }

    internal sealed class GameState
    {
        internal readonly List<Player> Players = new List<Player>();
        internal readonly List<Territory> Territories = new List<Territory>();
        internal readonly List<Card> Discard = new List<Card>();
        internal readonly List<int> Winners = new List<int>();
        internal Deck Deck;
        internal int ActivePlayerId;
        internal int Version;
        internal bool Finished;
    }

    public sealed class CombinationProfile : IComparable<CombinationProfile>
    {
        private readonly int[] counts;
        private readonly int[] key;
        public ReadOnlyCollection<int> Counts { get { return Array.AsReadOnly(counts); } }
        public CombinationProfile(IEnumerable<PlacedOrc> cards, Trait disabled)
        {
            counts = new int[5];
            foreach (PlacedOrc card in cards)
                for (int rank = 0; rank < 5; rank++)
                    if ((card.Traits & (Trait)(1 << rank) & ~disabled) != 0) counts[rank]++;
            var ordering = new List<int>();
            for (int size = 4; size >= 1; size--)
            {
                int total = 0;
                for (int rank = 0; rank < 5; rank++) if (counts[rank] == size) total++;
                ordering.Add(total);
                // Fixed-width groups: first number of combinations, then descending trait strength.
                for (int rank = 4; rank >= 0; rank--) if (counts[rank] == size) ordering.Add(rank + 1);
                for (int pad = total; pad < 5; pad++) ordering.Add(0);
            }
            key = ordering.ToArray();
        }
        public int CompareTo(CombinationProfile other)
        {
            if (other == null) return 1;
            for (int i = 0; i < key.Length; i++)
                if (key[i] != other.key[i]) return key[i].CompareTo(other.key[i]);
            return 0;
        }
    }
}

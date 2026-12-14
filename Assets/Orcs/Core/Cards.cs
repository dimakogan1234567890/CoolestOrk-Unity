using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CoolestOrc.Core
{
    [Flags]
    public enum Trait { None = 0, Tochily = 1, Shvyryaly = 2, Rubily = 4, Krushily = 8, Aaaaaa = 16 }
    public enum CardKind { Orc, Twins, Superweapon }

    public sealed class Card
    {
        public int Id { get; private set; }
        public CardKind Kind { get; private set; }
        public Trait Front { get; private set; }
        public Trait Back { get; private set; }
        public Trait Weapon { get; private set; }

        internal Card(int id, CardKind kind, Trait front, Trait back, Trait weapon)
        { Id = id; Kind = kind; Front = front; Back = back; Weapon = weapon; }

        public Trait TraitsForSide(int side)
        {
            if (Kind == CardKind.Superweapon) throw new InvalidOperationException("Weapons have no orc side.");
            if (side != 1 && !(Kind == CardKind.Twins && side == 2)) throw new ArgumentOutOfRangeException("side");
            return side == 1 ? Front : Back;
        }
    }

    public static class CardCatalog
    {
        public static ReadOnlyCollection<Card> CreateStandardDeck()
        {
            var cards = new List<Card>();
            // Each possible combination occurs equally often within its group.
            for (int size = 1; size <= 5; size++)
            for (int mask = 1; mask <= 31; mask++)
            {
                if (CountBits(mask) != size) continue;
                int copies = size == 1 ? 8 : size == 2 ? 4 : 2;
                for (int copy = 0; copy < copies; copy++)
                    cards.Add(new Card(cards.Count, CardKind.Orc, (Trait)mask, Trait.None, Trait.None));
            }
            for (int i = 0; i < 2; i++)
                cards.Add(new Card(cards.Count, CardKind.Twins, (Trait)28, (Trait)7, Trait.None));
            for (int rank = 0; rank < 5; rank++)
            for (int copy = 0; copy < 2; copy++)
                cards.Add(new Card(cards.Count, CardKind.Superweapon, Trait.None, Trait.None, (Trait)(1 << rank)));
            return cards.AsReadOnly();
        }

        private static int CountBits(int value)
        { int count = 0; while (value != 0) { count += value & 1; value >>= 1; } return count; }
    }

    // Stable across Unity/Mono/IL2CPP and the standalone test runner. Not a network security primitive.
    internal sealed class SeededRandom
    {
        private uint state;
        public SeededRandom(int seed) { state = unchecked((uint)seed); if (state == 0) state = 0x9e3779b9; }
        public int Next(int max)
        {
            if (max <= 0) throw new ArgumentOutOfRangeException("max");
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            return (int)(state % (uint)max);
        }
    }

    public sealed class Deck
    {
        private readonly List<Card> cards;
        public int Count { get { return cards.Count; } }
        internal Deck(IEnumerable<Card> source, SeededRandom random)
        {
            cards = new List<Card>(source);
            for (int i = cards.Count - 1; i > 0; i--)
            { int j = random.Next(i + 1); Card swap = cards[i]; cards[i] = cards[j]; cards[j] = swap; }
        }
        internal Card Draw()
        {
            if (cards.Count == 0) throw new InvalidOperationException("Standard deck invariant broken.");
            Card card = cards[cards.Count - 1]; cards.RemoveAt(cards.Count - 1); return card;
        }
    }

    public sealed class Hand
    {
        private readonly List<Card> cards = new List<Card>();
        public ReadOnlyCollection<Card> Cards { get { return cards.AsReadOnly(); } }
        internal void Add(Card card) { cards.Add(card); }
        internal void Remove(Card card) { cards.Remove(card); }
        internal Card Find(int id) { return cards.Find(c => c.Id == id); }
    }
}

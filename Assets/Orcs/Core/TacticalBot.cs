using System;
using System.Collections.Generic;

namespace CoolestOrc.Core
{
    // A one-move heuristic. Only public information is available: no engine, seed or deck order.
    public sealed class TacticalBot
    {
        public PlayCardCommand ChooseMove(MatchView view, IList<PlayCardCommand> legalMoves)
        {
            if (view == null || legalMoves == null) throw new ArgumentNullException();
            if (view.Finished || legalMoves.Count == 0) return null;
            PlayCardCommand best = null; double bestValue = double.NegativeInfinity;
            foreach (PlayCardCommand move in legalMoves)
            {
                double value = Evaluate(view, move);
                if (value > bestValue) { best = move; bestValue = value; }
            }
            return best;
        }

        private static double Evaluate(MatchView view, PlayCardCommand move)
        {
            int actor = view.ActivePlayerId;
            if (move.PlayerId != actor || move.ExpectedVersion != view.Version)
                throw new ArgumentException("Bot requires legal moves from the current view.");
            Card card = null;
            foreach (Card candidate in view.Players[actor].Hand) if (candidate.Id == move.CardId) card = candidate;
            if (card == null) throw new ArgumentException("Card is absent from the active hand.");
            TerritoryView territory = view.Territories[move.TerritoryId];
            bool weapon = card.Kind == CardKind.Superweapon;
            Trait disabled = territory.Disabled | (weapon ? card.Weapon : Trait.None);
            var before = new CombinationProfile[view.Players.Count];
            var after = new CombinationProfile[view.Players.Count];
            bool closes = true;
            foreach (FormationView formation in territory.Formations)
            {
                var cards = new List<PlacedOrc>(formation.Cards);
                if (formation.PlayerId == actor && !weapon) cards.Add(new PlacedOrc(card, move.Side));
                if (cards.Count < 4) closes = false;
                before[formation.PlayerId] = formation.Profile;
                after[formation.PlayerId] = new CombinationProfile(cards, disabled);
            }
            // Score a real closure using the exact game comparator, including shared victory.
            double value = closes ? (IsLeader(after, actor) ? 100000 : -100000) : 0;
            value += 200 * (RelativeRank(after, actor) - RelativeRank(before, actor));
            value += Strength(after[actor]) - Strength(before[actor]);
            for (int p = 0; p < after.Length; p++)
                if (p != actor) value -= (Strength(after[p]) - Strength(before[p])) / (after.Length - 1);
            if (!weapon)
            {
                // Prefer building a row that can still compete, and avoid spending disabled symbols.
                if (IsLeader(after, actor)) value += 25;
                Trait wasted = card.TraitsForSide(move.Side) & disabled;
                for (int r = 0; r < 5; r++) if ((wasted & (Trait)(1 << r)) != 0) value -= 3;
                value += 2;
            }
            else value -= 10; // Keep a weapon if it has no useful effect yet; it remains legal.
            return value;
        }

        private static bool IsLeader(CombinationProfile[] profiles, int actor)
        {
            for (int p = 0; p < profiles.Length; p++) if (profiles[actor].CompareTo(profiles[p]) < 0) return false;
            return true;
        }
        private static int RelativeRank(CombinationProfile[] profiles, int actor)
        {
            int value = 0;
            for (int p = 0; p < profiles.Length; p++) if (p != actor) value += Math.Sign(profiles[actor].CompareTo(profiles[p]));
            return value;
        }
        private static double Strength(CombinationProfile profile)
        {
            double value = 0;
            int[] weights = { 0, 1, 8, 45, 250 };
            for (int r = 0; r < 5; r++) value += weights[profile.Counts[r]] * (1 + r * .05);
            return value;
        }
    }
}

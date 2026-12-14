using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CoolestOrc.Core;

// Compiled with the real Core sources; no Unity, NuGet, network or replacement rule implementation.
internal static partial class CoreChecks
{
    private static int passed;
    private static int fixtureId = 1000;
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Check(string name, Action test)
    { test(); passed++; Console.WriteLine("PASS " + name); }
    private static Card Orc(Trait mask) { return new Card(fixtureId++, CardKind.Orc, mask, Trait.None, Trait.None); }
    private static Card Weapon(Trait trait) { return new Card(fixtureId++, CardKind.Superweapon, Trait.None, Trait.None, trait); }
    private static GameState Fixture(int count = 2)
    {
        var s = new GameState();
        s.Deck = new Deck(CardCatalog.CreateStandardDeck(), new SeededRandom(3));
        for (int p = 0; p < count; p++)
        {
            var player = new Player(p, "P" + p); s.Players.Add(player);
            for (int i = 0; i < 6; i++) player.Hand.Add(Orc(Trait.Tochily));
        }
        for (int t = 0; t < 5; t++) s.Territories.Add(new Territory(t, count));
        return s;
    }
    private static void Fill(Territory t, int p, int n, Trait traits)
    { for (int i = 0; i < n; i++) t.Rows[p].Add(new PlacedOrc(Orc(traits), 1)); }
    private static PlayCardCommand Command(GameEngine engine, Card card, int territory, int side = 1)
    { var v = engine.GetView(); return new PlayCardCommand(Guid.NewGuid().ToString("N"), v.Version, v.ActivePlayerId, card.Id, territory, side); }
    private static string Fingerprint(MatchView v)
    {
        var b = new StringBuilder(); b.Append(v.Version).Append('/').Append(v.ActivePlayerId).Append('/').Append(v.DeckCount).Append('/').Append(v.DiscardCount).Append('/').Append(v.Finished);
        foreach (var p in v.Players) { b.Append("P").Append(p.Id).Append(':').Append(p.Score).Append(':').Append(p.WaitingForEnd); foreach (var c in p.Hand) b.Append(',').Append(c.Id); }
        foreach (var t in v.Territories)
        {
            b.Append("T").Append(t.Id).Append(':').Append(t.IsClosed).Append(':').Append(t.Disabled);
            foreach (var f in t.Formations) { b.Append("F").Append(f.PlayerId); foreach (var c in f.Cards) b.Append(',').Append(c.Card.Id).Append(':').Append(c.Side); }
            b.Append("W").Append(string.Join(",", t.Winners));
        }
        return b.Append("Final").Append(string.Join(",", v.Winners)).ToString();
    }
    private static void Conserved(MatchView v)
    {
        var visible = v.Players.SelectMany(p => p.Hand).Select(c => c.Id)
            .Concat(v.Territories.SelectMany(t => t.Formations).SelectMany(f => f.Cards).Select(c => c.Card.Id)).ToList();
        Require(visible.Distinct().Count() == visible.Count, "Duplicate visible card");
        Require(visible.Count + v.DiscardCount + v.DeckCount == 124, "Card conservation");
        Require(v.DeckCount >= 10, "Deck lower bound");
        foreach (var p in v.Players)
        {
            Require(p.Hand.Count == 5 || p.Hand.Count == 6, "Hand limit");
            if (p.WaitingForEnd) Require(p.Hand.Count == 6, "Waiting hand");
            int expected = v.Territories.Count(t => t.IsClosed && t.Winners.Contains(p.Id));
            Require(p.Score == expected, "Exactly one point per won territory");
        }
        foreach (var t in v.Territories)
        {
            Require(t.Formations.All(f => f.Cards.Count <= 4), "Row limit");
            Require(t.IsClosed == t.Formations.All(f => f.Cards.Count == 4), "Closure");
        }
    }
    public static int Main()
    {
        try
        {
            Check("deck: 124 unique / 114 orcs / 10 weapons; all mask frequencies", () => {
                var cards = CardCatalog.CreateStandardDeck();
                Require(cards.Count == 124 && cards.Select(c => c.Id).Distinct().Count() == 124, "Catalog");
                Require(cards.Count(c => c.Kind == CardKind.Orc) == 112 && cards.Count(c => c.Kind == CardKind.Twins) == 2, "Orcs");
                for (int mask = 1; mask <= 31; mask++) { int bits = Convert.ToString(mask, 2).Count(x => x == '1'); Require(cards.Count(c => c.Kind == CardKind.Orc && (int)c.Front == mask) == (bits == 1 ? 8 : bits == 2 ? 4 : 2), "Mask frequency"); }
                for (int r = 0; r < 5; r++) Require(cards.Count(c => c.Weapon == (Trait)(1 << r)) == 2, "Weapon frequency");
            });
            Check("initial deal, open hands, random first player, immutable snapshot", () => {
                var e = new GameEngine(new[] { "A", "B", "C", "D" }, 12); var before = e.GetView();
                Require(before.DeckCount == 103 && before.Players.Sum(p => p.Hand.Count) == 21, "Initial deal");
                Require(before.Players[before.ActivePlayerId].Hand.Count == 6, "First draw");
                string frozen = Fingerprint(before); Require(e.Play(e.LegalMoves()[0]).Success, "Move");
                Require(Fingerprint(before) == frozen, "Snapshot changed"); Conserved(e.GetView());
            });
            Check("invalid player, card, target and side leave all state unchanged", () => {
                var e = new GameEngine(new[] { "A", "B" }, 42); var good = e.LegalMoves()[0]; string before = Fingerprint(e.GetView());
                var invalid = new[] {
                    new PlayCardCommand("a", 0, 100, good.CardId, 0, 1),
                    new PlayCardCommand("b", 0, good.PlayerId, -1, 0, 1),
                    new PlayCardCommand("c", 0, good.PlayerId, good.CardId, 6, 1),
                    new PlayCardCommand("d", 0, good.PlayerId, good.CardId, 0, 9),
                    new PlayCardCommand("e", -1, good.PlayerId, good.CardId, 0, 1)
                };
                foreach (var c in invalid) { Require(!e.Play(c).Success, "Invalid accepted"); Require(Fingerprint(e.GetView()) == before, "Invalid changed state"); }
                Require(!e.Play(null).Success, "Null");
            });
            Check("idempotency, conflicting command IDs, stale version", () => {
                var e = new GameEngine(new[] { "A", "B" }, 4); var c = e.LegalMoves()[0]; var stale = e.LegalMoves()[1];
                Require(e.Play(c).Success, "First delivery"); string before = Fingerprint(e.GetView());
                Require(e.Play(c).Duplicate && Fingerprint(e.GetView()) == before, "Duplicate applied");
                Require(e.Play(new PlayCardCommand(c.CommandId, c.ExpectedVersion, c.PlayerId, c.CardId, (c.TerritoryId + 1) % 5, c.Side)).Error == MoveError.CommandIdConflict, "Conflict");
                Require(e.Play(stale).Error == MoveError.StaleVersion && Fingerprint(e.GetView()) == before, "Stale");
            });
            Check("twins require side; chosen side is frozen on the territory", () => {
                var s = Fixture(); var c = new Card(fixtureId++, CardKind.Twins, (Trait)28, (Trait)7, Trait.None); s.Players[0].Hand.Add(c); var e = new GameEngine(s);
                Require(e.Play(Command(e, c, 0, 0)).Error == MoveError.InvalidSide, "Missing side");
                Require(e.Play(Command(e, c, 0, 2)).Success, "Twin play");
                var placed = e.GetView().Territories[0].Formations[0].Cards[0]; Require(placed.Side == 2 && placed.Traits == (Trait)7, "Twin traits");
            });
            Check("full own row rejects orcs without consuming turn", () => {
                var s = Fixture(); Fill(s.Territories[0], 0, 4, Trait.Tochily); var e = new GameEngine(s); string before = Fingerprint(e.GetView());
                Require(e.Play(Command(e, s.Players[0].Hand.Cards[0], 0)).Error == MoveError.TerritoryFull, "Fifth orc");
                Require(Fingerprint(e.GetView()) == before, "Full row mutation");
            });
            Check("weapons work after all 20 orcs, even on own full row", () => {
                var s = Fixture(); foreach (var t in s.Territories) Fill(t, 0, 4, Trait.Tochily);
                Card c = Weapon(Trait.Tochily); s.Players[0].Hand.Add(c); var e = new GameEngine(s);
                Require(e.Play(Command(e, c, 0, 0)).Success, "Weapon after 20");
                Require(e.GetView().Territories[0].Formations[0].Cards.Count == 4 && e.GetView().DiscardCount == 1, "Weapon occupied slot");
            });
            Check("repeated weapon consumes a separate card; future orcs stay disabled", () => {
                var s = Fixture(); s.Territories[0].Disabled = Trait.Tochily; Card c = Weapon(Trait.Tochily); s.Players[0].Hand.Add(c);
                var e = new GameEngine(s); Require(e.Play(Command(e, c, 0, 0)).Success, "Repeat weapon");
                Require(e.Play(Command(e, s.Players[1].Hand.Cards[0], 0)).Success, "Future orc");
                Require(e.GetView().Territories[0].Formations[1].Profile.Counts[0] == 0, "Future trait not disabled");
            });
            Check("full profile: combination count before rank, rank before lower group", () => {
                Func<Trait[], CombinationProfile> profile = masks => new CombinationProfile(masks.Select(m => new PlacedOrc(Orc(m), 1)), Trait.None);
                var twoLow = profile(new[] { (Trait)3, (Trait)3 }); var oneHigh = profile(new[] { Trait.Aaaaaa, Trait.Aaaaaa });
                Require(twoLow.CompareTo(oneHigh) > 0, "Two pairs must beat one pair");
                var lowQuad = profile(new[] { Trait.Tochily, Trait.Tochily, Trait.Tochily, Trait.Tochily });
                var highTriple = profile(new[] { (Trait)30, (Trait)30, (Trait)30 });
                Require(lowQuad.CompareTo(highTriple) > 0, "Quad beats triples");
                Require(oneHigh.CompareTo(profile(new[] { Trait.Krushily, Trait.Krushily })) > 0, "Rank");
                Require(profile(new[] { (Trait)17, (Trait)16 }).CompareTo(profile(new[] { (Trait)16, (Trait)16 })) > 0, "Single tiebreak");
            });
            Check("only maximum profiles score; equal maximums all score", () => {
                var s = Fixture(3); Fill(s.Territories[0], 0, 3, Trait.Tochily); Fill(s.Territories[0], 1, 4, Trait.Tochily); Fill(s.Territories[0], 2, 4, Trait.None);
                var e = new GameEngine(s); Require(e.Play(Command(e, s.Players[0].Hand.Cards[0], 0)).Success, "Close"); var v = e.GetView();
                Require(v.Territories[0].IsClosed && v.Territories[0].Winners.SequenceEqual(new[] { 0, 1 }), "Winners");
                Require(v.Players[0].Score == 1 && v.Players[1].Score == 1 && v.Players[2].Score == 0, "Scores");
                Require(e.CanPlay(v.ActivePlayerId, v.Players[v.ActivePlayerId].Hand[0].Id, 0, 1) == MoveError.TerritoryClosed, "Closed target");
            });
            Check("no legal moves: retain six, skip further draws, retain scoring eligibility", () => {
                var s = Fixture(); foreach (var t in s.Territories) Fill(t, 1, 4, Trait.Tochily);
                var e = new GameEngine(s); Require(e.Play(Command(e, s.Players[0].Hand.Cards[0], 0)).Success, "First"); var v = e.GetView();
                Require(v.ActivePlayerId == 0 && v.Players[1].WaitingForEnd && v.Players[1].Hand.Count == 6, "Waiting");
                var waitingCards = v.Players[1].Hand.Select(c => c.Id).ToArray();
                for (int i = 0; i < 3; i++) Require(e.Play(Command(e, s.Players[0].Hand.Cards[0], 0)).Success, "Repeated turn");
                v = e.GetView(); Require(v.Players[1].Hand.Select(c => c.Id).SequenceEqual(waitingCards), "Redrawn for waiting player");
                Require(v.Players[1].Score == 1, "Waiting player lost points");
            });
            Check("all final maximums win together; no strongest-combination tiebreak", () => {
                var s = Fixture(3); s.Players[0].Score = 2; s.Players[1].Score = 3; s.Players[2].Score = 0;
                for (int t = 1; t < 5; t++) s.Territories[t].IsClosed = true;
                Fill(s.Territories[0], 0, 3, Trait.Tochily); Fill(s.Territories[0], 1, 4, Trait.None); Fill(s.Territories[0], 2, 4, Trait.None);
                var e = new GameEngine(s); var c = Command(e, s.Players[0].Hand.Cards[0], 0); Require(e.Play(c).Success, "Final move"); var v = e.GetView();
                Require(v.Finished && v.ActivePlayerId == -1 && v.Winners.SequenceEqual(new[] { 0, 1 }), "Shared victory");
                Require(e.Play(c).Duplicate, "Retry after finish");
            });
            Check("same seed + commands reproduce the same match", () => {
                var a = new GameEngine(new[] { "A", "B", "C" }, 99); var b = new GameEngine(new[] { "A", "B", "C" }, 99);
                for (int i = 0; i < 40; i++) { Require(Fingerprint(a.GetView()) == Fingerprint(b.GetView()), "Replay diverged"); var c = a.LegalMoves()[i % a.LegalMoves().Count]; Require(a.Play(c).Success && b.Play(c).Success, "Replay command"); }
            });
            Check("local session emits one snapshot for each accepted unique move", () => {
                var s = new LocalMatchSession(new[] { "A", "B" }, 5); int events = 0; s.Changed += v => events++;
                var c = s.LegalMoves()[0]; s.Submit(c); s.Submit(c); Require(events == 1, "Duplicate event");
            });
            Check("900 complete games (2/3/4 players): conservation, turn progress, scores, deck bound", () => {
                for (int count = 2; count <= 4; count++)
                for (int seed = 1; seed <= 300; seed++)
                {
                    var names = Enumerable.Range(0, count).Select(i => "Player " + i).ToArray();
                    var e = new GameEngine(names, seed); var random = new Random(seed); int turns = 0;
                    while (!e.GetView().Finished)
                    {
                        MatchView before = e.GetView(); Conserved(before); var moves = e.LegalMoves(); Require(moves.Count > 0, "Deadlock");
                        Require(e.Play(moves[random.Next(moves.Count)]).Success, "Legal move rejected");
                        Require(++turns <= count * 20 + 10, "Unbounded game");
                    }
                    MatchView final = e.GetView(); Conserved(final);
                    Require(final.Territories.All(t => t.IsClosed), "Unclosed territory");
                    int maximum = final.Players.Max(p => p.Score);
                    Require(final.Winners.SequenceEqual(final.Players.Where(p => p.Score == maximum).Select(p => p.Id)), "Final winners");
                }
            });
            RunOfflineChecks();
            RunHistoryChecks();
            Console.WriteLine("SUCCESS: " + passed + " checks; 1080 full simulations (900 random + 180 tactical/mixed)."); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

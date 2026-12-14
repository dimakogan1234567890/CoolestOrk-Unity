using System;
using System.Linq;
using CoolestOrc.Core;

internal static partial class CoreChecks
{
    private static string TurnFingerprint(LocalMatchSession session)
    {
        return string.Join(";", session.TurnHistory.Select(t => t.Number + "/" + t.PlayerId + "/" + t.Card.Id + "/"
            + t.Side + "/" + t.TerritoryId + "/" + t.RepeatedWeapon + "/" + t.ClosedTerritory + "/" + t.FinishedMatch
            + "/" + string.Join(",", t.TerritoryWinners) + "/" + string.Join(",", t.NewlyWaitingPlayers)).ToArray());
    }

    private static void RunHistoryChecks()
    {
        Check("history: accepted moves only; events see records; snapshots remain frozen", () => {
            var session = new LocalMatchSession(new[] { "A", "B" }, 42);
            Require(session.LastTurn == null && session.TurnHistory.Count == 0, "Initial history");
            int events = 0;
            session.Changed += view => {
                events++;
                Require(session.LastTurn.Number == view.Version && session.TurnHistory.Count == view.Version, "Event before journal update");
            };
            var move = session.LegalMoves()[0]; var before = session.View;
            Require(session.Submit(move).Success, "First accepted move");
            var frozen = session.TurnHistory; var record = session.LastTurn;
            Require(record.Number == 1 && record.PlayerId == before.ActivePlayerId && record.Card.Id == move.CardId
                && record.Side == move.Side && record.TerritoryId == move.TerritoryId, "Incorrect move details");
            session.Submit(move);
            session.Submit(new PlayCardCommand("stale-history", 0, move.PlayerId, move.CardId, move.TerritoryId, move.Side));
            Require(session.TurnHistory.Count == 1 && events == 1, "Rejected or duplicate move logged");
            session.Submit(session.LegalMoves()[0]);
            Require(frozen.Count == 1 && frozen[0] == record && record.Number == 1, "Published history changed");
        });
        Check("history: repeated weapon and twin sides have correct meaning", () => {
            var state = Fixture(); state.Territories[0].Disabled = Trait.Tochily;
            var weapon = Weapon(Trait.Tochily); state.Players[0].Hand.Add(weapon);
            var engine = new GameEngine(state); var before = engine.GetView(); var move = Command(engine, weapon, 0, 0);
            Require(engine.Play(move).Success, "Weapon play"); var record = new TurnRecord(move, before, engine.GetView());
            Require(record.RepeatedWeapon && record.Side == 0 && !record.ClosedTerritory && record.TerritoryWinners.Count == 0, "Weapon details");
            var twin = new Card(fixtureId++, CardKind.Twins, (Trait)28, (Trait)7, Trait.None);
            state.Players[state.ActivePlayerId].Hand.Add(twin); engine = new GameEngine(state);
            before = engine.GetView(); move = Command(engine, twin, 0, 2); Require(engine.Play(move).Success, "Twin play");
            record = new TurnRecord(move, before, engine.GetView());
            Require(record.Side == 2 && record.Card.TraitsForSide(record.Side) == (Trait)7 && !record.RepeatedWeapon, "Twin details");
        });
        Check("history: closure awards, newly waiting players and final move", () => {
            var state = Fixture(3);
            Fill(state.Territories[0], 0, 3, Trait.Tochily);
            foreach (var territory in state.Territories) Fill(territory, 1, 4, Trait.Tochily);
            Fill(state.Territories[0], 2, 4, Trait.None);
            var engine = new GameEngine(state); var before = engine.GetView(); var move = Command(engine, state.Players[0].Hand.Cards[0], 0);
            Require(engine.Play(move).Success, "Closing move"); var record = new TurnRecord(move, before, engine.GetView());
            Require(record.ClosedTerritory && record.TerritoryWinners.SequenceEqual(new[] { 0, 1 }), "Shared award details");
            Require(record.NewlyWaitingPlayers.SequenceEqual(new[] { 1 }) && !record.FinishedMatch, "Waiting details");
            state = Fixture();
            for (int t = 1; t < 5; t++) state.Territories[t].IsClosed = true;
            Fill(state.Territories[0], 0, 3, Trait.Tochily); Fill(state.Territories[0], 1, 4, Trait.None);
            engine = new GameEngine(state); before = engine.GetView(); move = Command(engine, state.Players[0].Hand.Cards[0], 0);
            Require(engine.Play(move).Success, "Final move"); record = new TurnRecord(move, before, engine.GetView());
            Require(record.FinishedMatch && record.ClosedTerritory && record.TerritoryWinners.SequenceEqual(new[] { 0 }), "Final details");
        });
    }
}

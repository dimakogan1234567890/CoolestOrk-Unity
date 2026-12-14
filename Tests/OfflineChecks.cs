using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CoolestOrc.Core;
using CoolestOrc.Storage;

internal static partial class CoreChecks
{
    private static void Reject(Action action)
    {
        try { action(); }
        catch (Exception error) { if (MatchSaveStore.ExpectedFailure(error)) return; throw; }
        throw new Exception("Invalid saved data was accepted");
    }
    private static byte[] Sign(byte[] bytes)
    {
        using (var sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(bytes, 0, bytes.Length - 32);
            Buffer.BlockCopy(hash, 0, bytes, bytes.Length - 32, 32); return bytes;
        }
    }
    private static void RunOfflineChecks()
    {
        Check("save: initial deal, modes, Unicode names and archive isolation", () => {
            foreach (bool bots in new[] { false, true })
            {
                var session = new LocalMatchSession(new[] { "Дима", "Орк АААААА", "Bot" }, -32455);
                MatchArchive archive = session.ExportArchive();
                var loaded = MatchSaveStore.Decode(MatchSaveStore.Encode(archive, bots));
                Require(loaded.UseBots == bots && !loaded.RecoveredBackup, "Mode changed");
                Require(Fingerprint(loaded.Session.View) == Fingerprint(session.View), "Initial state changed");
                Require(loaded.Session.View.Players.Select(p => p.Name).SequenceEqual(session.View.Players.Select(p => p.Name)), "Names changed");
                session.Submit(session.LegalMoves()[0]);
                Require(archive.Commands.Count == 0, "Archive changed after export");
            }
        });
        Check("save: replay preserves retry protection; rejected and duplicate moves are not saved", () => {
            var session = new LocalMatchSession(new[] { "A", "B" }, 33);
            var command = session.LegalMoves()[0]; session.Submit(command); session.Submit(command);
            var stale = new PlayCardCommand("stale", 0, 0, 0, 0, 1); session.Submit(stale);
            Require(session.ExportArchive().Commands.Count == 1, "Wrong history length");
            var loaded = LocalMatchSession.Restore(session.ExportArchive()); string before = Fingerprint(loaded.View);
            Require(loaded.Submit(command).Duplicate && before == Fingerprint(loaded.View), "Replay forgot retry ID");
            Require(loaded.Submit(stale).Error == MoveError.StaleVersion, "Replay forgot version");
            Reject(() => LocalMatchSession.Restore(new MatchArchive(1, 33, new[] { "A", "B" }, new[] { command, command })));
            Reject(() => LocalMatchSession.Restore(new MatchArchive(2, 33, new[] { "A", "B" }, new PlayCardCommand[0])));
        });
        Check("save: reject corrupt, truncated, oversized, unknown-format and invalid-history files", () => {
            var session = new LocalMatchSession(new[] { "A", "B" }, 56); session.Submit(session.LegalMoves()[0]);
            byte[] valid = MatchSaveStore.Encode(session.ExportArchive(), true);
            byte[] corrupt = (byte[])valid.Clone(); corrupt[20] ^= 4; Reject(() => MatchSaveStore.Decode(corrupt));
            Reject(() => MatchSaveStore.Decode(valid.Take(valid.Length - 5).ToArray()));
            Reject(() => MatchSaveStore.Decode(new byte[32769]));
            byte[] format = (byte[])valid.Clone(); format[4] = 99; Reject(() => MatchSaveStore.Decode(Sign(format)));
            byte[] rules = (byte[])valid.Clone(); rules[8] = 99; Reject(() => MatchSaveStore.Decode(Sign(rules)));
            byte[] mode = (byte[])valid.Clone(); mode[12] = 2; Reject(() => MatchSaveStore.Decode(Sign(mode)));
            byte[] version = (byte[])valid.Clone(); version[version.Length - 32 - 20] = 99;
            Reject(() => MatchSaveStore.Decode(Sign(version)));
            byte[] extra = new byte[valid.Length + 1]; Buffer.BlockCopy(valid, 0, extra, 0, valid.Length - 32);
            Reject(() => MatchSaveStore.Decode(Sign(extra)));
        });
        Check("save files: replace, backup recovery, absent and unreadable saves, failed write", () => {
            string directory = Path.Combine(Path.GetTempPath(), "OrcsSaveChecks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory); string path = Path.Combine(directory, "match.orcs");
            try
            {
                var store = new MatchSaveStore(path); Require(store.Load() == null, "Missing save should be empty");
                var session = new LocalMatchSession(new[] { "A", "B" }, 77);
                string initial = Fingerprint(session.View); store.Save(session, false);
                session.Submit(session.LegalMoves()[0]); store.Save(session, true);
                Require(store.Load().UseBots && Fingerprint(store.Load().Session.View) == Fingerprint(session.View), "File round trip");
                session.Submit(session.LegalMoves()[0]);
                using (var locked = new FileStream(path + ".tmp", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                    Reject(() => store.Save(session, true));
                Require(store.Load().Session.View.Version == 1, "Failed write lost committed save");
                File.WriteAllText(path, "damaged"); var recovered = store.Load();
                Require(recovered.RecoveredBackup && !recovered.UseBots && Fingerprint(recovered.Session.View) == initial, "Backup recovery");
                store.Save(recovered.Session, recovered.UseBots);
                Require(!store.Load().RecoveredBackup, "Repair did not replace primary");
                store.Save(session, true); File.Delete(path);
                Require(store.Load().RecoveredBackup, "Missing primary recovery");
                File.WriteAllText(path + ".bak", "damaged"); Reject(() => store.Load());
            }
            finally { foreach (string file in Directory.GetFiles(directory)) File.Delete(file); Directory.Delete(directory); }
        });
        Check("bot: take a winning closure, choose the useful twin side, do not mutate view", () => {
            var state = Fixture(); Fill(state.Territories[0], 0, 3, Trait.Aaaaaa); Fill(state.Territories[0], 1, 4, Trait.Krushily);
            var twin = new Card(fixtureId++, CardKind.Twins, (Trait)28, (Trait)7, Trait.None); state.Players[0].Hand.Add(twin);
            var engine = new GameEngine(state); var bot = new TacticalBot(); var view = engine.GetView(); string before = Fingerprint(view);
            var legal = engine.LegalMoves(); var move = bot.ChooseMove(view, legal);
            Require(move.TerritoryId == 0 && move.CardId == twin.Id && move.Side == 1, "Bot missed the winning twin side");
            Require(Fingerprint(view) == before, "Bot mutated view");
            Require(bot.ChooseMove(view, legal) == move, "Bot is not deterministic");
            Require(engine.Play(move).Success && engine.GetView().Players[0].Score == 1, "Winning move failed");
        });
        Check("bot: useful weapon after 20 orcs; repeated weapon remains playable", () => {
            var state = Fixture(); foreach (var t in state.Territories) Fill(t, 0, 4, Trait.Tochily);
            Fill(state.Territories[0], 1, 3, Trait.Aaaaaa);
            var weapon = Weapon(Trait.Aaaaaa); state.Players[0].Hand.Add(weapon);
            var engine = new GameEngine(state); var bot = new TacticalBot();
            var move = bot.ChooseMove(engine.GetView(), engine.LegalMoves());
            Require(move.CardId == weapon.Id && move.TerritoryId == 0 && move.Side == 0, "Bot missed useful weapon");
            foreach (var t in state.Territories) t.Disabled |= Trait.Aaaaaa;
            move = bot.ChooseMove(engine.GetView(), engine.LegalMoves());
            Require(move != null && engine.Play(move).Success, "Bot illegally skipped a repeated weapon");
        });
        Check("180 tactical/mixed full games: legal moves, restore during play, same future draws and final results", () => {
            int botWins = 0; int opponentsWin = 0;
            for (int count = 2; count <= 4; count++)
            for (int seed = 1; seed <= 60; seed++)
            {
                var names = Enumerable.Range(0, count).Select(i => "Игрок " + i).ToArray();
                var session = new LocalMatchSession(names, seed * 131); var bot = new TacticalBot(); var random = new Random(seed);
                int botPlayer = seed % count;
                while (!session.View.Finished)
                {
                    string before = Fingerprint(session.View); var legal = session.LegalMoves();
                    var move = session.View.ActivePlayerId == botPlayer ? bot.ChooseMove(session.View, legal) : legal[random.Next(legal.Count)];
                    Require(before == Fingerprint(session.View), "Decision changed state");
                    Require(session.Submit(move).Success, "Bot selected an illegal move"); Conserved(session.View);
                    Require(session.TurnHistory.Count == session.View.Version && session.LastTurn.Number == session.View.Version, "Missing journal entry");
                    Require(session.View.Version <= count * 20 + 10, "Game did not finish");
                    if (session.View.Version % 13 == 0)
                    {
                        var restored = MatchSaveStore.Decode(MatchSaveStore.Encode(session.ExportArchive(), true)).Session;
                        Require(Fingerprint(restored.View) == Fingerprint(session.View), "Mid-game replay changed state");
                        Require(TurnFingerprint(restored) == TurnFingerprint(session), "Mid-game replay changed history");
                        if (!session.View.Finished)
                        {
                            var next = session.LegalMoves()[0]; session.Submit(next); restored.Submit(next);
                            Require(Fingerprint(restored.View) == Fingerprint(session.View), "Future draw changed");
                        }
                        session = restored;
                    }
                }
                var final = MatchSaveStore.Decode(MatchSaveStore.Encode(session.ExportArchive(), true)).Session;
                Require(Fingerprint(final.View) == Fingerprint(session.View), "Restored result changed");
                Require(TurnFingerprint(final) == TurnFingerprint(session), "Restored final history changed");
                Require(final.TurnHistory.Count(t => t.ClosedTerritory) == 5 && final.LastTurn.FinishedMatch, "Closure/final journal entries");
                foreach (var player in final.View.Players)
                    Require(final.TurnHistory.Count(t => t.TerritoryWinners.Contains(player.Id)) == player.Score, "Journal awards do not match score");
                Require(bot.ChooseMove(final.View, final.LegalMoves()) == null, "Bot played after finish");
                if (final.View.Winners.Contains(botPlayer)) botWins++;
                if (final.View.Winners.Any(p => p != botPlayer)) opponentsWin++;
            }
            Console.WriteLine("INFO mixed simulation winners (shared wins count for both): tactical=" + botWins + "/180; any random opponent=" + opponentsWin + "/180");
        });
    }
}

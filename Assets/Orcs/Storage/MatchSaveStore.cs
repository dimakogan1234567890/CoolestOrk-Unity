using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CoolestOrc.Core;

namespace CoolestOrc.Storage
{
    public sealed class LoadedMatch
    {
        public LocalMatchSession Session { get; private set; }
        public bool UseBots { get; private set; }
        public bool RecoveredBackup { get; internal set; }
        internal LoadedMatch(LocalMatchSession session, bool useBots) { Session = session; UseBots = useBots; }
    }

    public sealed class MatchSaveStore
    {
        private const int FormatVersion = 1;
        private const int MaxBytes = 32768;
        private readonly string path;
        public MatchSaveStore(string path) { this.path = Path.GetFullPath(path); }

        public void Save(LocalMatchSession session, bool useBots)
        {
            byte[] bytes = Encode(session.ExportArchive(), useBots);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            // Write in the same directory so replacement stays on the same filesystem.
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
            // Preserve the previously committed save. A failed replacement leaves it intact.
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }

        public LoadedMatch Load()
        {
            if (!File.Exists(path) && !File.Exists(path + ".bak")) return null;
            Exception original = null;
            try { if (File.Exists(path)) return Read(path); }
            catch (Exception error) { if (!ExpectedFailure(error)) throw; original = error; }
            try
            {
                if (File.Exists(path + ".bak"))
                { LoadedMatch backup = Read(path + ".bak"); backup.RecoveredBackup = true; return backup; }
            }
            catch (Exception error) { if (!ExpectedFailure(error)) throw; if (original == null) original = error; }
            throw new InvalidDataException("No valid saved match is available.", original);
        }

        public static bool ExpectedFailure(Exception error)
        { return error is IOException || error is InvalidDataException || error is UnauthorizedAccessException || error is ArgumentException || error is FormatException || error is NotSupportedException; }

        private static LoadedMatch Read(string file)
        {
            if (new FileInfo(file).Length > MaxBytes) throw new InvalidDataException("Save is too large.");
            return Decode(File.ReadAllBytes(file));
        }

        public static byte[] Encode(MatchArchive archive, bool useBots)
        {
            // Validate before replacing a working save. Replay also checks side choices and draw order.
            LocalMatchSession.Restore(archive);
            byte[] payload;
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, Encoding.UTF8))
                {
                    writer.Write(0x4f524353); writer.Write(FormatVersion); writer.Write(archive.RulesVersion);
                    writer.Write(useBots); writer.Write(archive.Seed); writer.Write(archive.PlayerNames.Count);
                    foreach (string name in archive.PlayerNames) writer.Write(name);
                    writer.Write(archive.Commands.Count);
                    foreach (PlayCardCommand command in archive.Commands)
                    {
                        writer.Write(command.CommandId); writer.Write(command.ExpectedVersion); writer.Write(command.PlayerId);
                        writer.Write(command.CardId); writer.Write(command.TerritoryId); writer.Write(command.Side);
                    }
                    writer.Flush(); payload = stream.ToArray();
                }
            }
            byte[] digest;
            using (var sha = SHA256.Create()) digest = sha.ComputeHash(payload);
            var output = new byte[payload.Length + digest.Length];
            Buffer.BlockCopy(payload, 0, output, 0, payload.Length); Buffer.BlockCopy(digest, 0, output, payload.Length, digest.Length);
            if (output.Length > MaxBytes) throw new InvalidDataException("Save is too large.");
            return output;
        }

        public static LoadedMatch Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 54 || bytes.Length > MaxBytes) throw new InvalidDataException("Invalid save length.");
            int length = bytes.Length - 32;
            byte[] digest;
            using (var sha = SHA256.Create()) digest = sha.ComputeHash(bytes, 0, length);
            for (int i = 0; i < digest.Length; i++)
                if (digest[i] != bytes[length + i]) throw new InvalidDataException("Save checksum mismatch.");
            using (var stream = new MemoryStream(bytes, 0, length, false))
            using (var reader = new BinaryReader(stream, Encoding.UTF8))
            {
                if (reader.ReadInt32() != 0x4f524353 || reader.ReadInt32() != FormatVersion)
                    throw new InvalidDataException("Unsupported save format.");
                int rules = reader.ReadInt32();
                byte bots = reader.ReadByte(); if (bots > 1) throw new InvalidDataException("Invalid match mode.");
                int seed = reader.ReadInt32(); int count = reader.ReadInt32();
                if (count < 2 || count > 4) throw new InvalidDataException("Invalid player count.");
                var names = new List<string>();
                for (int p = 0; p < count; p++) names.Add(reader.ReadString());
                int moves = reader.ReadInt32();
                if (moves < 0 || moves > 90) throw new InvalidDataException("Invalid move count.");
                var commands = new List<PlayCardCommand>();
                for (int i = 0; i < moves; i++)
                    commands.Add(new PlayCardCommand(reader.ReadString(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()));
                if (stream.Position != length) throw new InvalidDataException("Unexpected trailing data.");
                return new LoadedMatch(LocalMatchSession.Restore(new MatchArchive(rules, seed, names, commands)), bots == 1);
            }
        }
    }
}

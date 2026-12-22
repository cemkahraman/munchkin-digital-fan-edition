using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Data
{
    /// <summary>Bounded, atomically replaced saves under an injected absolute root.</summary>
    public sealed class AtomicFileSaveRepository : ISaveRepository
    {
        private readonly string _root;
        private readonly object _gate = new object();

        public AtomicFileSaveRepository(string root)
        {
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new ArgumentException("An absolute save root is required.", nameof(root));
            _root = Path.GetFullPath(root);
            Directory.CreateDirectory(_root);
        }

        public void CommitAtomic(string matchHexId, int turnNumber, ReadOnlySpan<byte> envelopeBytes)
        {
            string directory = MatchDirectory(matchHexId);
            string path = SavePath(directory, turnNumber);
            if (!EncryptedSaveSnapshotCodec.TryReadHeader(envelopeBytes, out SaveHeaderMetadata header) ||
                header.MatchId.ToString("N") != matchHexId || header.TurnNumber != turnNumber)
                throw new InvalidDataException("Save envelope does not match its destination.");
            byte[] bytes = envelopeBytes.ToArray();
            lock (_gate)
            {
                Directory.CreateDirectory(directory);
                CheckDirectory(directory);
                using (AcquireWriter(directory))
                {
                    Retry(() => Write(path, bytes));
                    foreach (var old in Directory.GetFiles(directory, "Turn_*.sav")
                        .Select(file => new { Path = file, Turn = ParseTurn(file) })
                        .Where(file => file.Turn > 0).OrderByDescending(file => file.Turn).Skip(3))
                        File.Delete(old.Path);
                    Directory.SetLastWriteTimeUtc(directory, DateTime.UtcNow);
                }
                PruneMatches(directory);
            }
        }

        public IReadOnlyList<SaveHeaderMetadata> ListMatchesAndTurns()
        {
            var entries = new List<SaveHeaderMetadata>();
            lock (_gate)
            {
                foreach (string directory in MatchDirectories())
                {
                    foreach (string file in Directory.GetFiles(directory, "Turn_*.sav"))
                    {
                        try
                        {
                            byte[] envelope = ReadBounded(file);
                            if (EncryptedSaveSnapshotCodec.TryReadHeader(envelope, out SaveHeaderMetadata header) &&
                                "Match_" + header.MatchId.ToString("N") == Path.GetFileName(directory) &&
                                header.TurnNumber == ParseTurn(file))
                                entries.Add(header);
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                }
            }
            return entries.OrderByDescending(entry => entry.SavedUtcUnixSeconds)
                .ThenByDescending(entry => entry.TurnNumber).ToArray();
        }

        public byte[] ReadEnvelope(string matchHexId, int turnNumber)
        {
            lock (_gate)
                return ReadBounded(SavePath(MatchDirectory(matchHexId), turnNumber));
        }

        public void CleanupOrphanedTempFiles()
        {
            lock (_gate)
            {
                foreach (string directory in MatchDirectories())
                {
                    using (AcquireWriter(directory))
                    {
                        foreach (string file in Directory.GetFiles(directory, "Turn_*.sav.tmp"))
                            File.Delete(file);
                        foreach (string backup in Directory.GetFiles(directory, "Turn_*.sav.bak"))
                        {
                            string target = backup.Substring(0, backup.Length - 4);
                            if (!File.Exists(target))
                                File.Move(backup, target);
                            else
                                File.Delete(backup);
                        }
                    }
                }
            }
        }

        private string MatchDirectory(string matchHexId)
        {
            if (matchHexId == null || matchHexId.Length != 32 ||
                !Guid.TryParseExact(matchHexId, "N", out Guid match) || match == Guid.Empty ||
                match.ToString("N") != matchHexId)
                throw new ArgumentException("Invalid match identifier.", nameof(matchHexId));
            string directory = Path.GetFullPath(Path.Combine(_root, "Match_" + matchHexId));
            if (!directory.StartsWith(_root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Save path escapes its root.");
            CheckDirectory(directory);
            return directory;
        }

        private IEnumerable<string> MatchDirectories() => Directory.GetDirectories(_root, "Match_*")
            .Where(directory => Guid.TryParseExact(Path.GetFileName(directory).Substring(6), "N", out _))
            .Where(directory => (File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0);

        private static string SavePath(string directory, int turn)
        {
            if (turn < 1 || turn == int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(turn));
            return Path.Combine(directory, "Turn_" + turn.ToString("D4", CultureInfo.InvariantCulture) + ".sav");
        }

        private static int ParseTurn(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            return name.StartsWith("Turn_", StringComparison.Ordinal) &&
                int.TryParse(name.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out int turn) ? turn : 0;
        }

        private static void CheckDirectory(string directory)
        {
            if (Directory.Exists(directory) && (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Save directories cannot be reparse points.");
        }

        private static byte[] ReadBounded(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > EncryptedSaveSnapshotCodec.MaxEnvelopeBytes)
                throw new InvalidDataException("Save file exceeds the disk limit.");
            var bytes = new byte[(int)stream.Length];
            int position = 0;
            while (position < bytes.Length)
            {
                int read = stream.Read(bytes, position, bytes.Length - position);
                if (read == 0)
                    throw new EndOfStreamException();
                position += read;
            }
            return bytes;
        }

        private static void Write(string path, byte[] bytes)
        {
            string temporary = path + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path))
            {
                File.Replace(temporary, path, path + ".bak", true);
                File.Delete(path + ".bak");
            }
            else
                File.Move(temporary, path);
        }

        private static FileStream AcquireWriter(string directory)
        {
            FileStream stream = null;
            Retry(() => stream = new FileStream(Path.Combine(directory, ".writer.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None));
            return stream;
        }

        private static void Retry(Action action)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    action();
                    return;
                }
                catch (IOException) when (attempt < 4) { Thread.Sleep(25 << attempt); }
                catch (UnauthorizedAccessException) when (attempt < 4) { Thread.Sleep(25 << attempt); }
            }
        }

        private void PruneMatches(string current)
        {
            foreach (string directory in MatchDirectories().OrderByDescending(Directory.GetLastWriteTimeUtc).Skip(20))
            {
                if (directory == current)
                    continue;
                using (AcquireWriter(directory))
                {
                    foreach (string file in Directory.GetFiles(directory, "Turn_*.sav"))
                        File.Delete(file);
                }
                string lockFile = Path.Combine(directory, ".writer.lock");
                File.Delete(lockFile);
                if (!Directory.EnumerateFileSystemEntries(directory).Any())
                    Directory.Delete(directory);
            }
        }
    }
}

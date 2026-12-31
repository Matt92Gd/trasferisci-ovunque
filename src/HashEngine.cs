using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace TrasferisciOvunque
{
    public enum HashKind
    {
        Xxh64 = 0,
        Sha256 = 1
    }

    public interface IStreamingHasher : IDisposable
    {
        HashKind Kind { get; }
        void Update(byte[] buffer, int offset, int count);
        string FinalizeHex();
    }

    /// <summary>
    /// Implementazione pura C# 5 di xxHash64 (conforme ai vettori ufficiali Cyan4973/xxHash).
    /// Molto veloce su CPU standard senza dipendenze esterne.
    /// </summary>
    public sealed class Xxh64Hasher : IStreamingHasher
    {
        private const ulong Prime1 = 11400714785074694791UL;
        private const ulong Prime2 = 14029467366897019727UL;
        private const ulong Prime3 = 1609587929392839161UL;
        private const ulong Prime4 = 9650029242287828579UL;
        private const ulong Prime5 = 2870177450012600261UL;

        private readonly ulong _seed;
        private ulong _v1;
        private ulong _v2;
        private ulong _v3;
        private ulong _v4;
        private ulong _totalLen;
        private readonly byte[] _mem = new byte[32];
        private int _memSize;

        public HashKind Kind { get { return HashKind.Xxh64; } }

        public Xxh64Hasher(ulong seed)
        {
            _seed = seed;
            Reset();
        }

        public Xxh64Hasher() : this(0UL) { }

        public void Reset()
        {
            unchecked
            {
                _v1 = _seed + Prime1 + Prime2;
                _v2 = _seed + Prime2;
                _v3 = _seed;
                _v4 = _seed - Prime1;
            }
            _totalLen = 0;
            _memSize = 0;
        }

        public void Update(byte[] buffer, int offset, int count)
        {
            if (buffer == null || count <= 0) return;
            unchecked
            {
                _totalLen += (ulong)count;
                int p = offset;
                int end = offset + count;

                if (_memSize + count < 32)
                {
                    Buffer.BlockCopy(buffer, p, _mem, _memSize, count);
                    _memSize += count;
                    return;
                }

                if (_memSize > 0)
                {
                    int fill = 32 - _memSize;
                    Buffer.BlockCopy(buffer, p, _mem, _memSize, fill);
                    ProcessStripe(_mem, 0);
                    p += fill;
                    _memSize = 0;
                }

                int limit = end - 32;
                while (p <= limit)
                {
                    ProcessStripe(buffer, p);
                    p += 32;
                }

                if (p < end)
                {
                    _memSize = end - p;
                    Buffer.BlockCopy(buffer, p, _mem, 0, _memSize);
                }
            }
        }

        public ulong Digest()
        {
            unchecked
            {
                ulong h64;
                if (_totalLen >= 32)
                {
                    h64 = RotL(_v1, 1) + RotL(_v2, 7) + RotL(_v3, 12) + RotL(_v4, 18);
                    h64 = MergeRound(h64, _v1);
                    h64 = MergeRound(h64, _v2);
                    h64 = MergeRound(h64, _v3);
                    h64 = MergeRound(h64, _v4);
                }
                else
                {
                    h64 = _seed + Prime5;
                }

                h64 += _totalLen;

                int p = 0;
                int end = _memSize;
                while (p + 8 <= end)
                {
                    ulong k1 = Round(0, ReadUInt64(_mem, p));
                    h64 ^= k1;
                    h64 = RotL(h64, 27) * Prime1 + Prime4;
                    p += 8;
                }

                if (p + 4 <= end)
                {
                    h64 ^= (ulong)ReadUInt32(_mem, p) * Prime1;
                    h64 = RotL(h64, 23) * Prime2 + Prime3;
                    p += 4;
                }

                while (p < end)
                {
                    h64 ^= (ulong)_mem[p] * Prime5;
                    h64 = RotL(h64, 11) * Prime1;
                    p++;
                }

                h64 ^= h64 >> 33;
                h64 *= Prime2;
                h64 ^= h64 >> 29;
                h64 *= Prime3;
                h64 ^= h64 >> 32;
                return h64;
            }
        }

        public string FinalizeHex()
        {
            return Digest().ToString("x16");
        }

        public void Dispose() { }

        private void ProcessStripe(byte[] b, int p)
        {
            unchecked
            {
                _v1 = Round(_v1, ReadUInt64(b, p));
                _v2 = Round(_v2, ReadUInt64(b, p + 8));
                _v3 = Round(_v3, ReadUInt64(b, p + 16));
                _v4 = Round(_v4, ReadUInt64(b, p + 24));
            }
        }

        private static ulong Round(ulong acc, ulong input)
        {
            unchecked
            {
                acc += input * Prime2;
                acc = RotL(acc, 31);
                acc *= Prime1;
                return acc;
            }
        }

        private static ulong MergeRound(ulong acc, ulong val)
        {
            unchecked
            {
                val = Round(0, val);
                acc ^= val;
                acc = acc * Prime1 + Prime4;
                return acc;
            }
        }

        private static ulong RotL(ulong x, int r)
        {
            return (x << r) | (x >> (64 - r));
        }

        private static ulong ReadUInt64(byte[] b, int o)
        {
            return ((ulong)b[o])
                | ((ulong)b[o + 1] << 8)
                | ((ulong)b[o + 2] << 16)
                | ((ulong)b[o + 3] << 24)
                | ((ulong)b[o + 4] << 32)
                | ((ulong)b[o + 5] << 40)
                | ((ulong)b[o + 6] << 48)
                | ((ulong)b[o + 7] << 56);
        }

        private static uint ReadUInt32(byte[] b, int o)
        {
            return ((uint)b[o])
                | ((uint)b[o + 1] << 8)
                | ((uint)b[o + 2] << 16)
                | ((uint)b[o + 3] << 24);
        }
    }

    public sealed class Sha256StreamingHasher : IStreamingHasher
    {
        private readonly SHA256 _sha;

        public HashKind Kind { get { return HashKind.Sha256; } }

        public Sha256StreamingHasher()
        {
            _sha = SHA256.Create();
        }

        public void Update(byte[] buffer, int offset, int count)
        {
            if (buffer == null || count <= 0) return;
            _sha.TransformBlock(buffer, offset, count, null, 0);
        }

        public string FinalizeHex()
        {
            _sha.TransformFinalBlock(new byte[0], 0, 0);
            byte[] h = _sha.Hash;
            StringBuilder sb = new StringBuilder(h.Length * 2);
            for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }

        public void Dispose()
        {
            if (_sha != null) _sha.Dispose();
        }
    }

    public static class HashFactory
    {
        public static IStreamingHasher Create(HashKind kind)
        {
            return kind == HashKind.Sha256 ? (IStreamingHasher)new Sha256StreamingHasher() : new Xxh64Hasher();
        }

        public static string Label(HashKind kind)
        {
            return kind == HashKind.Sha256 ? "SHA-256" : "XXH64";
        }

        public static string Extension(HashKind kind)
        {
            return kind == HashKind.Sha256 ? ".sha256" : ".xxh64";
        }

        public static HashKind Parse(string s)
        {
            if (!string.IsNullOrEmpty(s) && s.IndexOf("256", StringComparison.OrdinalIgnoreCase) >= 0)
                return HashKind.Sha256;
            return HashKind.Xxh64;
        }

        public static string ComputeBytesHex(byte[] data, HashKind kind)
        {
            using (IStreamingHasher h = Create(kind))
            {
                if (data != null && data.Length > 0) h.Update(data, 0, data.Length);
                return h.FinalizeHex();
            }
        }

        public static string ComputeFileHex(string path, HashKind kind, long maxBytes, Func<bool> shouldCancel, Action<long> onProgress)
        {
            byte[] buf = new byte[1 << 20];
            long remaining = maxBytes < 0 ? long.MaxValue : maxBytes;
            using (IStreamingHasher h = Create(kind))
            using (FileStream fs = new FileStream(NativeStorage.LongPath(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, FileOptions.SequentialScan))
            {
                while (remaining > 0)
                {
                    if (shouldCancel != null && shouldCancel()) return null;
                    int toRead = remaining < buf.Length ? (int)remaining : buf.Length;
                    int n = fs.Read(buf, 0, toRead);
                    if (n <= 0) break;
                    h.Update(buf, 0, n);
                    remaining -= n;
                    if (onProgress != null) onProgress(n);
                }
                return h.FinalizeHex();
            }
        }
    }

    public sealed class ChecksumRecord
    {
        public string RelPath { get; set; }
        public string ExpectedHash { get; set; }
        public string ActualHash { get; set; }
        public string Status { get; set; } // OK, MODIFICATO, MANCANTE, ERRORE, GENERATO
        public string Note { get; set; }
        public long Size { get; set; }
    }

    public static class ChecksumManifest
    {
        public static void WriteManifest(string manifestPath, HashKind kind, IEnumerable<KeyValuePair<string, string>> entries)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Trasferisci Ovunque v2 — elenco checksum (" + HashFactory.Label(kind) + ")");
            sb.AppendLine("# Generato: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            foreach (KeyValuePair<string, string> kv in entries)
            {
                if (string.IsNullOrEmpty(kv.Value)) continue;
                string rel = kv.Key.Replace('\\', '/');
                sb.Append(kv.Value).Append("  ").AppendLine(rel);
            }
            NativeStorage.WriteTextAtomic(manifestPath, sb.ToString());
        }

        public static List<ChecksumRecord> ParseManifest(string manifestPath, out HashKind detectedKind)
        {
            detectedKind = manifestPath.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase)
                ? HashKind.Sha256 : HashKind.Xxh64;
            List<ChecksumRecord> list = new List<ChecksumRecord>();
            string[] lines = File.ReadAllLines(NativeStorage.LongPath(manifestPath), Encoding.UTF8);
            bool kindExplicit = false;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#"))
                {
                    if (line.IndexOf("SHA-256", StringComparison.OrdinalIgnoreCase) >= 0) { detectedKind = HashKind.Sha256; kindExplicit = true; }
                    else if (line.IndexOf("XXH64", StringComparison.OrdinalIgnoreCase) >= 0) { detectedKind = HashKind.Xxh64; kindExplicit = true; }
                    continue;
                }

                int sp = line.IndexOf(' ');
                if (sp <= 0) sp = line.IndexOf('\t');
                if (sp <= 0) continue;

                string hash = line.Substring(0, sp).Trim().ToLowerInvariant();
                string rel = line.Substring(sp).Trim();
                if (rel.StartsWith("*")) rel = rel.Substring(1);
                rel = rel.Replace('/', '\\').TrimStart('\\');
                if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(rel)) continue;

                if (!kindExplicit)
                {
                    if (hash.Length == 64) detectedKind = HashKind.Sha256;
                    else if (hash.Length == 16) detectedKind = HashKind.Xxh64;
                }

                ChecksumRecord rec = new ChecksumRecord();
                rec.RelPath = rel;
                rec.ExpectedHash = hash;
                rec.Status = "In attesa";
                list.Add(rec);
            }
            return list;
        }

        public static List<ChecksumRecord> VerifyManifest(
            string manifestPath,
            string baseFolder,
            Func<bool> shouldCancel,
            Action<int, int, string> onFileStart,
            Action<long> onBytes)
        {
            HashKind kind;
            List<ChecksumRecord> records = ParseManifest(manifestPath, out kind);
            string root = string.IsNullOrWhiteSpace(baseFolder) ? Path.GetDirectoryName(manifestPath) : baseFolder;
            int total = records.Count;
            for (int i = 0; i < total; i++)
            {
                if (shouldCancel != null && shouldCancel()) break;
                ChecksumRecord r = records[i];
                if (onFileStart != null) onFileStart(i + 1, total, r.RelPath);
                string full = NativeStorage.CombinePath(root, r.RelPath);
                try
                {
                    FileInfo fi = new FileInfo(NativeStorage.LongPath(full));
                    if (!fi.Exists)
                    {
                        r.Status = "MANCANTE";
                        r.Note = "File non trovato";
                        continue;
                    }
                    r.Size = fi.Length;
                    string actual = HashFactory.ComputeFileHex(full, kind, -1, shouldCancel, onBytes);
                    if (actual == null)
                    {
                        r.Status = "ANNULLATO";
                        break;
                    }
                    r.ActualHash = actual;
                    if (string.Equals(actual, r.ExpectedHash, StringComparison.OrdinalIgnoreCase))
                    {
                        r.Status = "OK";
                        r.Note = "Integro (" + HashFactory.Label(kind) + ")";
                    }
                    else
                    {
                        r.Status = "MODIFICATO";
                        r.Note = "Impronta diversa: file alterato o danneggiato";
                    }
                }
                catch (Exception ex)
                {
                    r.Status = "ERRORE";
                    r.Note = ex.Message;
                }
            }
            return records;
        }

        public static List<ChecksumRecord> GenerateForFolder(
            string folder,
            HashKind kind,
            string outputManifestPath,
            Func<bool> shouldCancel,
            Action<int, int, string> onFileStart,
            Action<long> onBytes)
        {
            List<string> files = new List<string>();
            Stack<string> stack = new Stack<string>();
            stack.Push("");
            while (stack.Count > 0)
            {
                if (shouldCancel != null && shouldCancel()) break;
                string rel = stack.Pop();
                string dir = NativeStorage.CombinePath(folder, rel);
                try
                {
                    foreach (FileSystemInfo f in new DirectoryInfo(NativeStorage.LongPath(dir)).EnumerateFileSystemInfos())
                    {
                        if ((f.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        string childRel = rel.Length == 0 ? f.Name : rel + "\\" + f.Name;
                        if ((f.Attributes & FileAttributes.Directory) != 0)
                        {
                            stack.Push(childRel);
                        }
                        else
                        {
                            if (!string.IsNullOrEmpty(outputManifestPath) &&
                                string.Equals(NativeStorage.CombinePath(folder, childRel), outputManifestPath, StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (f.Name.EndsWith(".trasf.part", StringComparison.OrdinalIgnoreCase) ||
                                f.Name.EndsWith(".trasf.resume", StringComparison.OrdinalIgnoreCase))
                                continue;
                            files.Add(childRel);
                        }
                    }
                }
                catch { }
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);

            List<ChecksumRecord> results = new List<ChecksumRecord>();
            List<KeyValuePair<string, string>> manifestEntries = new List<KeyValuePair<string, string>>();
            int total = files.Count;
            for (int i = 0; i < total; i++)
            {
                if (shouldCancel != null && shouldCancel()) break;
                string rel = files[i];
                if (onFileStart != null) onFileStart(i + 1, total, rel);
                ChecksumRecord r = new ChecksumRecord();
                r.RelPath = rel;
                string full = NativeStorage.CombinePath(folder, rel);
                try
                {
                    FileInfo fi = new FileInfo(NativeStorage.LongPath(full));
                    r.Size = fi.Length;
                    string hex = HashFactory.ComputeFileHex(full, kind, -1, shouldCancel, onBytes);
                    if (hex == null) { r.Status = "ANNULLATO"; results.Add(r); break; }
                    r.ExpectedHash = hex;
                    r.ActualHash = hex;
                    r.Status = "GENERATO";
                    r.Note = HashFactory.Label(kind);
                    manifestEntries.Add(new KeyValuePair<string, string>(rel, hex));
                }
                catch (Exception ex)
                {
                    r.Status = "ERRORE";
                    r.Note = ex.Message;
                }
                results.Add(r);
            }

            if ((shouldCancel == null || !shouldCancel()) && !string.IsNullOrEmpty(outputManifestPath))
            {
                WriteManifest(outputManifestPath, kind, manifestEntries);
            }
            return results;
        }
    }
}

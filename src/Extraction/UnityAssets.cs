// Read-only UnityFS/SerializedFile reader for the installed Unity 2017.4.8f1 assets.
// No bundled game metadata, path IDs or asset bytes. The binary formats are interpreted at runtime.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Globalization;

namespace RecipeViewerNext.Extraction
{
    internal sealed class AssetReader
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        internal readonly byte[] Data;
        internal int Position;
        internal AssetReader(byte[] data, int position = 0)
        {
            if (data == null || position < 0 || position > data.Length) throw Bad("Invalid initial position");
            Data = data; Position = position;
        }
        internal static IOException Bad(string message) { return new IOException("Unity asset: " + message); }
        internal void Need(int bytes)
        {
            if (bytes < 0 || bytes > Data.Length - Position) throw Bad("Truncated byte span");
        }
        internal void Skip(int bytes) { Need(bytes); Position += bytes; }
        internal void Align() { Skip((4 - (Position & 3)) & 3); }
        internal byte[] Bytes(int bytes)
        {
            Need(bytes);
            byte[] output = new byte[bytes];
            Buffer.BlockCopy(Data, Position, output, 0, bytes);
            Position += bytes;
            return output;
        }
        internal byte U8() { Need(1); return Data[Position++]; }
        internal ushort U16()
        {
            Need(2); int p = Position; Position += 2;
            return (ushort)(Data[p] | Data[p + 1] << 8);
        }
        internal uint U32()
        {
            Need(4); int p = Position; Position += 4;
            return (uint)(Data[p] | Data[p + 1] << 8 | Data[p + 2] << 16 | Data[p + 3] << 24);
        }
        internal uint U32BE()
        {
            Need(4); int p = Position; Position += 4;
            return (uint)(Data[p] << 24 | Data[p + 1] << 16 | Data[p + 2] << 8 | Data[p + 3]);
        }
        internal ushort U16BE()
        {
            Need(2); int p = Position; Position += 2;
            return (ushort)(Data[p] << 8 | Data[p + 1]);
        }
        internal ulong U64() { return U32() | ((ulong)U32() << 32); }
        internal ulong U64BE() { return ((ulong)U32BE() << 32) | U32BE(); }
        internal int I32() { return unchecked((int)U32()); }
        internal short I16() { return unchecked((short)U16()); }
        internal long I64() { return unchecked((long)U64()); }
        internal float F32()
        {
            Need(4);
            // Game platform is little-endian. Be explicit for tests on unusual hosts.
            float val;
            if (BitConverter.IsLittleEndian) val = BitConverter.ToSingle(Data, Position);
            else { byte[] tmp = Bytes(4); Array.Reverse(tmp); return BitConverter.ToSingle(tmp, 0); }
            Position += 4; return val;
        }
        internal string CString()
        {
            int i = Array.IndexOf(Data, (byte)0, Position);
            if (i < 0) throw Bad("Unterminated string");
            string s = Utf8.GetString(Data, Position, i - Position);
            Position = i + 1; return s;
        }
        internal string String()
        {
            int n = Length(U32(), "String", 64 * 1024 * 1024);
            Need(n);
            string s = Utf8.GetString(Data, Position, n);
            Position += n; Align(); return s;
        }
        internal long[] Ptr() { return new long[] { I32(), I64() }; }
        internal static int Length(uint n, string what, int max)
        {
            if (n > (uint)max) throw Bad(what + " length out of range");
            return (int)n;
        }
        internal static long Offset(ulong n, string what)
        {
            if (n > long.MaxValue) throw Bad(what + " offset out of range");
            return (long)n;
        }
        internal static long Plus(long a, long b)
        {
            if (a < 0 || b < 0 || a > long.MaxValue - b) throw Bad("Offset overflow");
            return a + b;
        }
    }

    internal sealed class AssetBundleFile
    {
        internal sealed class Block
        {
            internal long Offset, DataOffset;
            internal int Size, Packed, Compression;
        }
        internal sealed class Entry
        {
            internal long Offset, Size;
        }
        internal readonly string Path;
        internal readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        internal readonly List<string> Names = new List<string>();
        private readonly List<Block> blocks = new List<Block>();
        private readonly AssetDatabase database;
        private readonly long total;
        internal static byte[] ReadAt(FileStream file, long offset, int bytes)
        {
            if (offset < 0 || bytes < 0 || offset > file.Length || bytes > file.Length - offset)
                throw AssetReader.Bad("Bundle file span out of range");
            file.Position = offset;
            byte[] result = new byte[bytes];
            int p = 0;
            while (p < bytes)
            {
                int got = file.Read(result, p, bytes - p);
                if (got <= 0) throw AssetReader.Bad("Short bundle read");
                p += got;
            }
            return result;
        }
        internal AssetBundleFile(AssetDatabase db, string path)
        {
            database = db;
            Path = System.IO.Path.GetFullPath(path);
            using (FileStream file = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                AssetReader h = new AssetReader(ReadAt(file, 0, (int)Math.Min(file.Length, 4096)));
                if (h.CString() != "UnityFS" || h.U32BE() != 6) throw AssetReader.Bad("Unsupported bundle format");
                h.CString(); h.CString();
                long size = AssetReader.Offset(h.U64BE(), "Bundle size");
                int packed = AssetReader.Length(h.U32BE(), "Block table packed", 256 * 1024 * 1024);
                int unpacked = AssetReader.Length(h.U32BE(), "Block table", 256 * 1024 * 1024);
                uint flags = h.U32BE();
                if (size < h.Position || size > file.Length || packed > size - h.Position)
                    throw AssetReader.Bad("Invalid bundle header size");
                bool tail = (flags & 128u) != 0;
                long tableStart = tail ? size - packed : h.Position;
                long dataStart = tail ? h.Position : h.Position + (long)packed;
                long dataEnd = tail ? tableStart : size;
                AssetReader r = new AssetReader(Decompress(ReadAt(file, tableStart, packed), unpacked, (int)(flags & 63u)));
                r.Skip(16);
                int count = AssetReader.Length(r.U32BE(), "Block count", 2 * 1024 * 1024);
                long raw = 0, comp = dataStart;
                for (int i = 0; i < count; i++)
                {
                    int u = AssetReader.Length(r.U32BE(), "Block", 256 * 1024 * 1024);
                    int c = AssetReader.Length(r.U32BE(), "Packed block", 256 * 1024 * 1024);
                    int k = r.U16BE() & 63;
                    if (k != 0 && k != 1 && k != 2 && k != 3) throw AssetReader.Bad("Unsupported block compression " + k);
                    if (k == 0 && c != u) throw AssetReader.Bad("Raw block length differs");
                    if (c > dataEnd - comp) throw AssetReader.Bad("Packed block exceeds bundle end");
                    if (u == 0 && c != 0) throw AssetReader.Bad("Invalid empty block");
                    if (u > 0)
                        blocks.Add(new Block { Offset = raw, DataOffset = comp, Size = u, Packed = c, Compression = k });
                    raw = AssetReader.Plus(raw, u); comp = AssetReader.Plus(comp, c);
                }
                total = raw;
                int nodes = AssetReader.Length(r.U32BE(), "Bundle file count", 1000000);
                for (int i = 0; i < nodes; i++)
                {
                    long o = AssetReader.Offset(r.U64BE(), "Entry");
                    long s = AssetReader.Offset(r.U64BE(), "Entry size");
                    r.U32BE(); string name = r.CString();
                    if (name.Length == 0 || o > total || s > total - o || Entries.ContainsKey(name))
                        throw AssetReader.Bad("Invalid or duplicate bundle file entry");
                    Entries.Add(name, new Entry { Offset = o, Size = s }); Names.Add(name);
                }
            }
        }
        internal byte[] Slice(long offset, int size)
        {
            if (offset < 0 || size < 0 || size > 256 * 1024 * 1024 || offset > total || size > total - offset)
                throw AssetReader.Bad("Uncompressed bundle span out of range");
            byte[] output = new byte[size];
            if (size == 0) return output;
            // Find the first overlapping block without scanning the entire block table for each object.
            int lo = 0, hi = blocks.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                Block b = blocks[mid];
                if (b.Offset + b.Size <= offset) lo = mid + 1; else hi = mid;
            }
            int written = 0;
            using (FileStream file = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                for (int i = lo; i < blocks.Count && written < size; i++)
                {
                    Block b = blocks[i];
                    long pos = offset + written;
                    if (pos < b.Offset || pos >= b.Offset + b.Size) throw AssetReader.Bad("Gap in block stream");
                    int start = (int)(pos - b.Offset), take = Math.Min(b.Size - start, size - written);
                    if (b.Compression == 0)
                    {
                        // Some uncompressed blocks exceed 100 MB; read only the requested range.
                        file.Position = b.DataOffset + start;
                        int have = 0;
                        while (have < take)
                        {
                            int got = file.Read(output, written + have, take - have);
                            if (got <= 0) throw AssetReader.Bad("Short raw block read");
                            have += got;
                        }
                    }
                    else
                    {
                        byte[] data = database.GetBlock(b);
                        if (data == null)
                        {
                            data = Decompress(ReadAt(file, b.DataOffset, b.Packed), b.Size, b.Compression);
                            database.SaveBlock(b, data);
                        }
                        Buffer.BlockCopy(data, start, output, written, take);
                    }
                    written += take;
                }
            }
            if (written != size) throw AssetReader.Bad("Incomplete uncompressed slice");
            return output;
        }
        private static int Extended(byte[] src, ref int p, int n)
        {
            if (n != 15) return n;
            int add;
            do
            {
                if (p == src.Length) throw AssetReader.Bad("LZ4 length is truncated");
                add = src[p++];
                if (n > int.MaxValue - add) throw AssetReader.Bad("LZ4 length overflow");
                n += add;
            } while (add == 255);
            return n;
        }
        // UnityFS LZMA payload is five LZMA property bytes followed by the raw range-coded
        // stream. Decode into the fixed requested output, rejecting oversized dictionaries and
        // invalid distances. This implementation has no dependency on external processes.
        private sealed class LzmaRange
        {
            private readonly byte[] src;
            private int cursor;
            private uint range = 0xffffffffu, code;
            internal LzmaRange(byte[] data, int start)
            {
                src = data; cursor = start;
                if (Byte() != 0) throw AssetReader.Bad("Invalid LZMA range header");
                for (int i = 0; i < 4; i++) code = unchecked((code << 8) | Byte());
            }
            private uint Byte()
            {
                if (cursor >= src.Length) throw AssetReader.Bad("Truncated LZMA range stream");
                return src[cursor++];
            }
            private void Normalize()
            {
                if (range < (1u << 24))
                {
                    range <<= 8;
                    code = unchecked((code << 8) | Byte());
                }
            }
            internal int Bit(ushort[] probs, int index)
            {
                uint prob = probs[index];
                uint bound = (range >> 11) * prob;
                int bit;
                if (code < bound)
                {
                    range = bound;
                    probs[index] = (ushort)(prob + ((2048 - prob) >> 5));
                    bit = 0;
                }
                else
                {
                    code -= bound; range -= bound;
                    probs[index] = (ushort)(prob - (prob >> 5));
                    bit = 1;
                }
                Normalize(); return bit;
            }
            internal uint Direct(int n)
            {
                uint outValue = 0;
                for (int i = 0; i < n; i++)
                {
                    range >>= 1;
                    uint bit = 0;
                    if (code >= range) { code -= range; bit = 1; }
                    outValue = (outValue << 1) | bit;
                    Normalize();
                }
                return outValue;
            }
            internal uint Tree(ushort[] probs, int start, int bits)
            {
                int symbol = 1;
                for (int i = 0; i < bits; i++) symbol = (symbol << 1) | Bit(probs, start + symbol);
                return (uint)(symbol - (1 << bits));
            }
            internal uint ReverseTree(ushort[] probs, int start, int bits)
            {
                int symbol = 1; uint value = 0;
                for (int i = 0; i < bits; i++)
                {
                    int bit = Bit(probs, start + symbol);
                    symbol = (symbol << 1) | bit;
                    value |= (uint)bit << i;
                }
                return value;
            }
        }
        private static ushort[] Probabilities(int size)
        {
            ushort[] result = new ushort[size];
            for (int i = 0; i < size; i++) result[i] = 1024;
            return result;
        }
        private sealed class LzmaLengths
        {
            private readonly ushort[] choice = Probabilities(2);
            private readonly ushort[] low, mid, high = Probabilities(256);
            internal LzmaLengths(int states) { low = Probabilities(states * 8); mid = Probabilities(states * 8); }
            internal int Read(LzmaRange decoder, int state)
            {
                if (decoder.Bit(choice, 0) == 0) return 2 + (int)decoder.Tree(low, state * 8, 3);
                if (decoder.Bit(choice, 1) == 0) return 10 + (int)decoder.Tree(mid, state * 8, 3);
                return 18 + (int)decoder.Tree(high, 0, 8);
            }
        }
        private static int StateAfterLiteral(int state) { return state < 4 ? 0 : (state < 10 ? state - 3 : state - 6); }
        private static byte Prior(byte[] output, int at, uint distance, uint dict)
        {
            if (distance >= (uint)at || distance >= dict) throw AssetReader.Bad("Invalid LZMA match distance");
            return output[at - (int)distance - 1];
        }
        private static byte[] DecodeLzma(byte[] src, int want)
        {
            if (src.Length < 10) throw AssetReader.Bad("LZMA header too short");
            int prop = src[0], lc = prop % 9, lp = (prop / 9) % 5, pb = prop / 45;
            if (pb > 4) throw AssetReader.Bad("Unsupported LZMA properties");
            uint dictionary = (uint)(src[1] | src[2] << 8 | src[3] << 16 | src[4] << 24);
            if (dictionary > 256u * 1024u * 1024u) throw AssetReader.Bad("LZMA dictionary too large");
            dictionary = Math.Max(dictionary, 4096u);
            int posStates = 1 << pb, posMask = posStates - 1, litMask = (1 << lp) - 1;
            ushort[] isMatch = Probabilities(12 * posStates), isRep0Long = Probabilities(12 * posStates);
            ushort[] isRep = Probabilities(12), isRepG0 = Probabilities(12), isRepG1 = Probabilities(12), isRepG2 = Probabilities(12);
            ushort[] literal = Probabilities(0x300 * (1 << (lc + lp)));
            ushort[] slots = Probabilities(4 * 64), distances = Probabilities(114), align = Probabilities(16);
            LzmaLengths matchLengths = new LzmaLengths(posStates), repLengths = new LzmaLengths(posStates);
            LzmaRange coder = new LzmaRange(src, 5);
            byte[] output = new byte[want];
            int pos = 0, state = 0;
            uint rep0 = 0, rep1 = 0, rep2 = 0, rep3 = 0;
            while (pos < want)
            {
                int ps = pos & posMask, statePos = state * posStates + ps;
                if (coder.Bit(isMatch, statePos) == 0)
                {
                    byte prev = pos == 0 ? (byte)0 : output[pos - 1];
                    int model = (((pos & litMask) << lc) + (prev >> (8 - lc))) * 0x300;
                    int symbol = 1;
                    if (state >= 7)
                    {
                        int matchByte = Prior(output, pos, rep0, dictionary);
                        while (symbol < 0x100)
                        {
                            int matchBit = (matchByte >> 7) & 1;
                            matchByte = (matchByte << 1) & 255;
                            int bit = coder.Bit(literal, model + ((1 + matchBit) << 8) + symbol);
                            symbol = (symbol << 1) | bit;
                            if (bit != matchBit) break;
                        }
                    }
                    while (symbol < 0x100) symbol = (symbol << 1) | coder.Bit(literal, model + symbol);
                    output[pos++] = (byte)symbol;
                    state = StateAfterLiteral(state);
                    continue;
                }

                int length;
                if (coder.Bit(isRep, state) != 0)
                {
                    if (coder.Bit(isRepG0, state) == 0)
                    {
                        if (coder.Bit(isRep0Long, statePos) == 0)
                        {
                            byte b = Prior(output, pos, rep0, dictionary);
                            output[pos++] = b;
                            state = state < 7 ? 9 : 11;
                            continue;
                        }
                    }
                    else
                    {
                        uint distance;
                        if (coder.Bit(isRepG1, state) == 0) distance = rep1;
                        else
                        {
                            if (coder.Bit(isRepG2, state) == 0) distance = rep2;
                            else { distance = rep3; rep3 = rep2; }
                            rep2 = rep1;
                        }
                        rep1 = rep0; rep0 = distance;
                    }
                    state = state < 7 ? 8 : 11;
                    length = repLengths.Read(coder, ps);
                }
                else
                {
                    rep3 = rep2; rep2 = rep1; rep1 = rep0;
                    length = matchLengths.Read(coder, ps);
                    state = state < 7 ? 7 : 10;
                    uint slot = coder.Tree(slots, Math.Min(length - 2, 3) * 64, 6);
                    if (slot < 4) rep0 = slot;
                    else
                    {
                        int direct = (int)(slot >> 1) - 1;
                        rep0 = (2u | (slot & 1u)) << direct;
                        if (slot < 14) rep0 += coder.ReverseTree(distances, (int)rep0 - (int)slot - 1, direct);
                        else
                        {
                            rep0 += coder.Direct(direct - 4) << 4;
                            rep0 += coder.ReverseTree(align, 0, 4);
                        }
                    }
                    // The optional end marker is never legal before the declared output size.
                    if (rep0 == uint.MaxValue) throw AssetReader.Bad("Premature LZMA end marker");
                }
                if (length > want - pos) throw AssetReader.Bad("LZMA match exceeds output size");
                for (int i = 0; i < length; i++)
                {
                    byte b = Prior(output, pos, rep0, dictionary);
                    output[pos++] = b;
                }
            }
            return output;
        }

        internal static byte[] Decompress(byte[] src, int want, int kind)
        {
            if (want < 0 || want > 256 * 1024 * 1024) throw AssetReader.Bad("Output block too large");
            if (kind == 0)
            {
                if (src.Length != want) throw AssetReader.Bad("Raw block length mismatch");
                return src;
            }
            if (kind == 1) return DecodeLzma(src, want);
            if (kind != 2 && kind != 3) throw AssetReader.Bad("Unsupported compression " + kind);
            byte[] dst = new byte[want];
            int p = 0, q = 0;
            while (p < src.Length)
            {
                int token = src[p++];
                int len = Extended(src, ref p, token >> 4);
                if (len > src.Length - p || len > want - q) throw AssetReader.Bad("Invalid LZ4 literals");
                Buffer.BlockCopy(src, p, dst, q, len); p += len; q += len;
                if (p == src.Length) break;
                if (src.Length - p < 2) throw AssetReader.Bad("Truncated LZ4 offset");
                int distance = src[p] | (src[p + 1] << 8); p += 2;
                len = Extended(src, ref p, token & 15);
                if (len > int.MaxValue - 4) throw AssetReader.Bad("LZ4 match overflow");
                len += 4;
                if (distance <= 0 || distance > q || len > want - q) throw AssetReader.Bad("Invalid LZ4 match");
                if (distance >= len)
                {
                    Buffer.BlockCopy(dst, q - distance, dst, q, len); q += len;
                }
                else
                {
                    // Bytewise copy preserves the overlapping-match expansion required by LZ4.
                    for (int i = 0; i < len; i++, q++) dst[q] = dst[q - distance];
                }
            }
            if (q != want) throw AssetReader.Bad("LZ4 output length mismatch");
            return dst;
        }
    }

    public sealed class AssetRef
    {
        public AssetFile File;
        public long Id;
    }

    public sealed class AssetDatabase
    {
        public List<AssetFile> Files = new List<AssetFile>();
        public Dictionary<string, AssetFile> ByBundle = new Dictionary<string, AssetFile>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<AssetFile>> byName = new Dictionary<string, List<AssetFile>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<AssetFile>> bundlesByPath = new Dictionary<string, List<AssetFile>>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> mountedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> mapDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> indexedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<string>> lazyByName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public void RegisterMapDirectory(string path) { mapDirs.Add(System.IO.Path.GetFullPath(path)); }
        private static bool SameDir(AssetFile file, string dir) { return StringComparer.OrdinalIgnoreCase.Equals(System.IO.Path.GetDirectoryName(file.BundlePath), dir); }
        private static bool SerializedEntry(string name)
        {
            return name.IndexOf('/') < 0 && !name.EndsWith(".ress", StringComparison.OrdinalIgnoreCase)
                   && !name.EndsWith(".resource", StringComparison.OrdinalIgnoreCase);
        }
        // The filesystem inventory records only serialized-entry names from UnityFS block tables.
        // A scene's object table and texture blocks are read only when a reference actually needs it.
        private void IndexDirectory(string dir)
        {
            if (!mapDirs.Contains(dir) || !indexedDirs.Add(dir)) return;
            string[] files;
            try { files = Directory.GetFiles(dir); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string path in files)
            {
                if (bundlesByPath.ContainsKey(path)) continue;
                try
                {
                    using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        if (stream.Length < 8 || Encoding.ASCII.GetString(AssetBundleFile.ReadAt(stream, 0, 8)) != "UnityFS\0") continue;
                    }
                    AssetBundleFile bundle = new AssetBundleFile(this, path);
                    foreach (string name in bundle.Names)
                    {
                        if (!SerializedEntry(name)) continue;
                        List<string> locations;
                        if (!lazyByName.TryGetValue(name, out locations)) lazyByName[name] = locations = new List<string>();
                        if (!locations.Contains(path)) locations.Add(path);
                    }
                }
                catch (IOException) { /* not a readable supported bundle */ }
                catch (UnauthorizedAccessException) { /* unavailable local dependency */ }
            }
        }
        private void LoadIndexed(string name, string scope)
        {
            List<string> paths;
            if (!lazyByName.TryGetValue(name, out paths)) return;
            foreach (string path in paths)
            {
                if (scope != null && !StringComparer.OrdinalIgnoreCase.Equals(System.IO.Path.GetDirectoryName(path), scope)) continue;
                try { ReadBundle(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        private static AssetFile SelectFile(List<AssetFile> candidates, Predicate<AssetFile> predicate, string name, long id)
        {
            AssetFile selected = null;
            if (candidates == null) return null;
            foreach (AssetFile c in candidates)
            {
                if (!predicate(c) || !c.Contains(id)) continue;
                if (selected != null && selected != c)
                    throw AssetReader.Bad("Ambiguous external reference " + name + "/" + id.ToString(CultureInfo.InvariantCulture));
                selected = c;
            }
            return selected;
        }
        private AssetFile External(AssetFile from, string name, long id)
        {
            List<AssetFile> candidates;
            byName.TryGetValue(name, out candidates);
            // Other serialized files in the source bundle and the same map package have priority.
            AssetFile found = SelectFile(candidates, c => StringComparer.OrdinalIgnoreCase.Equals(c.BundlePath, from.BundlePath), name, id);
            if (found != null) return found;
            string dir = System.IO.Path.GetDirectoryName(from.BundlePath);
            IndexDirectory(dir);LoadIndexed(name, dir);byName.TryGetValue(name, out candidates);
            found = SelectFile(candidates, c => SameDir(c, dir), name, id);
            if (found != null) return found;
            found = SelectFile(candidates, c => mountedPaths.Contains(c.BundlePath), name, id);
            if (found != null) return found;
            // A cross-map dependency may be present in another info or private bundle. Index names only;
            // do not choose a same-name asset from a second package when the identity is ambiguous.
            foreach (string mapDir in mapDirs) IndexDirectory(mapDir);
            LoadIndexed(name, null);byName.TryGetValue(name, out candidates);
            found = SelectFile(candidates, c => true, name, id);
            if (found == null) throw AssetReader.Bad("Missing external reference " + name + "/" + id.ToString(CultureInfo.InvariantCulture));
            return found;
        }
        private AssetRef NamedIn(IEnumerable<string> paths, string asset, bool sprite)
        {
            AssetRef result = null;
            foreach (string path in paths)
            {
                foreach (AssetFile file in ReadBundle(path))
                {
                    object ptr;
                    // Scene files may not have an AssetBundle object. Other entries still can.
                    Dictionary<string, object> map;
                    try { map = file.AssetMap(); } catch (IOException) { continue; }
                    if (!map.TryGetValue(asset, out ptr)) continue;
                    AssetRef current = Resolve(file, ptr);
                    if (current == null) continue;
                    if (sprite && current.File.ClassId(current.Id) == 28)
                    {
                        // Unity's LoadAssetWithSubAssets<Sprite> returns the imported Sprite, not
                        // the entire source texture. Follow the asset's preload list in order and
                        // only accept a Sprite whose render data points to this exact Texture2D.
                        foreach (object preload in file.AssetPreloads(asset))
                        {
                            AssetRef sub;
                            try { sub = Resolve(file, preload); } catch (IOException) { continue; }
                            if (sub == null || sub.File.ClassId(sub.Id) != 213) continue;
                            Dictionary<string, object> obj;
                            try { obj = sub.File.Object(sub.Id); } catch (IOException) { continue; }
                            object render, texture;
                            if (!obj.TryGetValue("m_RD", out render)) continue;
                            var data = render as Dictionary<string, object>;
                            if (data == null || !data.TryGetValue("texture", out texture)) continue;
                            AssetRef tex;
                            try { tex = Resolve(sub.File, texture); } catch (IOException) { continue; }
                            if (tex != null && tex.File == current.File && tex.Id == current.Id) { current = sub; break; }
                        }
                    }
                    if (sprite && current.File.ClassId(current.Id) != 213 && current.File.ClassId(current.Id) != 28)
                        throw AssetReader.Bad("Named icon is not a Sprite or texture " + asset);
                    if (result != null && (result.File != current.File || result.Id != current.Id))
                        throw AssetReader.Bad("Ambiguous bundled asset " + asset);
                    result = current;
                }
            }
            return result;
        }
        public AssetRef ResolveNamedAsset(AssetFile from, string bundle, string asset, bool sprite = false)
        {
            if (from == null || string.IsNullOrEmpty(bundle) || System.IO.Path.GetFileName(bundle) != bundle
                || bundle == "." || bundle == ".." || bundle.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0
                || bundle.Contains("/") || bundle.Contains("\\") || string.IsNullOrEmpty(asset))
                throw AssetReader.Bad("Invalid named asset reference");
            asset = asset.Replace('\\', '/').ToLowerInvariant();
            string dir = System.IO.Path.GetDirectoryName(from.BundlePath), scoped = System.IO.Path.Combine(dir, bundle);
            if (File.Exists(scoped))
            {
                AssetRef local = NamedIn(new[] { scoped }, asset, sprite);
                if (local != null) return local;
            }
            var global = new List<string>();
            foreach (string path in mountedPaths)
                if (StringComparer.OrdinalIgnoreCase.Equals(System.IO.Path.GetFileName(path), bundle)) global.Add(path);
            AssetRef shared = NamedIn(global, asset, sprite);
            if (shared != null) return shared;
            var dependencies = new List<string>();
            foreach (string mapDir in mapDirs)
            {
                string path = System.IO.Path.Combine(mapDir, bundle);
                if (!StringComparer.OrdinalIgnoreCase.Equals(path, scoped) && File.Exists(path)) dependencies.Add(path);
            }
            AssetRef external = NamedIn(dependencies, asset, sprite);
            if (external != null) return external;
            throw AssetReader.Bad("Missing bundled asset " + bundle + ":" + asset);
        }
        private readonly Dictionary<AssetBundleFile.Block, LinkedListNode<CachedBlock>> blockCache =
            new Dictionary<AssetBundleFile.Block, LinkedListNode<CachedBlock>>();
        private readonly LinkedList<CachedBlock> blockLru = new LinkedList<CachedBlock>();
        private class CachedBlock { internal AssetBundleFile.Block Block; internal byte[] Data; }
        private long cacheSize;
        private const int CacheBytes = 32 * 1024 * 1024;
        internal byte[] GetBlock(AssetBundleFile.Block block)
        {
            LinkedListNode<CachedBlock> node;
            if (!blockCache.TryGetValue(block, out node)) return null;
            blockLru.Remove(node); blockLru.AddFirst(node); return node.Value.Data;
        }
        internal void SaveBlock(AssetBundleFile.Block block, byte[] data)
        {
            if (data.Length > CacheBytes) return;
            while (blockLru.Last != null && (cacheSize + data.Length > CacheBytes || blockLru.Count >= 64))
            {
                CachedBlock old = blockLru.Last.Value;
                cacheSize -= old.Data.Length; blockCache.Remove(old.Block); blockLru.RemoveLast();
            }
            CachedBlock add = new CachedBlock { Block = block, Data = data };
            blockCache.Add(block, blockLru.AddFirst(add)); cacheSize += data.Length;
        }
        private sealed class CachedObject
        {
            internal AssetFile File;
            internal long Id;
            internal int Size;
            internal Dictionary<string, object> Data;
        }
        private readonly Dictionary<AssetFile, Dictionary<long, LinkedListNode<CachedObject>>> objectIndex =
            new Dictionary<AssetFile, Dictionary<long, LinkedListNode<CachedObject>>>();
        private readonly LinkedList<CachedObject> objectLru = new LinkedList<CachedObject>();
        private long objectBytes;
        internal Dictionary<string, object> GetObject(AssetFile file, long id)
        {
            Dictionary<long, LinkedListNode<CachedObject>> map;
            LinkedListNode<CachedObject> node;
            if (!objectIndex.TryGetValue(file, out map) || !map.TryGetValue(id, out node)) return null;
            objectLru.Remove(node); objectLru.AddFirst(node); return node.Value.Data;
        }
        internal void SaveObject(AssetFile file, long id, int size, Dictionary<string, object> data)
        {
            // Serialized data is often smaller than the managed object graph; limit both bytes and entries.
            if (size > 2 * 1024 * 1024) return;
            while (objectLru.Last != null && (objectBytes + size > 24 * 1024 * 1024 || objectLru.Count >= 3000))
            {
                CachedObject old = objectLru.Last.Value;
                Dictionary<long, LinkedListNode<CachedObject>> oldMap = objectIndex[old.File];
                oldMap.Remove(old.Id);
                if (oldMap.Count == 0) objectIndex.Remove(old.File);
                objectBytes -= old.Size; objectLru.RemoveLast();
            }
            Dictionary<long, LinkedListNode<CachedObject>> map;
            if (!objectIndex.TryGetValue(file, out map))
            {
                map = new Dictionary<long, LinkedListNode<CachedObject>>();
                objectIndex.Add(file, map);
            }
            map.Add(id, objectLru.AddFirst(new CachedObject { File = file, Id = id, Size = size, Data = data }));
            objectBytes += size;
        }
        public List<AssetFile> ReadBundle(string path)
        {
            path = System.IO.Path.GetFullPath(path);
            List<AssetFile> result;
            if (bundlesByPath.TryGetValue(path, out result)) return result;
            AssetBundleFile bundle = new AssetBundleFile(this, path);
            result = new List<AssetFile>();
            foreach (string name in bundle.Names)
                if (SerializedEntry(name)) result.Add(new AssetFile(this, bundle, name));
            // Register references only after all serialized files were parsed successfully.
            bundlesByPath.Add(path, result);
            foreach (AssetFile asset in result)
            {
                List<AssetFile> candidates;
                if (!byName.TryGetValue(asset.Name, out candidates)) byName[asset.Name] = candidates = new List<AssetFile>();
                candidates.Add(asset);
            }
            return result;
        }
        public void Mount(IEnumerable<string> paths)
        {
            foreach (string path in paths)
            {
                string full = System.IO.Path.GetFullPath(path);
                if (mountedPaths.Contains(full)) continue;
                var assets = ReadBundle(full);
                mountedPaths.Add(full);
                foreach (AssetFile asset in assets)
                {
                    Files.Add(asset);
                    ByBundle[System.IO.Path.GetFileName(asset.BundlePath)] = asset;
                }
            }
        }
        public AssetRef Resolve(AssetFile from, object pointer)
        {
            long[] p = pointer as long[];
            if (p == null || p.Length != 2) throw AssetReader.Bad("Invalid asset pointer");
            if (p[1] == 0) return null;
            if (from == null) throw AssetReader.Bad("Pointer missing source file");
            AssetFile file = from;
            if (p[0] != 0)
            {
                if (p[0] < 0 || p[0] >= from.Externals.Count) throw AssetReader.Bad("External pointer index out of range");
                file = External(from, from.Externals[(int)p[0]], p[1]);
            }
            if (!file.Contains(p[1])) throw AssetReader.Bad("Unresolved object " + p[1].ToString(CultureInfo.InvariantCulture) + " in " + file.Name);
            return new AssetRef { File = file, Id = p[1] };
        }
    }

    public sealed class AssetFile
    {
        private sealed class Node
        {
            internal string Type, Name;
            internal int Size;
            internal uint Flag;
            internal readonly List<Node> Children = new List<Node>();
        }
        private sealed class TypeDef
        {
            internal int Class;
            internal byte[] Strings;
            internal Node Root;
        }
        private sealed class ObjectInfo
        {
            internal long Offset;
            internal int Size, Type;
        }
        private readonly AssetDatabase database;
        private readonly AssetBundleFile bundle;
        private readonly long dataBase, offset, size;
        private readonly List<TypeDef> types = new List<TypeDef>();
        private readonly Dictionary<long, ObjectInfo> objects = new Dictionary<long, ObjectInfo>();
        private readonly List<long> ids = new List<long>();
        internal readonly List<string> Externals = new List<string>();
        public string BundlePath { get { return bundle.Path; } }
        public string Name { get; private set; }
        public IEnumerable<long> ObjectIds { get { return ids; } }
        internal AssetFile(AssetDatabase database, AssetBundleFile bundle, string name)
        {
            this.database = database; this.bundle = bundle; Name = name;
            AssetBundleFile.Entry entry = bundle.Entries[name]; offset = entry.Offset; size = entry.Size;
            AssetReader h = new AssetReader(bundle.Slice(offset, (int)Math.Min(64, size)));
            int meta = AssetReader.Length(h.U32BE(), "Serialized metadata", 64 * 1024 * 1024 - 1);
            long length = h.U32BE(); uint version = h.U32BE(); dataBase = h.U32BE();
            if (version != 17 || size != length || meta <= 0 || 20L + meta > size || dataBase > size)
                throw AssetReader.Bad("Unsupported or invalid SerializedFile header " + name);
            if (h.U8() != 0) throw AssetReader.Bad("Big-endian SerializedFile is unsupported");
            AssetReader r = new AssetReader(bundle.Slice(offset, meta + 20), 20);
            string unity = r.CString();
            if (unity != "2017.4.8f1") throw AssetReader.Bad("Unsupported engine version " + unity);
            r.Skip(4);
            if (r.U8() == 0) throw AssetReader.Bad("No type tree");
            int nt = AssetReader.Length(r.U32(), "Type count", 1000000);
            for (int i = 0; i < nt; i++)
            {
                int cl = r.I32(); r.Skip(1); r.Skip(2);
                r.Skip(cl == 114 ? 32 : 16);
                int cnt = AssetReader.Length(r.U32(), "Type tree nodes", 1000000);
                int nstr = AssetReader.Length(r.U32(), "Type strings", 64 * 1024 * 1024);
                bool wanted = cl == 1 || cl == 4 || cl == 28 || cl == 114 || cl == 115 || cl == 213 || cl == 687078895;
                TypeDef def = new TypeDef { Class = cl };
                if (wanted)
                {
                    byte[] raw = r.Bytes(checked(cnt * 24)); byte[] strs = r.Bytes(nstr);
                    def.Strings = strs;
                    // Parsing roots lazily would save some metadata memory, but these trees are shared by
                    // every object of their type; retain only the parsed tree, never asset pixels.
                    def.Root = ParseTree(raw, strs, cnt);
                }
                else r.Skip(checked(cnt * 24 + nstr));
                types.Add(def);
            }
            int no = AssetReader.Length(r.U32(), "Object count", 10000000);
            for (int i = 0; i < no; i++)
            {
                r.Align(); long id = r.I64(); long pos = r.U32(); uint s = r.U32(); int t = r.I32();
                if (t < 0 || t >= types.Count || pos > size - dataBase || s > size - dataBase - pos || s > int.MaxValue)
                    throw AssetReader.Bad("Invalid serialized object span/type");
                if (objects.ContainsKey(id)) throw AssetReader.Bad("Duplicate serialized object identifier");
                objects.Add(id, new ObjectInfo { Offset = pos, Size = (int)s, Type = t }); ids.Add(id);
            }
            int scripts = AssetReader.Length(r.U32(), "Script reference count", 1000000);
            for (int i = 0; i < scripts; i++) { r.Skip(4); r.Align(); r.Skip(8); }
            Externals.Add("");
            int refs = AssetReader.Length(r.U32(), "External reference count", 1000000);
            for (int i = 0; i < refs; i++)
            {
                r.CString(); r.Skip(20);
                string reference = r.CString();
                int slash = reference.LastIndexOf('/');
                Externals.Add(reference.Substring(slash + 1).ToLowerInvariant());
            }
        }
        private static string NodeString(byte[] strs, uint offset)
        {
            if ((offset & 0x80000000u) != 0) return "#" + (offset & 0x7fffffffu).ToString(CultureInfo.InvariantCulture);
            if (offset >= (uint)strs.Length) throw AssetReader.Bad("Invalid type string offset");
            return new AssetReader(strs, (int)offset).CString();
        }
        private static Node ParseTree(byte[] raw, byte[] strs, int count)
        {
            AssetReader r = new AssetReader(raw);
            List<Node> stack = new List<Node>();
            Node root = null;
            for (int i = 0; i < count; i++)
            {
                r.Skip(2); int depth = r.U8(); r.Skip(1);
                string t = NodeString(strs, r.U32()), n = NodeString(strs, r.U32());
                int s = r.I32(); r.Skip(4); uint f = r.U32();
                if (depth > stack.Count || depth > 128 || (depth == 0 && root != null)) throw AssetReader.Bad("Malformed type tree depth");
                Node node = new Node { Type = t, Name = n, Size = s, Flag = f };
                if (depth == 0) root = node; else stack[depth - 1].Children.Add(node);
                if (stack.Count > depth) stack.RemoveRange(depth, stack.Count - depth);
                stack.Add(node);
            }
            return root;
        }
        internal bool Contains(long id) { return objects.ContainsKey(id); }
        public int ClassId(long id)
        {
            ObjectInfo o;
            if (!objects.TryGetValue(id, out o)) throw AssetReader.Bad("Unknown object");
            return types[o.Type].Class;
        }
        public IEnumerable<long> Typed(string field)
        {
            if (field == null) throw new ArgumentNullException("field");
            byte[] key = Encoding.UTF8.GetBytes(field + "\0");
            bool[] match = new bool[types.Count];
            for (int i = 0; i < types.Count; i++)
            {
                TypeDef type = types[i];
                if (type.Class != 114 || type.Strings == null) continue;
                // Match the Python reference's local string-table search including the NUL terminator.
                byte[] strings = type.Strings;
                for (int j = 0; j <= strings.Length - key.Length; j++)
                {
                    if (strings[j] != key[0]) continue;
                    int k = 1;
                    while (k < key.Length && strings[j + k] == key[k]) k++;
                    if (k == key.Length) { match[i] = true; break; }
                }
            }
            foreach (long id in ids) if (match[objects[id].Type]) yield return id;
        }
        public byte[] Raw(long id)
        {
            ObjectInfo o;
            if (!objects.TryGetValue(id, out o)) throw AssetReader.Bad("Unknown object");
            return bundle.Slice(AssetReader.Plus(AssetReader.Plus(offset, dataBase), o.Offset), o.Size);
        }
        public byte[] Stream(string name, long offset, int size)
        {
            if (name == null) throw AssetReader.Bad("Missing stream name");
            int slash = name.LastIndexOf('/');
            if (slash >= 0) name = name.Substring(slash + 1);
            AssetBundleFile.Entry entry;
            if (!bundle.Entries.TryGetValue(name, out entry)) throw AssetReader.Bad("Missing embedded stream " + name);
            if (offset < 0 || size <= 0 || offset > entry.Size || size > entry.Size - offset)
                throw AssetReader.Bad("Embedded stream span out of range");
            return bundle.Slice(AssetReader.Plus(entry.Offset, offset), size);
        }
        private static object ReadNode(AssetReader r, Node node, int depth)
        {
            if (node == null || depth > 128) throw AssetReader.Bad("Missing or over-deep type tree");
            string type = node.Type; List<Node> children = node.Children; object value;
            if (type == "#840") value = r.String();
            else if (type == "#894") value = r.Bytes(AssetReader.Length(r.U32(), "Typeless data", 256 * 1024 * 1024));
            else if (type == "#49")
            {
                int count = r.I32();
                if (count < 0 || count > 1000000 || children.Count < 2) throw AssetReader.Bad("Invalid type tree array");
                List<object> values = new List<object>(Math.Min(count, 4096));
                for (int i = 0; i < count; i++) values.Add(ReadNode(r, children[1], depth + 1));
                value = values;
            }
            else if (children.Count == 2 && children[0].Name == "m_FileID" && children[1].Name == "m_PathID") value = r.Ptr();
            else if (children.Count == 1 && children[0].Type == "#49") value = ReadNode(r, children[0], depth + 1);
            else if (children.Count > 0)
            {
                Dictionary<string, object> table = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (Node child in children) table[child.Name] = ReadNode(r, child, depth + 1);
                value = table;
            }
            else if (type == "#161") value = r.F32();
            else if (node.Size == 1) value = (int)r.U8();
            else if (node.Size == 2) value = (int)r.I16();
            else if (node.Size == 4) value = r.I32();
            else if (node.Size == 8) value = r.I64();
            else if (node.Size >= 0) value = r.Bytes(node.Size);
            else throw AssetReader.Bad("Unsupported type " + node.Type + " " + node.Name);
            if ((node.Flag & 0x4000u) != 0) r.Align();
            return value;
        }
        public Dictionary<string, object> Object(long id)
        {
            Dictionary<string, object> value = database.GetObject(this, id);
            if (value != null) return value;
            ObjectInfo info;
            if (!objects.TryGetValue(id, out info)) throw AssetReader.Bad("Unknown object");
            AssetReader r = new AssetReader(Raw(id));
            value = ReadNode(r, types[info.Type].Root, 0) as Dictionary<string, object>;
            if (value == null || r.Position != r.Data.Length)
                throw AssetReader.Bad("Object tree did not consume object " + id.ToString(CultureInfo.InvariantCulture) + " in " + Name);
            database.SaveObject(this, id, info.Size, value);
            return value;
        }
        private Dictionary<string, object> assetMap;
        private Dictionary<string, int[]> preloadRanges;
        private List<object> preloadTable;
        public IEnumerable<object> AssetPreloads(string asset)
        {
            AssetMap();
            int[] range;
            if (!preloadRanges.TryGetValue(asset, out range)) yield break;
            for (int i = range[0]; i < range[0] + range[1]; i++) yield return preloadTable[i];
        }
        public Dictionary<string, object> AssetMap()
        {
            if (assetMap != null) return assetMap;
            foreach (long id in ids)
            {
                if (ClassId(id) != 142) continue;
                AssetReader r = new AssetReader(Raw(id));
                r.String();
                int preload = AssetReader.Length(r.U32(), "Preload count", 1000000);
                var table = new List<object>(preload);
                for (int i = 0; i < preload; i++) table.Add(r.Ptr());
                Dictionary<string, object> result = new Dictionary<string, object>(StringComparer.Ordinal);
                var ranges = new Dictionary<string, int[]>(StringComparer.Ordinal);
                int count = AssetReader.Length(r.U32(), "Asset map count", 1000000);
                for (int j = 0; j < count; j++)
                {
                    string key = r.String().ToLowerInvariant();
                    int start = r.I32(), size = r.I32();
                    if (start < 0 || size < 0 || start > preload || size > preload - start)
                        throw AssetReader.Bad("Invalid asset preload range " + key);
                    ranges[key] = new[] { start, size };
                    result[key] = r.Ptr();
                }
                preloadTable = table; preloadRanges = ranges; assetMap = result;
                return result;
            }
            throw AssetReader.Bad("No AssetBundle object in " + Name);
        }
    }
}

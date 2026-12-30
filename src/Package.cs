// Reads and rewrites the .bff packages of AMS2.
// Format and encryption follow the open source project PCarsTools (Nenkai, MIT licence).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

static class PathHash
{
    static void Mix(ref ulong a, ref ulong b, ref ulong c)
    {
        a -= b; a -= c; a ^= c >> 43; b -= c; b -= a; b ^= a << 9; c -= a; c -= b; c ^= b >> 8;
        a -= b; a -= c; a ^= c >> 38; b -= c; b -= a; b ^= a << 23; c -= a; c -= b; c ^= b >> 5;
        a -= b; a -= c; a ^= c >> 35; b -= c; b -= a; b ^= a << 49; c -= a; c -= b; c ^= b >> 11;
        a -= b; a -= c; a ^= c >> 12; b -= c; b -= a; b ^= a << 18; c -= a; c -= b; c ^= b >> 22;
    }
    /// <summary>64-bit hash the game computes from the file path, in lower case.</summary>
    public static ulong Of(string path)
    {
        byte[] k = Encoding.GetEncoding(28591).GetBytes(path.ToLowerInvariant().Replace('/', '\\'));
        ulong a = 0, b = 0, c = 0x9e3779b97f4a7c13UL; int p = 0, n = k.Length;
        unchecked
        {
            while (n - p >= 24)
            {
                ulong x = 0, y = 0, z = 0;
                for (int i = 0; i < 8; i++) { x = (x << 8) | k[p + i]; y = (y << 8) | k[p + 8 + i]; z = (z << 8) | k[p + 16 + i]; }
                a += x; b += y; c += z; Mix(ref a, ref b, ref c); p += 24;
            }
            c += (ulong)n;
            for (int i = 0; i < n - p; i++)
            {
                if (i < 8) a += (ulong)k[p + i] << (8 * i);
                else if (i < 16) b += (ulong)k[p + i] << (8 * (i - 8));
                else c += (ulong)k[p + i] << (8 * (i - 15));
            }
            Mix(ref a, ref b, ref c);
        }
        return c;
    }
}

class Entry
{
    public ulong Uid, Pos, Time; public uint Size, FullSize, Crc; public byte Kind, Pad; public byte[] Ext;
}

class Package
{
    const int HeaderSize = 304, RecordSize = 42;
    public readonly string FilePath;
    public readonly List<Entry> Entries = new List<Entry>();
    readonly Dictionary<ulong, Entry> index = new Dictionary<ulong, Entry>();
    byte[] key; uint sector; int tocSize, sectionPos, sectionSize; byte[] rest;

    static readonly Dictionary<string, byte[]> streams = new Dictionary<string, byte[]>();

    static void Cipher(byte[] key, byte[] d, int n)
    {
        byte[] f; string id = Convert.ToBase64String(key);
        lock (streams)
        {
            if (!streams.TryGetValue(id, out f) || f.Length < n)
            {
                int size = Math.Max(n, 1 << 17); f = new byte[size]; int[] s = new int[256]; int i, j = 0, t;
                for (i = 0; i < 256; i++) s[i] = i;
                for (i = 0; i < 256; i++) { j = (j + s[i] + key[i % key.Length]) & 255; t = s[i]; s[i] = s[j]; s[j] = t; }
                i = j = 0;
                for (int q = 0; q < size; q++) { i = (i + 1) & 255; j = (j + s[i]) & 255; t = s[i]; s[i] = s[j]; s[j] = t; f[q] = (byte)s[(s[i] + s[j]) & 255]; }
                streams[id] = f;
            }
        }
        for (int q = 0; q < n; q++) d[q] ^= f[q];
    }

    static byte[] Hex(string h) { byte[] b = new byte[h.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16); return b; }

    static byte[] ReadBytes(Stream s, long pos, int n)
    {
        byte[] b = new byte[n]; s.Position = pos; int l = 0;
        while (l < n) { int r = s.Read(b, l, n - l); if (r <= 0) throw new InvalidDataException("The package ended too early."); l += r; }
        return b;
    }

    public static FileStream OpenRead(string p) { return new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }

    public Package(string path)
    {
        FilePath = path;
        using (FileStream fs = OpenRead(path))
        {
            byte[] h = ReadBytes(fs, 0, HeaderSize);
            if (h[0] != 0x20 || h[1] != 0x4B || h[2] != 0x41 || h[3] != 0x50) throw new InvalidDataException("This file is not an AMS2 package: " + Path.GetFileName(path));
            if (h[301] != 2) throw new InvalidDataException("Unknown package format: " + Path.GetFileName(path));
            int n = BitConverter.ToInt32(h, 8); sector = Math.Max(1, BitConverter.ToUInt32(h, 20)); tocSize = BitConverter.ToInt32(h, 280); sectionPos = BitConverter.ToInt32(h, 292); sectionSize = BitConverter.ToInt32(h, 296);
            byte[] encrypted = ReadBytes(fs, HeaderSize, tocSize), toc = null;
            foreach (string hx in PackageKeys.Hex)
            {
                byte[] k = Hex(hx), t = (byte[])encrypted.Clone(); Cipher(k, t, t.Length); bool ok = true;
                for (int i = 0; i < Math.Min(n, 8) && ok; i++)
                {
                    ulong pos = BitConverter.ToUInt64(t, i * RecordSize + 8); uint size = BitConverter.ToUInt32(t, i * RecordSize + 16);
                    ok = pos < (ulong)fs.Length && pos + size <= (ulong)fs.Length && t[i * RecordSize + 32] <= 4;
                }
                if (ok) { key = k; toc = t; break; }
            }
            if (key == null) throw new InvalidDataException("Couldn't read the index of package " + Path.GetFileName(path));
            for (int i = 0; i < n; i++)
            {
                int o = i * RecordSize; Entry e = new Entry();
                e.Uid = BitConverter.ToUInt64(toc, o); e.Pos = BitConverter.ToUInt64(toc, o + 8); e.Size = BitConverter.ToUInt32(toc, o + 16); e.FullSize = BitConverter.ToUInt32(toc, o + 20);
                e.Time = BitConverter.ToUInt64(toc, o + 24); e.Kind = toc[o + 32]; e.Pad = toc[o + 33]; e.Crc = BitConverter.ToUInt32(toc, o + 34); e.Ext = new byte[4]; Buffer.BlockCopy(toc, o + 38, e.Ext, 0, 4);
                Entries.Add(e); index[e.Uid] = e;
            }
            rest = new byte[tocSize - n * RecordSize]; Buffer.BlockCopy(toc, n * RecordSize, rest, 0, rest.Length);
        }
    }

    public bool Has(string name) { return index.ContainsKey(PathHash.Of(name)); }

    public byte[] Read(string name)
    {
        Entry e; if (!index.TryGetValue(PathHash.Of(name), out e)) return null;
        byte[] d; using (FileStream fs = OpenRead(FilePath)) d = ReadBytes(fs, (long)e.Pos, (int)e.Size);
        Cipher(key, d, d.Length);
        if (e.Kind == 0) return d;
        if (e.Kind != 1) throw new InvalidDataException("Unsupported compression in " + name);
        byte[] r = new byte[e.FullSize]; int start = d[0] == 0x78 ? 2 : 0;
        using (DeflateStream ds = new DeflateStream(new MemoryStream(d, start, d.Length - start), CompressionMode.Decompress))
        {
            int l = 0; while (l < r.Length) { int q = ds.Read(r, l, r.Length - l); if (q <= 0) throw new InvalidDataException("Incomplete file in the package: " + name); l += q; }
        }
        return r;
    }

    public string ReadText(string name) { byte[] b = Read(name); return b == null ? null : Encoding.GetEncoding(28591).GetString(b); }

    static byte[] Compress(byte[] d)
    {
        MemoryStream m = new MemoryStream(); m.WriteByte(0x78); m.WriteByte(0x9C);
        using (DeflateStream ds = new DeflateStream(m, CompressionLevel.Optimal, true)) ds.Write(d, 0, d.Length);
        uint a = 1, b = 0; foreach (byte x in d) { a = (a + x) % 65521; b = (b + a) % 65521; }
        uint ad = (b << 16) | a; m.WriteByte((byte)(ad >> 24)); m.WriteByte((byte)(ad >> 16)); m.WriteByte((byte)(ad >> 8)); m.WriteByte((byte)ad);
        return m.ToArray();
    }

    static uint[] table;
    static uint Crc32(byte[] d)
    {
        if (table == null) { uint[] t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; } table = t; }
        uint r = 0xFFFFFFFFu; foreach (byte b in d) r = table[(r ^ b) & 255] ^ (r >> 8); return r ^ 0xFFFFFFFFu;
    }

    byte[] Prepare(byte[] updated, Entry e) { byte[] c = e.Kind == 0 ? (byte[])updated.Clone() : Compress(updated); Cipher(key, c, c.Length); return c; }
    long RoomFor(Entry e) { long end = new FileInfo(FilePath).Length; foreach (Entry o in Entries) if (o.Pos > e.Pos && (long)o.Pos < end) end = (long)o.Pos; return end - (long)e.Pos; }
    /// <summary>Does the new file fit in the place of the old one, without moving the others?</summary>
    public bool Fits(string name, byte[] updated) { Entry e; return index.TryGetValue(PathHash.Of(name), out e) && Prepare(updated, e).Length <= RoomFor(e); }

    /// <summary>Block table: each block is a run of neighbouring files the game reads at once (first, how many, bytes).</summary>
    byte[] Blocks(byte[] tab)
    {
        tab = (byte[])tab.Clone(); int n = BitConverter.ToInt32(tab, 8); if (tab[0] != 0x44 || tab[1] != 0x48 || tab[2] != 0x53 || tab[3] != 0x41 || 16 + n * 16 > tab.Length) throw new InvalidDataException("Unknown block table in this package.");
        for (int i = 0; i < n; i++)
        {
            int o = 16 + i * 16, a = BitConverter.ToInt32(tab, o), q = BitConverter.ToInt32(tab, o + 4); if (q <= 0) continue; if (a < 0 || a + q > Entries.Count) throw new InvalidDataException("Invalid block table in this package.");
            Entry u = Entries[a + q - 1]; Buffer.BlockCopy(BitConverter.GetBytes((uint)(u.Pos + u.Size - Entries[a].Pos)), 0, tab, o + 8, 4);
        }
        return tab;
    }
    public bool InOrder() { for (int i = 1; i < Entries.Count; i++) if (Entries[i].Pos < Entries[i - 1].Pos) return false; return true; }
    public bool BlocksMatch() { if (sectionSize == 0) return true; byte[] a; using (FileStream f = OpenRead(FilePath)) a = ReadBytes(f, sectionPos, sectionSize); byte[] b = Blocks(a); for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

    /// <summary>Creates in <paramref name="target"/> a copy of the package with some inner files replaced. Never writes to the package it reads.
    /// The game needs the files in the same order: one file out of order freezes the loading. If the new file doesn't fit, the following ones are pushed forward.</summary>
    public void WriteCopy(string target, Dictionary<string, byte[]> changes)
    {
        if (!InOrder()) throw new InvalidDataException("This package is not in the expected order."); Package p = new Package(FilePath); Dictionary<Entry, byte[]> replacements = new Dictionary<Entry, byte[]>();
        foreach (KeyValuePair<string, byte[]> k in changes) { Entry e; if (!p.index.TryGetValue(PathHash.Of(k.Key), out e)) throw new InvalidDataException("The package doesn't have " + k.Key); replacements[e] = p.Prepare(k.Value, e); }
        using (FileStream source = OpenRead(FilePath)) using (FileStream fs = new FileStream(target, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            int total = p.Entries.Count; long[] start = new long[total + 1]; for (int i = 0; i < total; i++) start[i] = (long)p.Entries[i].Pos; start[total] = source.Length; long shift = 0;
            CopyBytes(source, 0, fs, start[0]);
            for (int i = 0; i < total; i++)
            {
                Entry e = p.Entries[i]; long room = start[i + 1] - start[i]; byte[] c; e.Pos = (ulong)(start[i] + shift);
                if (!replacements.TryGetValue(e, out c)) { CopyBytes(source, start[i], fs, room); continue; }
                fs.Write(c, 0, c.Length); e.Size = (uint)c.Length; e.Crc = ~Crc32(c); long used = room;
                if (c.Length > room) used = i == total - 1 ? c.Length : room + ((c.Length - room + p.sector - 1) / p.sector) * p.sector; else if (i == total - 1) used = c.Length;
                byte[] z = new byte[(int)(used - c.Length)]; fs.Write(z, 0, z.Length); shift += used - room;
            }
            foreach (KeyValuePair<string, byte[]> k in changes) p.index[PathHash.Of(k.Key)].FullSize = (uint)k.Value.Length;
            if (p.sectionSize > 0) { byte[] b = p.Blocks(ReadBytes(source, p.sectionPos, p.sectionSize)); fs.Position = p.sectionPos; fs.Write(b, 0, b.Length); }
            MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m);
            foreach (Entry e in p.Entries) { w.Write(e.Uid); w.Write(e.Pos); w.Write(e.Size); w.Write(e.FullSize); w.Write(e.Time); w.Write(e.Kind); w.Write(e.Pad); w.Write(e.Crc); w.Write(e.Ext); }
            w.Write(p.rest); byte[] toc = m.ToArray(); if (toc.Length != p.tocSize) throw new InvalidDataException("The index changed size."); Cipher(p.key, toc, toc.Length); fs.Position = HeaderSize; fs.Write(toc, 0, toc.Length);
        }
        Package check = new Package(target); if (!check.InOrder() || !check.BlocksMatch() || !check.ChecksumsMatch()) throw new InvalidDataException("The package check failed.");
        foreach (string name in changes.Keys) { byte[] a = changes[name], b = check.Read(name); if (b == null || a.Length != b.Length) throw new InvalidDataException("The check failed on " + name); for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) throw new InvalidDataException("The check failed on " + name); }
    }
    static void CopyBytes(Stream source, long pos, Stream dest, long n) { byte[] b = new byte[1 << 20]; source.Position = pos; while (n > 0) { int r = source.Read(b, 0, (int)Math.Min(b.Length, n)); if (r <= 0) throw new InvalidDataException("The package ended too early."); dest.Write(b, 0, r); n -= r; } }
    /// <summary>Checks the checksum of every file in the package.</summary>
    public bool ChecksumsMatch() { using (FileStream f = OpenRead(FilePath)) foreach (Entry e in Entries) if (~Crc32(ReadBytes(f, (long)e.Pos, (int)e.Size)) != e.Crc) return false; return true; }
}

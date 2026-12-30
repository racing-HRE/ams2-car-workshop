// Reads and edits tire.bin: the tire models the game uses for the player's car.
// Each model has tags (tire name, compound, front or rear) and points to a compound (TreadI.Flash). The grip is in the compound.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

class TireModel { public HashSet<string> Tags; public int Compound; public bool Wet; }

class Tires
{
    public const string TireBin = @"vehicles\physics\tires\hrdf\tire.bin";
    const int DataStart = 0x40, ModelSize = 128;
    // Found on 2026-12-24 by comparing the 222 compounds: soft always above hard, wet below dry; Fusca 0.35, GT3 0.71, Formula 0.86. The same number appears twice. Confirmed on track on 2026-12-25 (Opala 86 at 200%).
    static readonly int[] GripOffsets = { 16, 60 };
    readonly byte[] b; readonly int texts; public readonly List<TireModel> Models = new List<TireModel>();

    public Tires(byte[] file)
    {
        b = file; texts = DataStart + BitConverter.ToInt32(b, 0x10) + b[0x15] + BitConverter.ToInt32(b, 0x18) + b[0x1D]; int n = I(0), tab = I(8); if (n < 1 || n > 5000) throw new InvalidDataException("Unknown tire format.");
        for (int i = 0; i < n; i++)
        {
            int r = tab + 8 + i * ModelSize, q = I(r + 16), et = I(r + 24); if (q < 0 || q > 200) /* the default model has no tag */ throw new InvalidDataException("Unknown tire format.");
            TireModel m = new TireModel(); m.Tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase); for (int k = 0; k < q; k++) m.Tags.Add(ReadText(texts + I(et + k * 16 + 8)));
            m.Compound = I(r + 32); m.Wet = m.Tags.Contains("wet") || m.Tags.Contains("intermediate"); Models.Add(m);
        }
    }
    int I(int p) { return BitConverter.ToInt32(b, DataStart + p); }
    float F(int p) { return BitConverter.ToSingle(b, DataStart + p); }
    string ReadText(int p) { int e = Array.IndexOf(b, (byte)0, p); return Encoding.GetEncoding(28591).GetString(b, p, e - p); }

    public List<int> Compounds(string tire, bool wet) { return Models.Where(m => m.Wet == wet && m.Tags.Contains(tire)).Select(m => m.Compound).Distinct().ToList(); }
    /// <summary>Is the compound also used by this tire?</summary>
    public bool Uses(int compound, string tire) { return Models.Any(m => m.Compound == compound && m.Tags.Contains(tire)); }
    public bool Known(int compound) { return ReadText(DataStart + I(compound + 8)) == "TreadI.Flash" && F(compound + 16) == F(compound + 60) && F(compound + 16) > 0.05f && F(compound + 16) < 3; }
    public float GripOf(int compound) { return F(compound + 16); }

    /// <summary>Copy of the file with the grip of some compounds multiplied.</summary>
    public static byte[] Change(byte[] file, IEnumerable<int> compounds, double k)
    {
        byte[] n = (byte[])file.Clone(); foreach (int c in compounds) foreach (int o in GripOffsets) Buffer.BlockCopy(BitConverter.GetBytes((float)(BitConverter.ToSingle(file, DataStart + c + o) * k)), 0, n, DataStart + c + o, 4); return n;
    }

    // ------------------------------------------------------------------ tire that belongs to one car only
    /// <summary>Tags that are not tire names. Checked on 2026-12-25 in the 559 models: all the others are names.</summary>
    static readonly HashSet<string> CommonTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "front", "rear", "default", "soft", "medium", "hard", "wet", "intermediate", "qual" };
    const int Compound = 864;
    /// <summary>Gives a tire its own compounds, with the grip multiplied. If <paramref name="dest"/> is another name, the original tire stays as it is and the other name receives the copied models.
    /// New compounds and models go at the end: the numbers of the other tires don't change or move.</summary>
    public static byte[] MakeOwn(byte[] file, string source, string dest, double k)
    {
        // sections of the file: data, pointer positions, texts, text positions and the tail
        int n = BitConverter.ToInt32(file, 0x10), pr = DataStart + n + file[0x15], pn = BitConverter.ToInt32(file, 0x18), tx = pr + pn + file[0x1D], tn = BitConverter.ToInt32(file, 0x20), rt = tx + tn + file[0x25], rn = BitConverter.ToInt32(file, 0x28), fi = rt + rn + file[0x2D];
        Tires p = new Tires(file); bool same = Same(source, dest); if (!same && p.Models.Any(m => m.Tags.Contains(dest))) throw new InvalidDataException("This tire name is already in use.");
        List<int> mine = Enumerable.Range(0, p.Models.Count).Where(i => p.Models[i].Tags.Contains(source)).ToList(); if (mine.Count == 0) throw new InvalidDataException("This car has no tire models.");
        List<byte> d = new List<byte>(Slice(file, DataStart, n)), t = new List<byte>(Slice(file, tx, tn)); List<long> pts = new List<long>(); for (int i = 0; i < pn; i += 8) pts.Add(BitConverter.ToInt64(file, pr + i));
        List<long[]> tags = new List<long[]>(); for (int i = 0; i < rn; i += 16) tags.Add(new long[] { BitConverter.ToInt64(file, rt + i), BitConverter.ToInt64(file, rt + i + 8) });
        long[] oldPointers = pts.ToArray(); int tab = p.I(8), total = p.Models.Count, name = t.Count; if (!same) t.AddRange(Encoding.ASCII.GetBytes(dest.ToLowerInvariant() + "\0"));
        Func<int, int, int> copyBlock = delegate(int pos, int size) { while (d.Count % 16 != 0) d.Add(0); int start = d.Count; d.AddRange(Slice(file, DataStart + pos, size)); foreach (long q in oldPointers) if (q >= pos && q < pos + size) pts.Add(start + q - pos); return start; };
        // tags of a model: the ones of the car's tire, or the ones left for the others
        Func<int, bool, int[]> tagsFor = delegate(int i, bool own)
        {
            int r = tab + 8 + i * ModelSize, q = p.I(r + 16), et = p.I(r + 24), count = 0; while (d.Count % 16 != 0) d.Add(0); int start = d.Count;
            if (own && !same) { tags.Add(new long[] { d.Count, name }); d.AddRange(BitConverter.GetBytes((long)Lookup2(dest.ToLowerInvariant()))); d.AddRange(BitConverter.GetBytes((long)name)); count++; }
            for (int e = 0; e < q; e++)
            {
                int s = p.I(et + e * 16 + 8); string x = p.ReadText(p.texts + s); bool itsOwn = Same(x, source); if (own ? !CommonTags.Contains(x) && !(same && itsOwn) : itsOwn) continue;
                tags.Add(new long[] { d.Count, s }); d.AddRange(Slice(file, DataStart + et + e * 16, 16)); count++;
            }
            return new int[] { count, start };
        };
        Dictionary<int, int> comp = new Dictionary<int, int>();
        foreach (int c in mine.Select(i => p.Models[i].Compound).Distinct()) { if (!p.Known(c)) throw new InvalidDataException("Unknown tire format."); int updated = copyBlock(c, Compound); foreach (int o in GripOffsets) Put(d, updated + o, BitConverter.GetBytes((float)(p.F(c + o) * k))); comp[c] = updated; }
        // a model that already belongs to this tire only needs to point to the new compound. A shared model gets a copy
        List<int> shared = mine.Where(i => !same || p.Models[i].Tags.Any(x => !CommonTags.Contains(x) && !Same(x, source))).ToList(); Dictionary<int, int[]> ownTags = shared.ToDictionary(i => i, i => tagsFor(i, true)), otherTags = same ? shared.ToDictionary(i => i, i => tagsFor(i, false)) : new Dictionary<int, int[]>();
        Action<int, int[]> setTags = delegate(int m, int[] e) { Put(d, m + 16, BitConverter.GetBytes((long)e[0])); Put(d, m + 24, BitConverter.GetBytes((long)e[1])); };
        if (shared.Count > 0)
        {
            tab = copyBlock(tab, (total - 1) * ModelSize); foreach (KeyValuePair<int, int[]> e in otherTags) setTags(tab + 8 + e.Key * ModelSize, e.Value);
            foreach (int i in shared) { int m = copyBlock(p.I(8) + i * ModelSize, ModelSize) + 8; setTags(m, ownTags[i]); Put(d, m + 32, BitConverter.GetBytes((long)comp[p.Models[i].Compound])); }
            copyBlock(p.I(8) + (total - 1) * ModelSize, ModelSize); /* the last one is the game's default model: it stays at the end */ Put(d, 0, BitConverter.GetBytes((long)(total + shared.Count))); Put(d, 8, BitConverter.GetBytes((long)tab));
        }
        foreach (int i in mine.Except(shared)) Put(d, tab + 8 + i * ModelSize + 32, BitConverter.GetBytes((long)comp[p.Models[i].Compound]));
        pts.Sort(); tags.Sort((x, y) => x[0].CompareTo(y[0])); List<byte> f = new List<byte>(Slice(file, 0, DataStart));
        Section(f, 0x10, d); Section(f, 0x18, pts.SelectMany(x => BitConverter.GetBytes(x)).ToList()); Section(f, 0x20, t); Section(f, 0x28, tags.SelectMany(x => BitConverter.GetBytes(x[0]).Concat(BitConverter.GetBytes(x[1]))).ToList()); f.AddRange(Slice(file, fi, file.Length - fi)); return f.ToArray();
    }
    static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    static byte[] Slice(byte[] b, int p, int n) { byte[] r = new byte[n]; Buffer.BlockCopy(b, p, r, 0, n); return r; }
    static void Put(List<byte> d, int p, byte[] v) { for (int i = 0; i < v.Length; i++) d[p + i] = v[i]; }
    static void Section(List<byte> r, int field, List<byte> s) { Put(r, field, BitConverter.GetBytes(s.Count)); r.AddRange(s); int z = (16 - r.Count % 16) % 16; r[field + 5] = (byte)z; r.AddRange(new byte[z]); }
    /// <summary>Hash of the tags: lookup2 (Bob Jenkins) of the text in lower case.</summary>
    static uint Lookup2(string s)
    {
        byte[] k = Encoding.ASCII.GetBytes(s); uint a = 0x9e3779b9, b = a, c = 0; int p = 0, l = k.Length;
        unchecked
        {
            while (l >= 12) { a += BitConverter.ToUInt32(k, p); b += BitConverter.ToUInt32(k, p + 4); c += BitConverter.ToUInt32(k, p + 8); Mix(ref a, ref b, ref c); p += 12; l -= 12; }
            c += (uint)k.Length; for (int i = 0; i < l; i++) { if (i < 4) a += (uint)k[p + i] << (8 * i); else if (i < 8) b += (uint)k[p + i] << (8 * (i - 4)); else c += (uint)k[p + i] << (8 * (i - 7)); } Mix(ref a, ref b, ref c); return c;
        }
    }
    static void Mix(ref uint a, ref uint b, ref uint c)
    {
        unchecked { a -= b; a -= c; a ^= c >> 13; b -= c; b -= a; b ^= a << 8; c -= a; c -= b; c ^= b >> 13; a -= b; a -= c; a ^= c >> 12; b -= c; b -= a; b ^= a << 16; c -= a; c -= b; c ^= b >> 5; a -= b; a -= c; a ^= c >> 3; b -= c; b -= a; b ^= a << 10; c -= a; c -= b; c ^= b >> 15; }
    }
}

// Reads and edits the physics files: car index (.vdfm), chassis (.cdfbin) and engine (.edfbin).
using System;
using System.Collections.Generic;
using System.Text;

class FieldValue { public char Kind; public int Pos; public double V; }

static class Physics
{
    const string Kinds = "Bifh";
    static readonly int[] Sizes = { 1, 4, 4, 2 };
    public static readonly byte[] MassCode = { 0x67, 0x0B, 0x57, 0xAB }, CgHeightCode = { 0x18, 0x24, 0xEA, 0xA8 }, RearWeightCode = { 0xBE, 0xBA, 0x67, 0x7B }, DragCode = { 0x33, 0x63, 0xED, 0xFD };
    static readonly byte[] TorqueCode = { 0x8B, 0x0A, 0xB7, 0x71 };

    static FieldValue ReadOne(byte[] b, int p, int t)
    {
        FieldValue v = new FieldValue(); v.Kind = Kinds[t]; v.Pos = p;
        v.V = t == 0 ? b[p] : t == 1 ? BitConverter.ToInt32(b, p) : t == 2 ? BitConverter.ToSingle(b, p) : BitConverter.ToInt16(b, p); return v;
    }

    static void Put(byte[] b, FieldValue v, double newValue)
    {
        byte[] x;
        if (v.Kind == 'f') x = BitConverter.GetBytes((float)newValue);
        else if (v.Kind == 'i') x = BitConverter.GetBytes((int)Math.Round(newValue));
        else if (v.Kind == 'h') x = BitConverter.GetBytes((short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(newValue))));
        else x = new byte[] { (byte)Math.Max(0, Math.Min(255, Math.Round(newValue))) };
        Buffer.BlockCopy(x, 0, b, v.Pos, x.Length);
    }

    static List<FieldValue> ReadList(byte[] b, int p)
    {
        int s; if ((b[p] & 15) <= 2) { s = b[p]; p += 1; } else { s = BitConverter.ToUInt16(b, p); p += 2; }
        List<FieldValue> r = new List<FieldValue>();
        for (int k = 0; k < (s & 15); k++) { int t = (s >> (4 + 2 * k)) & 3; if (p + Sizes[t] > b.Length) return null; r.Add(ReadOne(b, p, t)); p += Sizes[t]; }
        return r;
    }

    static int Find(byte[] b, byte[] c, int source)
    {
        for (int i = source; i <= b.Length - c.Length; i++) { if (b[i] == c[0] && b[i + 1] == c[1] && b[i + 2] == c[2] && b[i + 3] == c[3]) return i; }
        return -1;
    }

    /// <summary>First value of the field, or null if the file has no such field stored as an editable number.</summary>
    public static FieldValue Field(byte[] b, byte[] code)
    {
        for (int i = Find(b, code, 1); i > 0; i = Find(b, code, i + 1))
        {
            byte t = b[i - 1]; int p = i + 4; if (p + 4 > b.Length) return null;
            if (t == 0x20) return ReadOne(b, p, 0); if (t == 0x21) return ReadOne(b, p, 3); if (t == 0x22) return ReadOne(b, p, 2); if (t == 0x23) return ReadOne(b, p, 1);
            if (t == 0x24) { List<FieldValue> l = ReadList(b, p); if (l != null && l.Count > 0) return l[0]; }
        }
        return null;
    }

    public static void Change(byte[] b, byte[] code, double newValue, string name)
    {
        FieldValue v = Field(b, code); if (v == null || v.Kind == 'B') throw new InvalidOperationException("This can't be changed on this car: " + name + ".");
        Put(b, v, newValue);
    }

    /// <summary>Brake force (BRAKETORQUE), one value per wheel: front ones, then rear ones. Found on 2026-12-25; four values in all 536 cars. Karts without front brakes store zero in a way that can't be edited, so those wheels are left out.</summary>
    static readonly byte[] BrakeCode = { 0x4B, 0xA4, 0x81, 0x7A };
    public static List<FieldValue> Brakes(byte[] b)
    {
        List<FieldValue> r = new List<FieldValue>();
        for (int i = Find(b, BrakeCode, 1); i > 0; i = Find(b, BrakeCode, i + 4)) { int p = i + 4, t = b[i - 1] == 0x20 ? 0 : b[i - 1] == 0x21 ? 1 /* 32-bit integer */ : b[i - 1] == 0x22 ? 2 : -1; if (t >= 0 && p + Sizes[t] <= b.Length) r.Add(ReadOne(b, p, t)); }
        return r;
    }
    /// <summary>Highest percentage that still fits in the field (255 on karts).</summary>
    public static double BrakeLimit(List<FieldValue> f)
    {
        double m = 500; foreach (FieldValue v in f) if (v.V > 0) m = Math.Min(m, v.Kind == 'B' ? 25500 / v.V : m); return Math.Floor(m / 5) * 5;
    }
    public static void ScaleBrakes(byte[] b, double k)
    {
        List<FieldValue> f = Brakes(b); if (f.Count == 0) throw new InvalidOperationException("This can't be changed on this car: brake force."); foreach (FieldValue v in f) Put(b, v, v.V * k);
    }

    // ------------------------------------------------------------------ downforce
    // Found on 2026-12-25. A wing pushes with (base + per setting step + squared) x speed squared, in N with m/s; negative is down. The diffuser adds the first number of DIFFUSERBASE.
    // The front wing is measured from the front axle and the rear wing from the rear axle (on 347 cars the front one is less than half a wheelbase away).
    static readonly byte[] FrontWing = { 0x23, 0xEC, 0x21, 0x2A }, RearWing = { 0x83, 0xD3, 0x85, 0xB9 }, FrontRange = { 0xAD, 0x3C, 0x20, 0x13 }, FrontSetting = { 0x06, 0xA3, 0x1F, 0x94 }, RearRange = { 0x15, 0x76, 0x54, 0x86 }, RearSetting = { 0x8A, 0x98, 0xEB, 0x35 }, Diffuser = { 0xBE, 0x0F, 0x28, 0x99 }, FrontPlace = { 0xEB, 0xDD, 0xA8, 0x12 }, RearPlace = { 0x17, 0x44, 0xED, 0x31 };
    const double Kg200 = 3086.42 / 9.80665, Wheelbase = 2.7;
    static double Number(FieldValue v) { return v.Kind == 'B' ? (sbyte)(byte)v.V : v.V; }
    /// <summary>Position of the list field (at its kind byte) and its values, or null.</summary>
    static List<FieldValue> FindList(byte[] b, byte[] code, out int pos)
    {
        for (pos = Find(b, code, 1); pos > 0; pos = Find(b, code, pos + 1)) if ((b[pos - 1] & 0x7F) == 0x24) { List<FieldValue> l = ReadList(b, pos + 4); pos--; return l; }
        return null;
    }
    static double Item(List<FieldValue> l, int i) { return l != null && l.Count > i ? Number(l[i]) : 0; }
    static double WingLift(byte[] b, byte[] wing, byte[] range, byte[] setting)
    {
        int x; List<FieldValue> l = FindList(b, wing, out x), f = FindList(b, range, out x); FieldValue v = Field(b, setting); double r = Item(f, 0) + Item(f, 1) * (v == null ? 0 : v.V); return Item(l, 0) + Item(l, 1) * r + Item(l, 2) * r * r;
    }
    /// <summary>Kilograms of air load on the car at 200 km/h, with the default setup.</summary>
    public static double DownforceOf(byte[] b) { int x; return -Kg200 * (WingLift(b, FrontWing, FrontRange, FrontSetting) + WingLift(b, RearWing, RearRange, RearSetting) + Item(FindList(b, Diffuser, out x), 0)); }
    public static bool HasDownforce(byte[] b) { int x; List<FieldValue> d = FindList(b, FrontWing, out x), t = FindList(b, RearWing, out x); return d != null && t != null && d.Count == 3 && t.Count == 3; }

    /// <summary>Adds kilograms of downforce at 200 km/h, split between the axles. The file may grow: a zero takes 1 byte and a fractional number takes 4.</summary>
    public static byte[] AddDownforce(byte[] b, double kg, double rear)
    {
        if (!HasDownforce(b)) throw new InvalidOperationException("This can't be changed on this car: downforce.");
        int x; double c = -kg / Kg200, a = Math.Max(0, -Item(FindList(b, FrontPlace, out x), 2)) / Wheelbase, t = Math.Max(0, Item(FindList(b, RearPlace, out x), 2)) / Wheelbase, share = Math.Max(0, Math.Min(1, (rear + a) / (1 + a + t)));
        return AddToWing(AddToWing(b, FrontWing, FrontPlace, c * (1 - share)), RearWing, RearPlace, c * share);
    }
    static byte[] AddToWing(byte[] b, byte[] wing, byte[] place, double c)
    {
        int p, x; List<FieldValue> l = FindList(b, wing, out p); int end = l[2].Pos + Sizes[Kinds.IndexOf(l[2].Kind)]; bool noPlace = FindList(b, place, out x) == null;
        List<byte> n = new List<byte>(); for (int i = 0; i < p + 5; i++) n.Add(b[i]);
        int s = 3 | 2 << 4 | Kinds.IndexOf(l[1].Kind) << 6 | Kinds.IndexOf(l[2].Kind) << 8; n.Add((byte)s); n.Add((byte)(s >> 8)); n.AddRange(BitConverter.GetBytes((float)(Number(l[0]) + c)));
        for (int i = l[1].Pos; i < end; i++) n.Add(b[i]);
        if (noPlace) { n.Add(0x24); n.AddRange(place); n.AddRange(new byte[] { 3, 0, 0, 0, 0 }); } // wing right above the axle
        int growth = n.Count - end; for (int i = end; i < b.Length; i++) n.Add(b[i]); byte[] r = n.ToArray();
        // header: file size, size of the fields and start of the texts
        foreach (int o in new int[] { 8, 20, 36 }) Buffer.BlockCopy(BitConverter.GetBytes(BitConverter.ToInt32(b, o) + growth), 0, r, o, 4);
        return r;
    }

    /// <summary>Rows of the torque curve: engine speed and torque.</summary>
    public static List<FieldValue[]> TorqueCurve(byte[] b)
    {
        List<FieldValue[]> r = new List<FieldValue[]>();
        for (int i = Find(b, TorqueCode, 1); i > 0; i = Find(b, TorqueCode, i + 4))
        {
            if (b[i - 1] != 0x24 || i + 6 > b.Length) continue;
            List<FieldValue> l = ReadList(b, i + 4); if (l != null && l.Count >= 3) r.Add(new FieldValue[] { l[0], l[2] });
        }
        return r;
    }

    public static double Horsepower(List<FieldValue[]> c) { double m = 0; foreach (FieldValue[] x in c) m = Math.Max(m, x[0].V * x[1].V / 7120.9); return m; }

    /// <summary>Rounds the number so it compresses better. With 10 bits the error stays below 0.1%.</summary>
    static double RoundBits(double v, int bits) { if (bits >= 23 || v == 0) return v; double e = Math.Pow(2, bits - Math.Floor(Math.Log(Math.Abs(v), 2))); return Math.Round(v * e) / e; }

    public static void ScaleTorque(byte[] b, double k, int bits)
    {
        List<FieldValue[]> c = TorqueCurve(b); if (c.Count < 2) throw new InvalidOperationException("Couldn't find this engine's torque curve.");
        foreach (FieldValue[] x in c) if (x[1].V > 0) Put(b, x[1], RoundBits(x[1].V * k, bits));
    }
}

/// <summary>Car index: says which engine, chassis and tire files the car uses.</summary>
class CarIndex
{
    public const int Chassis = 0x08, Engine = 0x18, Turbo = 0x28, Tire = 0x58;
    byte[] header, data, texts, map, end;
    static int I(byte[] b, int p) { return BitConverter.ToInt32(b, p); }
    static byte[] Slice(byte[] b, int p, int n) { byte[] r = new byte[n]; Buffer.BlockCopy(b, p, r, 0, n); return r; }

    public CarIndex(byte[] b)
    {
        header = Slice(b, 0, 0x30); int n = I(b, 0x10), s = 0x30 + n + b[0x15], sl = I(b, 0x18), m = s + sl + b[0x1D], ml = I(b, 0x20), f = m + ml + b[0x25];
        data = Slice(b, 0x30, n); texts = Slice(b, s, sl); map = Slice(b, m, ml); end = Slice(b, f, I(b, 0x28));
    }
    public bool Uses(int field) { for (int i = 0; i + 8 <= map.Length; i += 8) if (I(map, i) == field) return true; return false; }
    public string Name(int field) { int a = I(data, field), e = Array.IndexOf(texts, (byte)0, a); return Encoding.GetEncoding(28591).GetString(texts, a, e - a); }
    public void Point(int field, string name)
    {
        byte[] t = Encoding.ASCII.GetBytes(name + "\0"), n = new byte[texts.Length + t.Length]; Buffer.BlockCopy(texts, 0, n, 0, texts.Length); Buffer.BlockCopy(t, 0, n, texts.Length, t.Length);
        Buffer.BlockCopy(BitConverter.GetBytes(texts.Length), 0, data, field, 4); texts = n;
    }
    static int Padding(int n) { return (16 - n % 16) % 16; }
    public byte[] Build(ulong hash)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(hash), 0, header, 8, 8); Buffer.BlockCopy(BitConverter.GetBytes(texts.Length), 0, header, 0x18, 4); header[0x1D] = (byte)Padding(texts.Length);
        Buffer.BlockCopy(BitConverter.GetBytes(map.Length), 0, header, 0x20, 4); header[0x25] = (byte)Padding(map.Length);
        List<byte> r = new List<byte>(); r.AddRange(header); r.AddRange(data); r.AddRange(new byte[header[0x15]]); r.AddRange(texts); r.AddRange(new byte[Padding(texts.Length)]); r.AddRange(map); r.AddRange(new byte[Padding(map.Length)]); r.AddRange(end); r.AddRange(new byte[Padding(end.Length)]);
        return r.ToArray();
    }
}

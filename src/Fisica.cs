// Leitura e edição dos arquivos de física: índice do carro (.vdfm), chassi (.cdfbin) e motor (.edfbin).
using System;
using System.Collections.Generic;
using System.Text;

class Valor { public char Tipo; public int Pos; public double V; }

static class Fisica
{
    const string Tipos = "Bifh";
    static readonly int[] Tam = { 1, 4, 4, 2 };
    public static readonly byte[] Massa = { 0x67, 0x0B, 0x57, 0xAB }, AlturaPeso = { 0x18, 0x24, 0xEA, 0xA8 }, PesoTras = { 0xBE, 0xBA, 0x67, 0x7B }, Arrasto = { 0x33, 0x63, 0xED, 0xFD };
    static readonly byte[] Torque = { 0x8B, 0x0A, 0xB7, 0x71 };

    static Valor Um(byte[] b, int p, int t)
    {
        Valor v = new Valor(); v.Tipo = Tipos[t]; v.Pos = p;
        v.V = t == 0 ? b[p] : t == 1 ? BitConverter.ToInt32(b, p) : t == 2 ? BitConverter.ToSingle(b, p) : BitConverter.ToInt16(b, p); return v;
    }

    static void Poe(byte[] b, Valor v, double novo)
    {
        byte[] x;
        if (v.Tipo == 'f') x = BitConverter.GetBytes((float)novo);
        else if (v.Tipo == 'i') x = BitConverter.GetBytes((int)Math.Round(novo));
        else if (v.Tipo == 'h') x = BitConverter.GetBytes((short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(novo))));
        else x = new byte[] { (byte)Math.Max(0, Math.Min(255, Math.Round(novo))) };
        Buffer.BlockCopy(x, 0, b, v.Pos, x.Length);
    }

    static List<Valor> Composto(byte[] b, int p)
    {
        int s; if ((b[p] & 15) <= 2) { s = b[p]; p += 1; } else { s = BitConverter.ToUInt16(b, p); p += 2; }
        List<Valor> r = new List<Valor>();
        for (int k = 0; k < (s & 15); k++) { int t = (s >> (4 + 2 * k)) & 3; if (p + Tam[t] > b.Length) return null; r.Add(Um(b, p, t)); p += Tam[t]; }
        return r;
    }

    static int Acha(byte[] b, byte[] c, int de)
    {
        for (int i = de; i <= b.Length - c.Length; i++) { if (b[i] == c[0] && b[i + 1] == c[1] && b[i + 2] == c[2] && b[i + 3] == c[3]) return i; }
        return -1;
    }

    /// <summary>Primeiro valor do campo, ou null se o arquivo não tiver o campo gravado com um número editável.</summary>
    public static Valor Campo(byte[] b, byte[] cod)
    {
        for (int i = Acha(b, cod, 1); i > 0; i = Acha(b, cod, i + 1))
        {
            byte t = b[i - 1]; int p = i + 4; if (p + 4 > b.Length) return null;
            if (t == 0x20) return Um(b, p, 0); if (t == 0x21) return Um(b, p, 3); if (t == 0x22) return Um(b, p, 2); if (t == 0x23) return Um(b, p, 1);
            if (t == 0x24) { List<Valor> l = Composto(b, p); if (l != null && l.Count > 0) return l[0]; }
        }
        return null;
    }

    public static void Muda(byte[] b, byte[] cod, double novo, string nome)
    {
        Valor v = Campo(b, cod); if (v == null || v.Tipo == 'B') throw new InvalidOperationException("This can't be changed on this car: " + nome + ".");
        Poe(b, v, novo);
    }

    /// <summary>Força do freio (BRAKETORQUE), um valor por roda: dianteiras e depois traseiras. Achado em 25/12/2026; quatro valores nos 536 carros. Kart sem freio na dianteira grava zero de um jeito que não dá para editar, e fica fora da lista.</summary>
    static readonly byte[] Freio = { 0x4B, 0xA4, 0x81, 0x7A };
    public static List<Valor> Freios(byte[] b)
    {
        List<Valor> r = new List<Valor>();
        for (int i = Acha(b, Freio, 1); i > 0; i = Acha(b, Freio, i + 4)) { int p = i + 4, t = b[i - 1] == 0x20 ? 0 : b[i - 1] == 0x21 ? 1 /* inteiro de 32 bits */ : b[i - 1] == 0x22 ? 2 : -1; if (t >= 0 && p + Tam[t] <= b.Length) r.Add(Um(b, p, t)); }
        return r;
    }
    /// <summary>Até que porcentagem dá para subir sem passar do que cabe no campo (255 nos karts).</summary>
    public static double FreioMaximo(List<Valor> f)
    {
        double m = 500; foreach (Valor v in f) if (v.V > 0) m = Math.Min(m, v.Tipo == 'B' ? 25500 / v.V : m); return Math.Floor(m / 5) * 5;
    }
    public static void MultiplicaFreio(byte[] b, double k)
    {
        List<Valor> f = Freios(b); if (f.Count == 0) throw new InvalidOperationException("This can't be changed on this car: brake force."); foreach (Valor v in f) Poe(b, v, v.V * k);
    }

    // ------------------------------------------------------------------ pressão do ar
    // Achada em 25/12/2026. A asa empurra com (base + por ponto do acerto + quadrado) x velocidade ao quadrado, em N com m/s; negativo é para baixo. O difusor soma o primeiro número de DIFFUSERBASE.
    // A dianteira é medida do eixo dianteiro e a traseira do eixo traseiro (347 carros têm a dianteira a menos de meio entre-eixos).
    static readonly byte[] AsaD = { 0x23, 0xEC, 0x21, 0x2A }, AsaT = { 0x83, 0xD3, 0x85, 0xB9 }, FaixaD = { 0xAD, 0x3C, 0x20, 0x13 }, PontoD = { 0x06, 0xA3, 0x1F, 0x94 }, FaixaT = { 0x15, 0x76, 0x54, 0x86 }, PontoT = { 0x8A, 0x98, 0xEB, 0x35 }, Difusor = { 0xBE, 0x0F, 0x28, 0x99 }, LugarD = { 0xEB, 0xDD, 0xA8, 0x12 }, LugarT = { 0x17, 0x44, 0xED, 0x31 };
    const double Kg200 = 3086.42 / 9.80665, EntreEixos = 2.7;
    static double Num(Valor v) { return v.Tipo == 'B' ? (sbyte)(byte)v.V : v.V; }
    /// <summary>Posição do campo composto (no byte do tipo) e os valores, ou null.</summary>
    static List<Valor> Lista(byte[] b, byte[] cod, out int pos)
    {
        for (pos = Acha(b, cod, 1); pos > 0; pos = Acha(b, cod, pos + 1)) if ((b[pos - 1] & 0x7F) == 0x24) { List<Valor> l = Composto(b, pos + 4); pos--; return l; }
        return null;
    }
    static double Elem(List<Valor> l, int i) { return l != null && l.Count > i ? Num(l[i]) : 0; }
    static double Asa(byte[] b, byte[] asa, byte[] faixa, byte[] ponto)
    {
        int x; List<Valor> l = Lista(b, asa, out x), f = Lista(b, faixa, out x); Valor v = Campo(b, ponto); double r = Elem(f, 0) + Elem(f, 1) * (v == null ? 0 : v.V); return Elem(l, 0) + Elem(l, 1) * r + Elem(l, 2) * r * r;
    }
    /// <summary>Quilos com que o ar empurra o carro para baixo a 200 km/h, no acerto padrão.</summary>
    public static double Pressao(byte[] b) { int x; return -Kg200 * (Asa(b, AsaD, FaixaD, PontoD) + Asa(b, AsaT, FaixaT, PontoT) + Elem(Lista(b, Difusor, out x), 0)); }
    public static bool TemPressao(byte[] b) { int x; List<Valor> d = Lista(b, AsaD, out x), t = Lista(b, AsaT, out x); return d != null && t != null && d.Count == 3 && t.Count == 3; }

    /// <summary>Soma quilos de pressão a 200 km/h, repartidos entre os eixos. O arquivo pode crescer: um zero ocupa 1 byte e um número quebrado, 4.</summary>
    public static byte[] SomaPressao(byte[] b, double kg, double tras)
    {
        if (!TemPressao(b)) throw new InvalidOperationException("This can't be changed on this car: downforce.");
        int x; double c = -kg / Kg200, a = Math.Max(0, -Elem(Lista(b, LugarD, out x), 2)) / EntreEixos, t = Math.Max(0, Elem(Lista(b, LugarT, out x), 2)) / EntreEixos, parte = Math.Max(0, Math.Min(1, (tras + a) / (1 + a + t)));
        return SomaAsa(SomaAsa(b, AsaD, LugarD, c * (1 - parte)), AsaT, LugarT, c * parte);
    }
    static byte[] SomaAsa(byte[] b, byte[] asa, byte[] lugar, double c)
    {
        int p, x; List<Valor> l = Lista(b, asa, out p); int fim = l[2].Pos + Tam[Tipos.IndexOf(l[2].Tipo)]; bool semLugar = Lista(b, lugar, out x) == null;
        List<byte> n = new List<byte>(); for (int i = 0; i < p + 5; i++) n.Add(b[i]);
        int s = 3 | 2 << 4 | Tipos.IndexOf(l[1].Tipo) << 6 | Tipos.IndexOf(l[2].Tipo) << 8; n.Add((byte)s); n.Add((byte)(s >> 8)); n.AddRange(BitConverter.GetBytes((float)(Num(l[0]) + c)));
        for (int i = l[1].Pos; i < fim; i++) n.Add(b[i]);
        if (semLugar) { n.Add(0x24); n.AddRange(lugar); n.AddRange(new byte[] { 3, 0, 0, 0, 0 }); } // asa em cima do eixo
        int cresceu = n.Count - fim; for (int i = fim; i < b.Length; i++) n.Add(b[i]); byte[] r = n.ToArray();
        // cabeçalho: tamanho do arquivo, tamanho dos campos e começo dos textos
        foreach (int o in new int[] { 8, 20, 36 }) Buffer.BlockCopy(BitConverter.GetBytes(BitConverter.ToInt32(b, o) + cresceu), 0, r, o, 4);
        return r;
    }

    /// <summary>Linhas da curva de torque: rotação e torque.</summary>
    public static List<Valor[]> Curva(byte[] b)
    {
        List<Valor[]> r = new List<Valor[]>();
        for (int i = Acha(b, Torque, 1); i > 0; i = Acha(b, Torque, i + 4))
        {
            if (b[i - 1] != 0x24 || i + 6 > b.Length) continue;
            List<Valor> l = Composto(b, i + 4); if (l != null && l.Count >= 3) r.Add(new Valor[] { l[0], l[2] });
        }
        return r;
    }

    public static double Cavalos(List<Valor[]> c) { double m = 0; foreach (Valor[] x in c) m = Math.Max(m, x[0].V * x[1].V / 7120.9); return m; }

    /// <summary>Arredonda para caber melhor quando comprimido. Com 10 bits o erro fica abaixo de 0,1%.</summary>
    static double Arredonda(double v, int bits) { if (bits >= 23 || v == 0) return v; double e = Math.Pow(2, bits - Math.Floor(Math.Log(Math.Abs(v), 2))); return Math.Round(v * e) / e; }

    public static void MultiplicaTorque(byte[] b, double k, int bits)
    {
        List<Valor[]> c = Curva(b); if (c.Count < 2) throw new InvalidOperationException("Couldn't find this engine's torque curve.");
        foreach (Valor[] x in c) if (x[1].V > 0) Poe(b, x[1], Arredonda(x[1].V * k, bits));
    }
}

/// <summary>Índice do carro: diz qual arquivo de motor, chassi e pneu ele usa.</summary>
class Indice
{
    public const int Chassi = 0x08, Motor = 0x18, Turbo = 0x28, Pneu = 0x58;
    byte[] cab, dados, textos, mapa, fim;
    static int I(byte[] b, int p) { return BitConverter.ToInt32(b, p); }
    static byte[] Parte(byte[] b, int p, int n) { byte[] r = new byte[n]; Buffer.BlockCopy(b, p, r, 0, n); return r; }

    public Indice(byte[] b)
    {
        cab = Parte(b, 0, 0x30); int n = I(b, 0x10), s = 0x30 + n + b[0x15], sl = I(b, 0x18), m = s + sl + b[0x1D], ml = I(b, 0x20), f = m + ml + b[0x25];
        dados = Parte(b, 0x30, n); textos = Parte(b, s, sl); mapa = Parte(b, m, ml); fim = Parte(b, f, I(b, 0x28));
    }
    public bool Usa(int campo) { for (int i = 0; i + 8 <= mapa.Length; i += 8) if (I(mapa, i) == campo) return true; return false; }
    public string Nome(int campo) { int a = I(dados, campo), e = Array.IndexOf(textos, (byte)0, a); return Encoding.GetEncoding(28591).GetString(textos, a, e - a); }
    public void Aponta(int campo, string nome)
    {
        byte[] t = Encoding.ASCII.GetBytes(nome + "\0"), n = new byte[textos.Length + t.Length]; Buffer.BlockCopy(textos, 0, n, 0, textos.Length); Buffer.BlockCopy(t, 0, n, textos.Length, t.Length);
        Buffer.BlockCopy(BitConverter.GetBytes(textos.Length), 0, dados, campo, 4); textos = n;
    }
    static int Resto(int n) { return (16 - n % 16) % 16; }
    public byte[] Grava(ulong codigo)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(codigo), 0, cab, 8, 8); Buffer.BlockCopy(BitConverter.GetBytes(textos.Length), 0, cab, 0x18, 4); cab[0x1D] = (byte)Resto(textos.Length);
        Buffer.BlockCopy(BitConverter.GetBytes(mapa.Length), 0, cab, 0x20, 4); cab[0x25] = (byte)Resto(mapa.Length);
        List<byte> r = new List<byte>(); r.AddRange(cab); r.AddRange(dados); r.AddRange(new byte[cab[0x15]]); r.AddRange(textos); r.AddRange(new byte[Resto(textos.Length)]); r.AddRange(mapa); r.AddRange(new byte[Resto(mapa.Length)]); r.AddRange(fim); r.AddRange(new byte[Resto(fim.Length)]);
        return r.ToArray();
    }
}

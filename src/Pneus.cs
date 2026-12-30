// Leitura e edição do tire.bin: os modelos de pneu que o jogo usa para o carro do jogador.
// Cada modelo tem etiquetas (nome do pneu, composto, dianteiro ou traseiro) e aponta para um composto (TreadI.Flash). A aderência fica no composto.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

class ModeloPneu { public HashSet<string> Etiquetas; public int Composto; public bool Chuva; }

class Pneus
{
    public const string Arquivo = @"vehicles\physics\tires\hrdf\tire.bin";
    const int Dados = 0x40, Modelo = 128;
    // Achada em 24/12/2026 comparando os 222 compostos: macio sempre maior que duro, chuva menor que seco; Fusca 0,35, GT3 0,71, Fórmula 0,86. O mesmo número aparece duas vezes. Confirmada na pista em 25/12/2026 (Opala 86 a 200%).
    static readonly int[] Aderencia = { 16, 60 };
    readonly byte[] b; readonly int textos; public readonly List<ModeloPneu> Modelos = new List<ModeloPneu>();

    public Pneus(byte[] arq)
    {
        b = arq; textos = Dados + BitConverter.ToInt32(b, 0x10) + b[0x15] + BitConverter.ToInt32(b, 0x18) + b[0x1D]; int n = I(0), tab = I(8); if (n < 1 || n > 5000) throw new InvalidDataException("Unknown tire format.");
        for (int i = 0; i < n; i++)
        {
            int r = tab + 8 + i * Modelo, q = I(r + 16), et = I(r + 24); if (q < 0 || q > 200) /* o modelo padrão não tem etiqueta */ throw new InvalidDataException("Unknown tire format.");
            ModeloPneu m = new ModeloPneu(); m.Etiquetas = new HashSet<string>(StringComparer.OrdinalIgnoreCase); for (int k = 0; k < q; k++) m.Etiquetas.Add(Texto(textos + I(et + k * 16 + 8)));
            m.Composto = I(r + 32); m.Chuva = m.Etiquetas.Contains("wet") || m.Etiquetas.Contains("intermediate"); Modelos.Add(m);
        }
    }
    int I(int p) { return BitConverter.ToInt32(b, Dados + p); }
    float F(int p) { return BitConverter.ToSingle(b, Dados + p); }
    string Texto(int p) { int e = Array.IndexOf(b, (byte)0, p); return Encoding.GetEncoding(28591).GetString(b, p, e - p); }

    public List<int> Compostos(string pneu, bool chuva) { return Modelos.Where(m => m.Chuva == chuva && m.Etiquetas.Contains(pneu)).Select(m => m.Composto).Distinct().ToList(); }
    /// <summary>O composto também é usado por algum destes pneus?</summary>
    public bool Usa(int composto, string pneu) { return Modelos.Any(m => m.Composto == composto && m.Etiquetas.Contains(pneu)); }
    public bool Conhecido(int composto) { return Texto(Dados + I(composto + 8)) == "TreadI.Flash" && F(composto + 16) == F(composto + 60) && F(composto + 16) > 0.05f && F(composto + 16) < 3; }
    public float Valor(int composto) { return F(composto + 16); }

    /// <summary>Cópia do arquivo com a aderência de alguns compostos multiplicada.</summary>
    public static byte[] Muda(byte[] arq, IEnumerable<int> compostos, double k)
    {
        byte[] n = (byte[])arq.Clone(); foreach (int c in compostos) foreach (int o in Aderencia) Buffer.BlockCopy(BitConverter.GetBytes((float)(BitConverter.ToSingle(arq, Dados + c + o) * k)), 0, n, Dados + c + o, 4); return n;
    }

    // ------------------------------------------------------------------ pneu só do carro
    /// <summary>Etiquetas que não são nome de pneu. Conferidas em 25/12/2026 nos 559 modelos: todas as outras são nomes.</summary>
    static readonly HashSet<string> Comuns = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "front", "rear", "default", "soft", "medium", "hard", "wet", "intermediate", "qual" };
    const int Composto = 864;
    /// <summary>Dá a um pneu compostos só dele, com a aderência multiplicada. Se <paramref name="para"/> for outro nome, o pneu original fica como está e o outro nome recebe os modelos copiados.
    /// Compostos e modelos novos entram no fim: os números dos outros pneus não mudam nem saem do lugar.</summary>
    public static byte[] Proprio(byte[] arq, string de, string para, double k)
    {
        // seções do arquivo: dados, posições dos ponteiros, textos, posições dos textos e o fim
        int n = BitConverter.ToInt32(arq, 0x10), pr = Dados + n + arq[0x15], pn = BitConverter.ToInt32(arq, 0x18), tx = pr + pn + arq[0x1D], tn = BitConverter.ToInt32(arq, 0x20), rt = tx + tn + arq[0x25], rn = BitConverter.ToInt32(arq, 0x28), fi = rt + rn + arq[0x2D];
        Pneus p = new Pneus(arq); bool mesmo = Igual(de, para); if (!mesmo && p.Modelos.Any(m => m.Etiquetas.Contains(para))) throw new InvalidDataException("This tire name is already in use.");
        List<int> meus = Enumerable.Range(0, p.Modelos.Count).Where(i => p.Modelos[i].Etiquetas.Contains(de)).ToList(); if (meus.Count == 0) throw new InvalidDataException("This car has no tire models.");
        List<byte> d = new List<byte>(Parte(arq, Dados, n)), t = new List<byte>(Parte(arq, tx, tn)); List<long> pts = new List<long>(); for (int i = 0; i < pn; i += 8) pts.Add(BitConverter.ToInt64(arq, pr + i));
        List<long[]> tags = new List<long[]>(); for (int i = 0; i < rn; i += 16) tags.Add(new long[] { BitConverter.ToInt64(arq, rt + i), BitConverter.ToInt64(arq, rt + i + 8) });
        long[] velhos = pts.ToArray(); int tab = p.I(8), total = p.Modelos.Count, nome = t.Count; if (!mesmo) t.AddRange(Encoding.ASCII.GetBytes(para.ToLowerInvariant() + "\0"));
        Func<int, int, int> copia = delegate(int pos, int tam) { while (d.Count % 16 != 0) d.Add(0); int ini = d.Count; d.AddRange(Parte(arq, Dados + pos, tam)); foreach (long q in velhos) if (q >= pos && q < pos + tam) pts.Add(ini + q - pos); return ini; };
        // etiquetas de um modelo: as do pneu do carro, ou as que sobram para os outros
        Func<int, bool, int[]> etiquetas = delegate(int i, bool meu)
        {
            int r = tab + 8 + i * Modelo, q = p.I(r + 16), et = p.I(r + 24), conta = 0; while (d.Count % 16 != 0) d.Add(0); int ini = d.Count;
            if (meu && !mesmo) { tags.Add(new long[] { d.Count, nome }); d.AddRange(BitConverter.GetBytes((long)Lookup2(para.ToLowerInvariant()))); d.AddRange(BitConverter.GetBytes((long)nome)); conta++; }
            for (int e = 0; e < q; e++)
            {
                int s = p.I(et + e * 16 + 8); string x = p.Texto(p.textos + s); bool dele = Igual(x, de); if (meu ? !Comuns.Contains(x) && !(mesmo && dele) : dele) continue;
                tags.Add(new long[] { d.Count, s }); d.AddRange(Parte(arq, Dados + et + e * 16, 16)); conta++;
            }
            return new int[] { conta, ini };
        };
        Dictionary<int, int> comp = new Dictionary<int, int>();
        foreach (int c in meus.Select(i => p.Modelos[i].Composto).Distinct()) { if (!p.Conhecido(c)) throw new InvalidDataException("Unknown tire format."); int novo = copia(c, Composto); foreach (int o in Aderencia) Poe(d, novo + o, BitConverter.GetBytes((float)(p.F(c + o) * k))); comp[c] = novo; }
        // modelo que já é só deste pneu: basta apontar para o composto novo. Modelo dividido: ganha uma cópia
        List<int> div = meus.Where(i => !mesmo || p.Modelos[i].Etiquetas.Any(x => !Comuns.Contains(x) && !Igual(x, de))).ToList(); Dictionary<int, int[]> minhas = div.ToDictionary(i => i, i => etiquetas(i, true)), resto = mesmo ? div.ToDictionary(i => i, i => etiquetas(i, false)) : new Dictionary<int, int[]>();
        Action<int, int[]> marca = delegate(int m, int[] e) { Poe(d, m + 16, BitConverter.GetBytes((long)e[0])); Poe(d, m + 24, BitConverter.GetBytes((long)e[1])); };
        if (div.Count > 0)
        {
            tab = copia(tab, (total - 1) * Modelo); foreach (KeyValuePair<int, int[]> e in resto) marca(tab + 8 + e.Key * Modelo, e.Value);
            foreach (int i in div) { int m = copia(p.I(8) + i * Modelo, Modelo) + 8; marca(m, minhas[i]); Poe(d, m + 32, BitConverter.GetBytes((long)comp[p.Modelos[i].Composto])); }
            copia(p.I(8) + (total - 1) * Modelo, Modelo); /* o último é o modelo padrão do jogo: continua no fim */ Poe(d, 0, BitConverter.GetBytes((long)(total + div.Count))); Poe(d, 8, BitConverter.GetBytes((long)tab));
        }
        foreach (int i in meus.Except(div)) Poe(d, tab + 8 + i * Modelo + 32, BitConverter.GetBytes((long)comp[p.Modelos[i].Composto]));
        pts.Sort(); tags.Sort((x, y) => x[0].CompareTo(y[0])); List<byte> f = new List<byte>(Parte(arq, 0, Dados));
        Secao(f, 0x10, d); Secao(f, 0x18, pts.SelectMany(x => BitConverter.GetBytes(x)).ToList()); Secao(f, 0x20, t); Secao(f, 0x28, tags.SelectMany(x => BitConverter.GetBytes(x[0]).Concat(BitConverter.GetBytes(x[1]))).ToList()); f.AddRange(Parte(arq, fi, arq.Length - fi)); return f.ToArray();
    }
    static bool Igual(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    static byte[] Parte(byte[] b, int p, int n) { byte[] r = new byte[n]; Buffer.BlockCopy(b, p, r, 0, n); return r; }
    static void Poe(List<byte> d, int p, byte[] v) { for (int i = 0; i < v.Length; i++) d[p + i] = v[i]; }
    static void Secao(List<byte> r, int campo, List<byte> s) { Poe(r, campo, BitConverter.GetBytes(s.Count)); r.AddRange(s); int z = (16 - r.Count % 16) % 16; r[campo + 5] = (byte)z; r.AddRange(new byte[z]); }
    /// <summary>Código das etiquetas: lookup2 (Bob Jenkins) do texto em minúsculas.</summary>
    static uint Lookup2(string s)
    {
        byte[] k = Encoding.ASCII.GetBytes(s); uint a = 0x9e3779b9, b = a, c = 0; int p = 0, l = k.Length;
        unchecked
        {
            while (l >= 12) { a += BitConverter.ToUInt32(k, p); b += BitConverter.ToUInt32(k, p + 4); c += BitConverter.ToUInt32(k, p + 8); Mistura(ref a, ref b, ref c); p += 12; l -= 12; }
            c += (uint)k.Length; for (int i = 0; i < l; i++) { if (i < 4) a += (uint)k[p + i] << (8 * i); else if (i < 8) b += (uint)k[p + i] << (8 * (i - 4)); else c += (uint)k[p + i] << (8 * (i - 7)); } Mistura(ref a, ref b, ref c); return c;
        }
    }
    static void Mistura(ref uint a, ref uint b, ref uint c)
    {
        unchecked { a -= b; a -= c; a ^= c >> 13; b -= c; b -= a; b ^= a << 8; c -= a; c -= b; c ^= b >> 13; a -= b; a -= c; a ^= c >> 12; b -= c; b -= a; b ^= a << 16; c -= a; c -= b; c ^= b >> 5; a -= b; a -= c; a ^= c >> 3; b -= c; b -= a; b ^= a << 10; c -= a; c -= b; c ^= b >> 15; }
    }
}

// Leitura e regravação dos pacotes .bff do AMS2.
// Formato e cifra conforme o projeto aberto PCarsTools (Nenkai, licença MIT).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

static class Codigo
{
    static void Mix(ref ulong a, ref ulong b, ref ulong c)
    {
        a -= b; a -= c; a ^= c >> 43; b -= c; b -= a; b ^= a << 9; c -= a; c -= b; c ^= b >> 8;
        a -= b; a -= c; a ^= c >> 38; b -= c; b -= a; b ^= a << 23; c -= a; c -= b; c ^= b >> 5;
        a -= b; a -= c; a ^= c >> 35; b -= c; b -= a; b ^= a << 49; c -= a; c -= b; c ^= b >> 11;
        a -= b; a -= c; a ^= c >> 12; b -= c; b -= a; b ^= a << 18; c -= a; c -= b; c ^= b >> 22;
    }
    /// <summary>Código de 64 bits que o jogo calcula do caminho do arquivo, em minúsculas.</summary>
    public static ulong De(string caminho)
    {
        byte[] k = Encoding.GetEncoding(28591).GetBytes(caminho.ToLowerInvariant().Replace('/', '\\'));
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

class Entrada
{
    public ulong Uid, Pos, Hora; public uint Tam, Orig, Crc; public byte Tipo, Pad; public byte[] Ext;
}

class Pacote
{
    const int Cab = 304, Reg = 42;
    public readonly string Caminho;
    public readonly List<Entrada> Entradas = new List<Entrada>();
    readonly Dictionary<ulong, Entrada> indice = new Dictionary<ulong, Entrada>();
    byte[] chave; uint setor; int tamToc, secPos, secTam; byte[] sobra;

    static readonly Dictionary<string, byte[]> fluxos = new Dictionary<string, byte[]>();

    static void Cifra(byte[] chave, byte[] d, int n)
    {
        byte[] f; string id = Convert.ToBase64String(chave);
        lock (fluxos)
        {
            if (!fluxos.TryGetValue(id, out f) || f.Length < n)
            {
                int tam = Math.Max(n, 1 << 17); f = new byte[tam]; int[] s = new int[256]; int i, j = 0, t;
                for (i = 0; i < 256; i++) s[i] = i;
                for (i = 0; i < 256; i++) { j = (j + s[i] + chave[i % chave.Length]) & 255; t = s[i]; s[i] = s[j]; s[j] = t; }
                i = j = 0;
                for (int q = 0; q < tam; q++) { i = (i + 1) & 255; j = (j + s[i]) & 255; t = s[i]; s[i] = s[j]; s[j] = t; f[q] = (byte)s[(s[i] + s[j]) & 255]; }
                fluxos[id] = f;
            }
        }
        for (int q = 0; q < n; q++) d[q] ^= f[q];
    }

    static byte[] Hex(string h) { byte[] b = new byte[h.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16); return b; }

    static byte[] LeBytes(Stream s, long pos, int n)
    {
        byte[] b = new byte[n]; s.Position = pos; int l = 0;
        while (l < n) { int r = s.Read(b, l, n - l); if (r <= 0) throw new InvalidDataException("The package ended too early."); l += r; }
        return b;
    }

    public static FileStream AbreLeitura(string p) { return new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }

    public Pacote(string caminho)
    {
        Caminho = caminho;
        using (FileStream fs = AbreLeitura(caminho))
        {
            byte[] h = LeBytes(fs, 0, Cab);
            if (h[0] != 0x20 || h[1] != 0x4B || h[2] != 0x41 || h[3] != 0x50) throw new InvalidDataException("This file is not an AMS2 package: " + Path.GetFileName(caminho));
            if (h[301] != 2) throw new InvalidDataException("Unknown package format: " + Path.GetFileName(caminho));
            int n = BitConverter.ToInt32(h, 8); setor = Math.Max(1, BitConverter.ToUInt32(h, 20)); tamToc = BitConverter.ToInt32(h, 280); secPos = BitConverter.ToInt32(h, 292); secTam = BitConverter.ToInt32(h, 296);
            byte[] cif = LeBytes(fs, Cab, tamToc), toc = null;
            foreach (string hx in Chaves.Hex)
            {
                byte[] k = Hex(hx), t = (byte[])cif.Clone(); Cifra(k, t, t.Length); bool ok = true;
                for (int i = 0; i < Math.Min(n, 8) && ok; i++)
                {
                    ulong pos = BitConverter.ToUInt64(t, i * Reg + 8); uint tam = BitConverter.ToUInt32(t, i * Reg + 16);
                    ok = pos < (ulong)fs.Length && pos + tam <= (ulong)fs.Length && t[i * Reg + 32] <= 4;
                }
                if (ok) { chave = k; toc = t; break; }
            }
            if (chave == null) throw new InvalidDataException("Couldn't read the index of package " + Path.GetFileName(caminho));
            for (int i = 0; i < n; i++)
            {
                int o = i * Reg; Entrada e = new Entrada();
                e.Uid = BitConverter.ToUInt64(toc, o); e.Pos = BitConverter.ToUInt64(toc, o + 8); e.Tam = BitConverter.ToUInt32(toc, o + 16); e.Orig = BitConverter.ToUInt32(toc, o + 20);
                e.Hora = BitConverter.ToUInt64(toc, o + 24); e.Tipo = toc[o + 32]; e.Pad = toc[o + 33]; e.Crc = BitConverter.ToUInt32(toc, o + 34); e.Ext = new byte[4]; Buffer.BlockCopy(toc, o + 38, e.Ext, 0, 4);
                Entradas.Add(e); indice[e.Uid] = e;
            }
            sobra = new byte[tamToc - n * Reg]; Buffer.BlockCopy(toc, n * Reg, sobra, 0, sobra.Length);
        }
    }

    public bool Tem(string nome) { return indice.ContainsKey(Codigo.De(nome)); }

    public byte[] Le(string nome)
    {
        Entrada e; if (!indice.TryGetValue(Codigo.De(nome), out e)) return null;
        byte[] d; using (FileStream fs = AbreLeitura(Caminho)) d = LeBytes(fs, (long)e.Pos, (int)e.Tam);
        Cifra(chave, d, d.Length);
        if (e.Tipo == 0) return d;
        if (e.Tipo != 1) throw new InvalidDataException("Unsupported compression in " + nome);
        byte[] r = new byte[e.Orig]; int ini = d[0] == 0x78 ? 2 : 0;
        using (DeflateStream ds = new DeflateStream(new MemoryStream(d, ini, d.Length - ini), CompressionMode.Decompress))
        {
            int l = 0; while (l < r.Length) { int q = ds.Read(r, l, r.Length - l); if (q <= 0) throw new InvalidDataException("Incomplete file in the package: " + nome); l += q; }
        }
        return r;
    }

    public string Texto(string nome) { byte[] b = Le(nome); return b == null ? null : Encoding.GetEncoding(28591).GetString(b); }

    static byte[] Comprime(byte[] d)
    {
        MemoryStream m = new MemoryStream(); m.WriteByte(0x78); m.WriteByte(0x9C);
        using (DeflateStream ds = new DeflateStream(m, CompressionLevel.Optimal, true)) ds.Write(d, 0, d.Length);
        uint a = 1, b = 0; foreach (byte x in d) { a = (a + x) % 65521; b = (b + a) % 65521; }
        uint ad = (b << 16) | a; m.WriteByte((byte)(ad >> 24)); m.WriteByte((byte)(ad >> 16)); m.WriteByte((byte)(ad >> 8)); m.WriteByte((byte)ad);
        return m.ToArray();
    }

    static uint[] tabela;
    static uint Crc32(byte[] d)
    {
        if (tabela == null) { uint[] t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; } tabela = t; }
        uint r = 0xFFFFFFFFu; foreach (byte b in d) r = tabela[(r ^ b) & 255] ^ (r >> 8); return r ^ 0xFFFFFFFFu;
    }

    byte[] Prepara(byte[] novo, Entrada e) { byte[] c = e.Tipo == 0 ? (byte[])novo.Clone() : Comprime(novo); Cifra(chave, c, c.Length); return c; }
    long Vaga(Entrada e) { long fim = new FileInfo(Caminho).Length; foreach (Entrada o in Entradas) if (o.Pos > e.Pos && (long)o.Pos < fim) fim = (long)o.Pos; return fim - (long)e.Pos; }
    /// <summary>O arquivo novo cabe no lugar do antigo, sem mexer na posição dos outros?</summary>
    public bool Cabe(string nome, byte[] novo) { Entrada e; return indice.TryGetValue(Codigo.De(nome), out e) && Prepara(novo, e).Length <= Vaga(e); }

    /// <summary>Tabela de blocos: cada bloco são arquivos vizinhos que o jogo lê de uma vez (primeiro, quantos, bytes).</summary>
    byte[] Blocos(byte[] tab)
    {
        tab = (byte[])tab.Clone(); int n = BitConverter.ToInt32(tab, 8); if (tab[0] != 0x44 || tab[1] != 0x48 || tab[2] != 0x53 || tab[3] != 0x41 || 16 + n * 16 > tab.Length) throw new InvalidDataException("Unknown block table in this package.");
        for (int i = 0; i < n; i++)
        {
            int o = 16 + i * 16, a = BitConverter.ToInt32(tab, o), q = BitConverter.ToInt32(tab, o + 4); if (q <= 0) continue; if (a < 0 || a + q > Entradas.Count) throw new InvalidDataException("Invalid block table in this package.");
            Entrada u = Entradas[a + q - 1]; Buffer.BlockCopy(BitConverter.GetBytes((uint)(u.Pos + u.Tam - Entradas[a].Pos)), 0, tab, o + 8, 4);
        }
        return tab;
    }
    public bool EmOrdem() { for (int i = 1; i < Entradas.Count; i++) if (Entradas[i].Pos < Entradas[i - 1].Pos) return false; return true; }
    public bool BlocosCertos() { if (secTam == 0) return true; byte[] a; using (FileStream f = AbreLeitura(Caminho)) a = LeBytes(f, secPos, secTam); byte[] b = Blocos(a); for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

    /// <summary>Cria em <paramref name="destino"/> uma cópia do pacote com alguns arquivos internos trocados. Nunca escreve no pacote lido.
    /// O jogo exige os arquivos na mesma ordem: um arquivo fora de ordem congela o carregamento. Se o novo não couber no lugar, os seguintes são empurrados.</summary>
    public void GravaCopia(string destino, Dictionary<string, byte[]> trocas)
    {
        if (!EmOrdem()) throw new InvalidDataException("This package is not in the expected order."); Pacote p = new Pacote(Caminho); Dictionary<Entrada, byte[]> novos = new Dictionary<Entrada, byte[]>();
        foreach (KeyValuePair<string, byte[]> k in trocas) { Entrada e; if (!p.indice.TryGetValue(Codigo.De(k.Key), out e)) throw new InvalidDataException("The package doesn't have " + k.Key); novos[e] = p.Prepara(k.Value, e); }
        using (FileStream de = AbreLeitura(Caminho)) using (FileStream fs = new FileStream(destino, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            int total = p.Entradas.Count; long[] ini = new long[total + 1]; for (int i = 0; i < total; i++) ini[i] = (long)p.Entradas[i].Pos; ini[total] = de.Length; long desloca = 0;
            Copia(de, 0, fs, ini[0]);
            for (int i = 0; i < total; i++)
            {
                Entrada e = p.Entradas[i]; long vaga = ini[i + 1] - ini[i]; byte[] c; e.Pos = (ulong)(ini[i] + desloca);
                if (!novos.TryGetValue(e, out c)) { Copia(de, ini[i], fs, vaga); continue; }
                fs.Write(c, 0, c.Length); e.Tam = (uint)c.Length; e.Crc = ~Crc32(c); long nova = vaga;
                if (c.Length > vaga) nova = i == total - 1 ? c.Length : vaga + ((c.Length - vaga + p.setor - 1) / p.setor) * p.setor; else if (i == total - 1) nova = c.Length;
                byte[] z = new byte[(int)(nova - c.Length)]; fs.Write(z, 0, z.Length); desloca += nova - vaga;
            }
            foreach (KeyValuePair<string, byte[]> k in trocas) p.indice[Codigo.De(k.Key)].Orig = (uint)k.Value.Length;
            if (p.secTam > 0) { byte[] b = p.Blocos(LeBytes(de, p.secPos, p.secTam)); fs.Position = p.secPos; fs.Write(b, 0, b.Length); }
            MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m);
            foreach (Entrada e in p.Entradas) { w.Write(e.Uid); w.Write(e.Pos); w.Write(e.Tam); w.Write(e.Orig); w.Write(e.Hora); w.Write(e.Tipo); w.Write(e.Pad); w.Write(e.Crc); w.Write(e.Ext); }
            w.Write(p.sobra); byte[] toc = m.ToArray(); if (toc.Length != p.tamToc) throw new InvalidDataException("The index changed size."); Cifra(p.chave, toc, toc.Length); fs.Position = Cab; fs.Write(toc, 0, toc.Length);
        }
        Pacote conf = new Pacote(destino); if (!conf.EmOrdem() || !conf.BlocosCertos() || !conf.SomasCertas()) throw new InvalidDataException("The package check failed.");
        foreach (string nome in trocas.Keys) { byte[] a = trocas[nome], b = conf.Le(nome); if (b == null || a.Length != b.Length) throw new InvalidDataException("The check failed on " + nome); for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) throw new InvalidDataException("The check failed on " + nome); }
    }
    static void Copia(Stream de, long pos, Stream para, long n) { byte[] b = new byte[1 << 20]; de.Position = pos; while (n > 0) { int r = de.Read(b, 0, (int)Math.Min(b.Length, n)); if (r <= 0) throw new InvalidDataException("The package ended too early."); para.Write(b, 0, r); n -= r; } }
    /// <summary>Confere a soma de verificação de todos os arquivos do pacote.</summary>
    public bool SomasCertas() { using (FileStream f = AbreLeitura(Caminho)) foreach (Entrada e in Entradas) if (~Crc32(LeBytes(f, (long)e.Pos, (int)e.Tam)) != e.Crc) return false; return true; }
}

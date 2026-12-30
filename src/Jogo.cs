// O jogo instalado: onde está, quais carros tem, e as duas formas de mudar um carro (cópia ou original).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

/// <summary>Erro com texto pronto para mostrar a quem usa.</summary>
class Aviso : Exception { public Aviso(string m) : base(m) { } }

class CarroBase
{
    public string Arq, Pasta, Interno, Nome, Classe, Fisico, Prop, Motor, Chassi, Pneu; public bool Turbo;
    public double Hp, Kg, Cg, Tras, Ar, FreioMax, Down, DownMax;
}

class Projeto
{
    public string id, nome, baseArq, modo, categoria; public int numero;
    public double pot, kg, cg, tras, ar, ader, freio, down; /* down: quilos de pressão do ar a 200 km/h; 0 = como o original */
}

class Alterado { public string rel, hash; }
class EstadoOriginais { public const int Atual = 2; /* sobe quando muda o que a Oficina grava no original */ public int versao; public List<Alterado> alterados = new List<Alterado>(); public List<Projeto> projetos = new List<Projeto>(); /* só a 1.4 criava: pneus com nome novo, que fechavam o jogo */ public List<string> soltos = new List<string>(); }

class Jogo
{
    static readonly Encoding L1 = Encoding.GetEncoding(28591);
    const string Boot = @"Pakfiles\BOOTFLOW.bff", Persist = @"Pakfiles\PHYSICSPERSISTENT.bff", Menu = @"Pakfiles\PHYSICSMENU.bff", Fotos = @"Pakfiles\GUIVEHICLEIMAGES.bff", Pinturas = @"Pakfiles\Vehicles\vehiclespersistent.bff";
    public readonly string Raiz;
    public bool IgnoraJogoAberto;
    readonly object trava = new object();
    readonly Dictionary<string, KeyValuePair<DateTime, Pacote>> abertos = new Dictionary<string, KeyValuePair<DateTime, Pacote>>();
    List<CarroBase> carros; Pneus pneus; string carimbo;

    public Jogo(string raiz) { Raiz = raiz; }

    public static string Encontra()
    {
        string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; if (steam == null) return null;
        List<string> libs = new List<string>(); libs.Add(steam); string v = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
        if (File.Exists(v)) foreach (Match m in Regex.Matches(File.ReadAllText(v), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        foreach (string l in libs) { string p = Path.Combine(l.Replace('/', '\\'), @"steamapps\common\Automobilista 2"); if (File.Exists(Path.Combine(p, Boot))) return p; }
        return null;
    }

    string Em(string rel) { return Path.Combine(Raiz, rel); }
    public static bool Aberto() { return Process.GetProcessesByName("AMS2").Length + Process.GetProcessesByName("AMS2AVX").Length > 0; }
    void ExigeFechado() { if (!IgnoraJogoAberto && Aberto()) throw new Aviso("AMS2 is running. Close the game and try again."); }

    Pacote Abre(string caminho)
    {
        lock (abertos)
        {
            DateTime t = File.GetLastWriteTimeUtc(caminho); KeyValuePair<DateTime, Pacote> k;
            if (abertos.TryGetValue(caminho, out k) && k.Key == t) return k.Value;
            Pacote p = new Pacote(caminho); abertos[caminho] = new KeyValuePair<DateTime, Pacote>(t, p); return p;
        }
    }
    public Pacote Limpo(string rel) { return Abre(CaminhoLimpo(rel)); }

    // ------------------------------------------------------------------ carros do jogo
    static string Campo(string crd, string nome) { Match m = Regex.Match(crd, "<prop\\s+name=\"" + Regex.Escape(nome) + "\"\\s+data=\"([^\"]*)\""); return m.Success ? m.Groups[1].Value : ""; }

    public List<CarroBase> Carros()
    {
        lock (trava)
        {
            string c = File.GetLastWriteTimeUtc(CaminhoLimpo(Boot)).Ticks + "|" + File.GetLastWriteTimeUtc(CaminhoLimpo(Persist)).Ticks + "|" + File.GetLastWriteTimeUtc(CaminhoLimpo(Menu)).Ticks;
            if (carros != null && carimbo == c) return carros;
            Pacote boot = Limpo(Boot), per = Limpo(Persist), menu = Limpo(Menu); List<CarroBase> r = new List<CarroBase>();
            foreach (string linha in boot.Texto(@"vehicles\vehiclelist.lst").Split('\n'))
            {
                Match m = Regex.Match(linha.Trim(), @"^vehicles\\(.+)\\([^\\]+)\.crd$", RegexOptions.IgnoreCase); if (!m.Success) continue;
                string t = boot.Texto(@"vehicles\" + m.Groups[1].Value + @"\" + m.Groups[2].Value + ".crd"); if (t == null) continue;
                CarroBase b = new CarroBase(); b.Pasta = m.Groups[1].Value; b.Arq = m.Groups[2].Value; b.Interno = Campo(t, "Name"); b.Nome = Campo(t, "Vehicle Name"); b.Classe = Campo(t, "Vehicle Class"); b.Fisico = Campo(t, "Vehicle Physics Model"); b.Prop = Campo(t, "Vehicle Properties");
                byte[] v = per.Le(@"vehicles\physics\vehicles\" + b.Fisico + ".vdfm"); if (v == null) continue;
                Indice ix = new Indice(v); b.Motor = ix.Nome(Indice.Motor); b.Chassi = ix.Nome(Indice.Chassi); b.Turbo = ix.Usa(Indice.Turbo); b.Pneu = ix.Usa(Indice.Pneu) ? ix.Nome(Indice.Pneu) : "";
                byte[] mo = menu.Le(ArqMotor(b.Motor)), ch = menu.Le(ArqChassi(b.Chassi)); if (mo == null || ch == null) continue;
                Valor kg = Fisica.Campo(ch, Fisica.Massa), cg = Fisica.Campo(ch, Fisica.AlturaPeso), tr = Fisica.Campo(ch, Fisica.PesoTras), ar = Fisica.Campo(ch, Fisica.Arrasto); if (kg == null || cg == null || tr == null || ar == null) continue;
                b.Hp = Fisica.Cavalos(Fisica.Curva(mo)); b.Kg = kg.V; b.Cg = cg.V; b.Tras = tr.V; b.Ar = ar.V; List<Valor> fr = Fisica.Freios(ch); b.FreioMax = fr.Count == 0 ? 0 : Fisica.FreioMaximo(fr); if (Fisica.TemPressao(ch)) { b.Down = Math.Max(0, Math.Round(Fisica.Pressao(ch) / 10) * 10); b.DownMax = Math.Max(1100, b.Down + 500); } r.Add(b);
            }
            r.Sort(delegate(CarroBase x, CarroBase y) { return string.Compare(x.Nome, y.Nome, StringComparison.CurrentCultureIgnoreCase); });
            try { pneus = new Pneus(per.Le(Pneus.Arquivo)); } catch (Exception) { pneus = null; } /* se o AMS2 mudar este arquivo, só a aderência para */ carros = r; carimbo = c; return r;
        }
    }
    public CarroBase Carro(string arq) { CarroBase b = Carros().FirstOrDefault(x => string.Equals(x.Arq, arq, StringComparison.OrdinalIgnoreCase)); if (b == null) throw new Aviso("The base car doesn't exist in this version of the game."); return b; }

    static string ArqMotor(string n) { return @"vehicles\physics\engines\" + n + ".edfbin"; }
    static string ArqChassi(string n) { return @"vehicles\physics\chassis\" + n + ".cdfbin"; }
    public List<double[]> CurvaDe(CarroBase b) { return Fisica.Curva(Limpo(Menu).Le(ArqMotor(b.Motor))).Select(x => new double[] { Math.Round(x[0].V), Math.Round(x[0].V * x[1].V / 7120.9, 1) }).ToList(); }

    /// <summary>Outros carros que usam o mesmo motor ou chassi.</summary>
    public List<string> Divide(CarroBase b) { return Carros().Where(x => x != b && (Igual(x.Motor, b.Motor) || Igual(x.Chassi, b.Chassi))).Select(x => x.Nome).Distinct().ToList(); }
    /// <summary>Nomes de pneu que o jogo conhece (lista Tyres do PHYSICSBOOTFLOW.bff) e nenhum carro usa, nem os 281 fora da lista de carros. Um nome novo fecha o jogo.</summary>
    static readonly string[] NomesLivres = { "vintage", "GT4_305-660F_305-660R_SC", "GT4_305-660F_305-680R_SC" };
    static string ArqPneu(string n) { return @"vehicles\physics\tyres\" + n + ".hdtbin"; }
    /// <summary>Os nomes livres que continuam livres nesta versão do jogo.</summary>
    public List<string> Emprestaveis() { List<CarroBase> l = Carros(); Pacote per = Limpo(Persist); return pneus == null ? new List<string>() : NomesLivres.Where(n => per.Tem(ArqPneu(n)) && !l.Any(x => Igual(x.Pneu, n)) && !pneus.Modelos.Any(m => m.Etiquetas.Contains(n))).ToList(); }
    /// <summary>O composto de seco já é só deste carro?</summary>
    bool CompostoSo(CarroBase b) { return Livres(b, false).Count == pneus.Compostos(b.Pneu, false).Count; }
    /// <summary>O carro divide até o nome do pneu: para mudar só ele, precisa de um nome emprestado.</summary>
    public bool PrecisaNome(CarroBase b) { return Carros().Any(x => x != b && Igual(x.Pneu, b.Pneu)); }
    /// <summary>Compostos do carro, de seco ou de chuva, que nenhum outro carro usa.</summary>
    List<int> Livres(CarroBase b, bool chuva) { HashSet<string> outros = new HashSet<string>(Carros().Where(x => x != b).Select(x => x.Pneu), StringComparer.OrdinalIgnoreCase); return pneus.Compostos(b.Pneu, chuva).Where(c => !outros.Any(o => pneus.Usa(c, o))).ToList(); }
    public bool TemPneu(CarroBase b) { Carros(); if (pneus == null) return false; List<int> c = pneus.Compostos(b.Pneu, false); return c.Count > 0 && c.Concat(pneus.Compostos(b.Pneu, true)).All(x => pneus.Conhecido(x)); }
    /// <summary>A mudança também vale para todos os pneus de chuva do carro?</summary>
    public bool MudaChuva(CarroBase b) { Carros(); return pneus != null && (!CompostoSo(b) || Livres(b, true).Count == pneus.Compostos(b.Pneu, true).Count); }
    static bool Igual(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

    string ArqFoto(CarroBase b, int n) { return @"gui\vehicleimages\vehicleimages_" + b.Arq + @"\" + b.Arq + "_livery_" + n.ToString("00") + ".dds"; }
    byte[] FotoCrua(CarroBase b) { Pacote p = Limpo(Fotos); foreach (int n in new int[] { 51, 50, 1 }) { byte[] d = p.Le(ArqFoto(b, n)); if (d != null) return d; } return null; }

    public byte[] FotoPng(CarroBase b, int reducao)
    {
        byte[] d = FotoCrua(b); if (d == null) return null; int h = BitConverter.ToInt32(d, 12), w = BitConverter.ToInt32(d, 16), o = 128;
        if (Encoding.ASCII.GetString(d, 84, 4) != "DXT5") return null;
        for (int i = 0; i < reducao; i++) { o += ((w + 3) / 4) * ((h + 3) / 4) * 16; w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); }
        byte[] px = new byte[w * h * 4]; int[] al = new int[8], R = new int[4], G = new int[4], B = new int[4];
        for (int by = 0; by < h; by += 4) for (int bx = 0; bx < w; bx += 4, o += 16)
            {
                int a0 = d[o], a1 = d[o + 1]; al[0] = a0; al[1] = a1; ulong ab = 0; for (int i = 7; i >= 2; i--) ab = (ab << 8) | d[o + i];
                if (a0 > a1) for (int i = 1; i < 7; i++) al[i + 1] = ((7 - i) * a0 + i * a1) / 7; else { for (int i = 1; i < 5; i++) al[i + 1] = ((5 - i) * a0 + i * a1) / 5; al[6] = 0; al[7] = 255; }
                int c0 = BitConverter.ToUInt16(d, o + 8), c1 = BitConverter.ToUInt16(d, o + 10); uint cb = BitConverter.ToUInt32(d, o + 12);
                R[0] = (c0 >> 11) * 255 / 31; G[0] = ((c0 >> 5) & 63) * 255 / 63; B[0] = (c0 & 31) * 255 / 31; R[1] = (c1 >> 11) * 255 / 31; G[1] = ((c1 >> 5) & 63) * 255 / 63; B[1] = (c1 & 31) * 255 / 31;
                R[2] = (2 * R[0] + R[1]) / 3; G[2] = (2 * G[0] + G[1]) / 3; B[2] = (2 * B[0] + B[1]) / 3; R[3] = (R[0] + 2 * R[1]) / 3; G[3] = (G[0] + 2 * G[1]) / 3; B[3] = (B[0] + 2 * B[1]) / 3;
                for (int k = 0; k < 16; k++) { int x = bx + (k & 3), y = by + (k >> 2); if (x >= w || y >= h) continue; int i = (y * w + x) * 4, c = (int)((cb >> (2 * k)) & 3); px[i] = (byte)B[c]; px[i + 1] = (byte)G[c]; px[i + 2] = (byte)R[c]; px[i + 3] = (byte)al[(int)((ab >> (3 * k)) & 7)]; }
            }
        using (System.Drawing.Bitmap bm = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            System.Drawing.Imaging.BitmapData bd = bm.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, bd.Scan0, px.Length); bm.UnlockBits(bd); MemoryStream m = new MemoryStream(); bm.Save(m, System.Drawing.Imaging.ImageFormat.Png); return m.ToArray();
        }
    }

    // ------------------------------------------------------------------ física de um projeto
    public static string SemAcento(string s)
    {
        StringBuilder r = new StringBuilder(); foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) r.Append(c);
        return Regex.Replace(Regex.Replace(r.ToString(), @"[^A-Za-z0-9 .+\-]", " "), @"\s+", " ").Trim();
    }

    public void Confere(Projeto p)
    {
        p.nome = SemAcento(p.nome); if (p.nome.Length < 2 || p.nome.Length > 40) throw new Aviso("Use a name with 2 to 40 letters.");
        p.categoria = Regex.Replace(SemAcento(p.categoria), @"[^A-Za-z0-9_\-]", ""); if (p.modo != "copia" && p.modo != "original") throw new Aviso("Choose between creating a copy and changing the original.");
        CarroBase b = Carro(p.baseArq);
        if (p.ader == 0) p.ader = 100; // configurações antigas não tinham aderência
        if (p.freio == 0) p.freio = 100; // nem força do freio
        if (p.down == 0) p.down = b.Down; // nem pressão do ar
        if (p.down != b.Down && !(p.down > b.Down && p.down <= b.DownMax)) throw new Aviso(b.DownMax == 0 ? "Downforce can't be changed on this car." : "Downforce must be between " + b.Down + " and " + b.DownMax + " kg on this car.");
        if (MudaFreio(p) && b.FreioMax == 0) throw new Aviso("Brake force can't be changed on this car.");
        if (MudaFreio(p) && p.freio > b.FreioMax) throw new Aviso("Brake force can go up to " + b.FreioMax + "% on this car.");
        if (MudaPneu(p) && p.modo == "copia") throw new Aviso("Tire grip can only be changed with Change the original, because the game doesn't accept new tires.");
        if (MudaPneu(p) && !TemPneu(b)) throw new Aviso("Tire grip can't be changed on this car.");
        if (!(p.ader >= 20 && p.ader <= 400) || !(p.freio >= 20 && p.freio <= 500) || !(p.pot >= 10 && p.pot <= 1000) || !(p.kg >= 50 && p.kg <= 12000) || !(p.cg >= 5 && p.cg <= 200) || !(p.tras >= 20 && p.tras <= 80) || !(p.ar >= 5 && p.ar <= 400)) throw new Aviso("One of the values is out of range.");
    }

    void Fisicas(Projeto p, CarroBase b, int bits, out byte[] motor, out byte[] chassi)
    {
        Pacote menu = Limpo(Menu); motor = menu.Le(ArqMotor(b.Motor)); chassi = menu.Le(ArqChassi(b.Chassi));
        if (Math.Abs(p.pot - 100) > 0.01) Fisica.MultiplicaTorque(motor, p.pot / 100, bits);
        if (Math.Round(b.Kg) != Math.Round(p.kg)) Fisica.Muda(chassi, Fisica.Massa, p.kg, "weight");
        if (Math.Round(b.Cg * 100) != Math.Round(p.cg)) Fisica.Muda(chassi, Fisica.AlturaPeso, p.cg / 100, "center of gravity height");
        if (Math.Round(b.Tras * 100) != Math.Round(p.tras)) Fisica.Muda(chassi, Fisica.PesoTras, p.tras / 100, "rear weight");
        if (Math.Round(b.Ar * 100) != Math.Round(p.ar)) Fisica.Muda(chassi, Fisica.Arrasto, p.ar / 100, "air drag");
        if (MudaFreio(p)) Fisica.MultiplicaFreio(chassi, p.freio / 100);
        if (p.down > b.Down) chassi = Fisica.SomaPressao(chassi, p.down - b.Down, p.tras / 100 + .03); // um pouco mais atrás que o peso, para a traseira não escapar
    }

    static bool MudaFreio(Projeto p) { return p.freio != 0 && Math.Abs(p.freio - 100) > 0.01; }
    static bool MudaPneu(Projeto p) { return p.ader != 0 && Math.Abs(p.ader - 100) > 0.01; } // 0 = configuração antiga, sem aderência
    /// <summary>Muda a aderência só deste carro, no tire.bin. Se o composto já é só dele, muda no lugar. Se divide com outros, ganha compostos próprios; se divide até o nome do pneu, passa a usar um dos nomes livres.
    /// Já tentado em 24/12/2026: pneu com nome novo fecha o jogo (não está nas listas do jogo), e DRYLATLONG e DRYSLIDE do .hdtbin não mudam o carro do jogador.</summary>
    void PoePneu(Dictionary<string, byte[]> t, Projeto p, CarroBase b, Queue<string> livres)
    {
        Pacote per = Limpo(Persist); byte[] tb; if (!t.TryGetValue(Pneus.Arquivo, out tb)) tb = per.Le(Pneus.Arquivo); double k = p.ader / 100;
        if (CompostoSo(b)) { t[Pneus.Arquivo] = Pneus.Muda(tb, Livres(b, false).Concat(Livres(b, true)), k); return; }
        if (!PrecisaNome(b)) { t[Pneus.Arquivo] = Pneus.Proprio(tb, b.Pneu, b.Pneu, k); return; }
        string nome = livres.Dequeue(), rv = @"vehicles\physics\vehicles\" + b.Fisico + ".vdfm"; Indice ix = new Indice(per.Le(rv)); ix.Aponta(Indice.Pneu, nome);
        t[Pneus.Arquivo] = Pneus.Proprio(tb, b.Pneu, nome, k); t[ArqPneu(nome)] = per.Le(ArqPneu(b.Pneu)); t[rv] = ix.Grava(Codigo.De(rv));
    }
    /// <summary>Antes de mexer no jogo: há nome livre para todos os carros que precisam?</summary>
    void ConfereNomes(List<Projeto> l, Projeto p)
    {
        List<Projeto> e = l.Where(x => MudaPneu(x) && PrecisaNome(Carro(x.baseArq))).ToList(); int n = Emprestaveis().Count; if (e.Count <= n) return; if (n == 0) throw new Aviso("Tire grip can't be changed on this car in this version of the game.");
        throw new Aviso("Only " + n + (n == 1 ? " car that shares its tire" : " cars that share their tire") + " can have the grip changed at the same time. Deactivate one of these first: " + string.Join(", ", e.Where(x => x.id != p.id).Select(x => x.nome).ToArray()) + ".");
    }

    // ------------------------------------------------------------------ forma 1: carro novo, cópia do original
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateHardLink(string novo, string existente, IntPtr z);
    static void Liga(string novo, string existente) { Directory.CreateDirectory(Path.GetDirectoryName(novo)); if (!CreateHardLink(novo, existente, IntPtr.Zero)) File.Copy(existente, novo, false); }

    string Manifesto(string id) { return Em(@"UserData\Mods\" + id + @"\instalado.txt"); }
    public bool CopiaNoJogo(string id) { return File.Exists(Manifesto(id)); }

    static string Troca(string crd, string nome, string valor)
    {
        Regex r = new Regex("(<prop\\s+name=\"" + Regex.Escape(nome) + "\"\\s+data=\")[^\"]*"); if (!r.IsMatch(crd)) throw new Aviso("This car's data doesn't have the field " + nome + "."); return r.Replace(crd, delegate(Match m) { return m.Groups[1].Value + valor; }, 1);
    }

    string Transmissao(CarroBase b, string id)
    {
        string[] l = Limpo(Persist).Texto(@"vehicles\physics\driveline\driveline.rg").Split('\n');
        foreach (string nome in new string[] { b.Chassi, b.Interno, b.Fisico, b.Arq }) // o jogo procura pelo nome do chassi
            for (int i = 0; i + 1 < l.Length; i++)
            {
                if (!Regex.IsMatch(l[i], @"^\s*RECORD\s+\S+\s+l_driveline")) continue; Match m = Regex.Match(l[i + 1], "^\\s*name\\s+\"([^\"]+)\""); if (!m.Success || !Igual(m.Groups[1].Value, nome)) continue;
                StringBuilder s = new StringBuilder("RECORD OFICINA_" + id.ToUpperInvariant() + " l_driveline\r\n\tname \"" + id.ToUpperInvariant() + "\"\r\n");
                for (int k = i + 2; k < l.Length && Regex.IsMatch(l[k], @"^\s*(contents|dl:)"); k++) s.Append("\t" + l[k].Trim() + "\r\n"); return s.ToString();
            }
        throw new Aviso("Couldn't find this car's drivetrain. Use another base car.");
    }

    static void Codifica(byte[] d, string rel) { Buffer.BlockCopy(BitConverter.GetBytes(Codigo.De(rel)), 0, d, 8, 8); }

    /// <summary>Monta os arquivos próprios do carro novo. Os pacotes 3D entram como ligação para os que já estão no jogo.</summary>
    public void Monta(Projeto p, Dictionary<string, byte[]> arqs, Dictionary<string, string> ligas)
    {
        CarroBase b = Carro(p.baseArq); string id = p.id, pasta = @"vehicles\" + b.Pasta.ToLowerInvariant() + @"\", fis = @"vehicles\physics\", min = id.ToLowerInvariant(); Pacote boot = Limpo(Boot), per = Limpo(Persist), pin = Limpo(Pinturas), car = Limpo(@"Pakfiles\Vehicles\" + b.Arq + ".bff");
        string crd = boot.Texto(@"vehicles\" + b.Pasta + @"\" + b.Arq + ".crd");
        foreach (string[] t in new string[][] { new[] { "Name", id }, new[] { "Vehicle Name", p.nome }, new[] { "ShortVehicleName", p.nome }, new[] { "VehicleModel", p.nome }, new[] { "Vehicle Physics Model", id }, new[] { "Vehicle Properties", id }, new[] { "XLASTID", p.numero.ToString() } }) crd = Troca(crd, t[0], t[1]);
        if (!string.IsNullOrEmpty(p.categoria)) crd = Troca(crd, "Vehicle Class", p.categoria);
        crd = Regex.Replace(crd, "[ \\t]*<prop\\s+name=\"Vehicle Variant[^\"]*\"\\s+data=[^>]*/>[ \\t]*\\r?\\n", ""); // versões de oval apontariam para o carro original
        arqs[pasta + min + ".crd"] = L1.GetBytes(crd);
        List<int> nums = new List<int>();
        foreach (string s in new string[] { "", "_hr" })
        {
            string rcf = @"vehicles\" + b.Pasta + @"\" + b.Prop + s + ".rcf", t = pin.Texto(rcf) ?? car.Texto(rcf); if (t == null) { if (s == "") throw new Aviso("Couldn't find this car's liveries. Use another base car."); continue; }
            t = Regex.Replace(t, "(<NAME\\s+LIVERY\\s*=\\s*\"(\\d+)\"\\s+NAME\\s*=\\s*\")([^\"]*)", delegate(Match m) { int n = int.Parse(m.Groups[2].Value); if (s == "") nums.Add(n); int c = m.Groups[3].Value.LastIndexOf('#'); return m.Groups[1].Value + p.nome + " " + (c >= 0 ? m.Groups[3].Value.Substring(c) : "#" + n); });
            t = Regex.Replace(t, "(<USEROVERRIDESFILE\\s+VALUE\\s*=\\s*\")[^\"]*", delegate(Match m) { return m.Groups[1].Value + @"Vehicles\Textures\CustomLiveries\Overrides\" + min + @"\" + min + ".xml"; });
            arqs[pasta + min + s + ".rcf"] = L1.GetBytes(t);
        }
        byte[] cs = car.Le(@"vehicles\" + b.Pasta + @"\" + b.Arq + ".csdbin"); if (cs != null) { string r = pasta + min + ".csdbin"; Codifica(cs, r); arqs[r] = cs; }
        byte[] motor, chassi; Fisicas(p, b, 23, out motor, out chassi); arqs[fis + @"engines\" + min + ".edfbin"] = motor; arqs[fis + @"chassis\" + min + ".cdfbin"] = chassi;
        Indice ix = new Indice(per.Le(fis + @"vehicles\" + b.Fisico + ".vdfm")); ix.Aponta(Indice.Motor, id); ix.Aponta(Indice.Chassi, id);
        string rv = fis + @"vehicles\" + min + ".vdfm"; arqs[rv] = ix.Grava(Codigo.De(rv));
        byte[] fi = per.Le(fis + @"statistics\" + b.Fisico + ".mrdf"); if (fi != null && fi.Length >= 0x4C) { string r = fis + @"statistics\" + min + ".mrdf"; Codifica(fi, r); Buffer.BlockCopy(BitConverter.GetBytes((float)p.kg), 0, fi, 0x3C, 4); Buffer.BlockCopy(BitConverter.GetBytes((float)(BitConverter.ToSingle(fi, 0x48) * p.pot / 100)), 0, fi, 0x48, 4); arqs[r] = fi; }
        byte[] foto = FotoCrua(b); if (foto == null || nums.Count == 0) throw new Aviso("Couldn't find this car's picture. Use another base car.");
        string dir = @"GUI\vehicleimages\vehicleimages_" + min + @"\" + min + "_livery_", prim = dir + nums[0].ToString("00") + ".dds"; arqs[prim] = foto; foreach (int n in nums.Distinct().Skip(1)) ligas[dir + n.ToString("00") + ".dds"] = prim;
        foreach (string s in new string[] { "", "_Cockpit", "_Livery" }) { string r = @"Pakfiles\Vehicles\" + b.Arq + s + ".bff"; if (File.Exists(Em(r)) || s == "") ligas[@"Pakfiles\Vehicles\" + id + s + ".bff"] = "*" + r; }
        string mod = @"UserData\Mods\" + id + @"\"; arqs[mod + "vehiclelist.lst"] = L1.GetBytes(pasta + min + ".crd\r\n"); arqs[mod + "driveline.rg"] = L1.GetBytes(Transmissao(b, id));
        arqs[mod + id + ".xml"] = L1.GetBytes("<?xml version=\"1.0\"?>\r\n<Reflection>\r\n    <class name=\"BRTTIRefCount\" base=\"root class\" />\r\n    <class name=\"BPersistent\" base=\"BRTTIRefCount\">\r\n        <prop name=\"Name\" type=\"String\" />\r\n    </class>\r\n    <class name=\"ModDetails\" base=\"BPersistent\">\r\n        <prop name=\"DisplayName\" type=\"String\" />\r\n    </class>\r\n    <data class=\"ModDetails\" id=\"0x" + ((uint)Codigo.De(id)).ToString("X8") + "\">\r\n        <prop name=\"Name\" data=\"" + id + "\" />\r\n        <prop name=\"DisplayName\" data=\"" + p.nome + "\" />\r\n    </data>\r\n</Reflection>\r\n");
    }

    void ColocaCopia(Projeto p)
    {
        if (CopiaNoJogo(p.id)) TiraCopia(p.id);
        Dictionary<string, byte[]> a = new Dictionary<string, byte[]>(); Dictionary<string, string> l = new Dictionary<string, string>(); Monta(p, a, l);
        List<string> rels = a.Keys.Concat(l.Keys).ToList(); string ja = rels.FirstOrDefault(r => File.Exists(Em(r))); if (ja != null) throw new Aviso("The game already has a file with this name: " + ja + ". Give the car another name.");
        Directory.CreateDirectory(Path.GetDirectoryName(Manifesto(p.id))); File.WriteAllLines(Manifesto(p.id), rels.ToArray(), new UTF8Encoding(false));
        try
        {
            foreach (KeyValuePair<string, byte[]> k in a) { string d = Em(k.Key); Directory.CreateDirectory(Path.GetDirectoryName(d)); File.WriteAllBytes(d, k.Value); }
            foreach (KeyValuePair<string, string> k in l) Liga(Em(k.Key), k.Value[0] == '*' ? CaminhoLimpo(k.Value.Substring(1)) : Em(k.Value));
        }
        catch { TiraCopia(p.id); throw; }
    }

    static readonly string[] Fixas = { "vehicles", @"vehicles\textures", "userdata", @"userdata\mods", "gui", @"gui\vehicleimages", "pakfiles", @"pakfiles\vehicles" };
    void TiraCopia(string id)
    {
        string m = Manifesto(id); if (!File.Exists(m)) return; HashSet<string> dirs = ApagaSoltos(File.ReadAllLines(m)); File.Delete(m); ApagaVazias(dirs);
    }
    /// <summary>Apaga arquivos que a Oficina criou e devolve as pastas por onde passou.</summary>
    HashSet<string> ApagaSoltos(IEnumerable<string> rels)
    {
        string raiz = Path.GetFullPath(Raiz).TrimEnd('\\') + "\\"; HashSet<string> dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string r in rels)
        {
            if (r.Trim().Length == 0) continue; string c = Path.GetFullPath(Em(r)); if (!c.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) continue;
            if (File.Exists(c)) File.Delete(c); for (string d = Path.GetDirectoryName(r); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) dirs.Add(d);
        }
        return dirs;
    }
    void ApagaVazias(HashSet<string> dirs)
    {
        foreach (string d in dirs.OrderByDescending(x => x.Length)) if (!Fixas.Contains(d.ToLowerInvariant()) && Directory.Exists(Em(d)) && !Directory.EnumerateFileSystemEntries(Em(d)).Any()) Directory.Delete(Em(d));
    }

    /// <summary>Mods instalados fora da Oficina que deixaram a mesma lista de arquivos.</summary>
    public List<string> CopiasSoltas(IEnumerable<string> meus)
    {
        string d = Em(@"UserData\Mods"); if (!Directory.Exists(d)) return new List<string>(); HashSet<string> m = new HashSet<string>(meus, StringComparer.OrdinalIgnoreCase);
        return Directory.GetDirectories(d).Select(x => Path.GetFileName(x)).Where(x => CopiaNoJogo(x) && !m.Contains(x)).ToList();
    }

    // ------------------------------------------------------------------ forma 2: o próprio carro original
    string PastaOriginais { get { return Em(@"UserData\OficinaAMS2"); } }
    string ArqEstado { get { return Path.Combine(PastaOriginais, "estado.json"); } }
    string Guardado(string rel) { return Path.Combine(PastaOriginais, rel.Replace('\\', '_') + ".original"); }
    static string Hash(string p) { using (MD5 m = MD5.Create()) using (FileStream f = Pacote.AbreLeitura(p)) return BitConverter.ToString(m.ComputeHash(f)).Replace("-", ""); }

    EstadoOriginais estadoMem; DateTime estadoHora;
    public EstadoOriginais Originais()
    {
        if (!File.Exists(ArqEstado)) { estadoMem = null; return new EstadoOriginais(); }
        DateTime t = File.GetLastWriteTimeUtc(ArqEstado); if (estadoMem == null || t != estadoHora) { estadoMem = new JavaScriptSerializer().Deserialize<EstadoOriginais>(File.ReadAllText(ArqEstado)); estadoHora = t; } return estadoMem;
    }
    /// <summary>Caminho do pacote sem alteração: o guardado, se a Oficina mudou o que está no jogo.</summary>
    string CaminhoLimpo(string rel) { if (Originais().alterados.Any(x => Igual(x.rel, rel)) && File.Exists(Guardado(rel))) return Guardado(rel); return Em(rel); }

    /// <summary>Devolve os pacotes guardados. Se o Steam já trocou o pacote por um novo, fica o novo.</summary>
    void RestauraOriginais()
    {
        EstadoOriginais e = Originais();
        foreach (Alterado a in e.alterados)
        {
            string j = Em(a.rel), g = Guardado(a.rel); if (!File.Exists(g)) continue;
            if (!File.Exists(j)) File.Move(g, j); else if (Hash(j) == a.hash) { File.Delete(j); File.Move(g, j); } else File.Delete(g);
        }
        ApagaVazias(ApagaSoltos(e.soltos)); if (File.Exists(ArqEstado)) File.Delete(ArqEstado); estadoMem = null; if (Directory.Exists(PastaOriginais) && !Directory.EnumerateFileSystemEntries(PastaOriginais).Any()) Directory.Delete(PastaOriginais);
    }

    void AplicaOriginais(List<Projeto> ativos)
    {
        RestauraOriginais(); if (ativos.Count == 0) return;
        Dictionary<string, Dictionary<string, byte[]>> t = new Dictionary<string, Dictionary<string, byte[]>>(StringComparer.OrdinalIgnoreCase); t[Menu] = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase); Dictionary<string, string> dono = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); Queue<string> livres = new Queue<string>(Emprestaveis());
        foreach (Projeto p in ativos)
        {
            CarroBase b = Carro(p.baseArq); byte[] mo = null, ch = null; string pk = @"Pakfiles\Vehicles\" + b.Arq + ".bff"; Pacote pm = Abre(Em(Menu)), pc = Abre(Em(pk)); string am = ArqMotor(b.Motor);
            foreach (int bits in new int[] { 23, 14, 12, 10 }) { Fisicas(p, b, bits, out mo, out ch); if (pm.Cabe(am, mo) && (!pc.Tem(am) || pc.Cabe(am, mo))) break; if (bits == 10) Fisicas(p, b, 23, out mo, out ch); }
             t[pk] = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, byte[]> k in new Dictionary<string, byte[]> { { ArqMotor(b.Motor), mo }, { ArqChassi(b.Chassi), ch } })
            {
                string o; if (dono.TryGetValue(k.Key, out o)) throw new Aviso("\"" + p.nome + "\" and \"" + o + "\" use the same game part. Deactivate one of them or use a copy."); dono[k.Key] = p.nome; t[Menu][k.Key] = k.Value; if (Abre(Em(pk)).Tem(k.Key)) t[pk][k.Key] = k.Value;
            }
            if (MudaPneu(p)) { if (!t.ContainsKey(Persist)) t[Persist] = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase); PoePneu(t[Persist], p, b, livres); }
        }
        Directory.CreateDirectory(PastaOriginais); EstadoOriginais e = new EstadoOriginais(); e.projetos = ativos; e.versao = EstadoOriginais.Atual;
        try
        {
            foreach (KeyValuePair<string, Dictionary<string, byte[]>> k in t) { string novo = Guardado(k.Key) + ".novo"; new Pacote(Em(k.Key)).GravaCopia(novo, k.Value); Alterado a = new Alterado(); a.rel = k.Key; a.hash = Hash(novo); e.alterados.Add(a); }
            File.WriteAllText(ArqEstado, new JavaScriptSerializer().Serialize(e)); estadoMem = null;
            foreach (Alterado a in e.alterados) { File.Move(Em(a.rel), Guardado(a.rel)); File.Move(Guardado(a.rel) + ".novo", Em(a.rel)); }
        }
        catch { RestauraOriginais(); foreach (string r in t.Keys) if (File.Exists(Guardado(r) + ".novo")) File.Delete(Guardado(r) + ".novo"); throw; }
    }
    /// <summary>Ao abrir: se o Steam trocou algum pacote alterado, se a última troca parou no meio ou se foi feita por uma versão que gravava outra coisa, devolve os originais.</summary>
    public void Sincroniza()
    {
        lock (trava)
        {
            EstadoOriginais e = Originais(); bool inteiro = e.alterados.All(a => File.Exists(Em(a.rel)) && File.Exists(Guardado(a.rel)) && Hash(Em(a.rel)) == a.hash) && e.soltos.Count == 0 && (e.alterados.Count == 0 || e.versao == EstadoOriginais.Atual); if (!inteiro) { ExigeFechado(); RestauraOriginais(); }
            if (Directory.Exists(PastaOriginais) && (IgnoraJogoAberto || !Aberto())) foreach (string f in Directory.GetFiles(PastaOriginais, "*.novo")) File.Delete(f);
        }
    }
    public bool OriginalAtivo(string id) { return Originais().projetos.Any(x => x.id == id); }

    // ------------------------------------------------------------------ o que a tela usa
    public bool NoJogo(Projeto p) { return p.modo == "copia" ? CopiaNoJogo(p.id) : OriginalAtivo(p.id); }
    public void Coloca(Projeto p)
    {
        lock (trava) { ExigeFechado(); Confere(p); if (p.modo == "copia") { ColocaCopia(p); return; } List<Projeto> l = Originais().projetos.Where(x => x.id != p.id && !Igual(x.baseArq, p.baseArq)).ToList(); /* só uma configuração por vez altera o mesmo original */ List<Projeto> antes = Originais().projetos.ToList(); l.Add(p); ConfereNomes(l, p); try { AplicaOriginais(l); } catch { AplicaOriginais(antes); throw; } }
    }
    public void Tira(string id) { lock (trava) { ExigeFechado(); TiraCopia(id); if (OriginalAtivo(id)) AplicaOriginais(Originais().projetos.Where(x => x.id != id).ToList()); } }
    public void TiraTodos(IEnumerable<string> ids) { lock (trava) { ExigeFechado(); foreach (string i in ids) TiraCopia(i); RestauraOriginais(); } }
}

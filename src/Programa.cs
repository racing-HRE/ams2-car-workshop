// Oficina AMS2: servidor local com a tela (web\index.html) e, no arquivo enviado a amigos, uma janela de dois botões.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;

#if !HUB
[assembly: AssemblyTitle("AMS2 Car Workshop")]
[assembly: AssemblyProduct("AMS2 Car Workshop")]
[assembly: AssemblyVersion("1.9.0.0")]
#endif

class Guarda
{
    readonly string arq; public List<Projeto> Projetos = new List<Projeto>();
    public Guarda(string pasta) { Directory.CreateDirectory(pasta); arq = Path.Combine(pasta, "carros.json"); if (File.Exists(arq)) Projetos = new JavaScriptSerializer().Deserialize<List<Projeto>>(File.ReadAllText(arq)) ?? new List<Projeto>(); }
    public void Salva() { string t = arq + ".novo"; File.WriteAllText(t, new JavaScriptSerializer().Serialize(Projetos)); if (File.Exists(arq)) File.Replace(t, arq, null); else File.Move(t, arq); }
    public string NovoId(string nome)
    {
        string b = "OF" + Regex.Replace(Jogo.SemAcento(nome), "[^A-Za-z0-9]", ""); if (b.Length > 22) b = b.Substring(0, 22); string r = b; int n = 2;
        while (Projetos.Any(p => string.Equals(p.id, r, StringComparison.OrdinalIgnoreCase))) r = b + (n++); return r;
    }
    public int NovoNumero() { foreach (int n in new int[] { 51, 349 }.Concat(Enumerable.Range(900, 90))) if (!Projetos.Any(p => p.numero == n)) return n; throw new Aviso("You've reached the configuration limit. Delete one to create another."); }
}

class Servidor
{
    readonly Jogo jogo; readonly Guarda guarda; readonly HttpListener http = new HttpListener(); readonly string senha = Guid.NewGuid().ToString("N"); public readonly string Pagina; readonly JavaScriptSerializer js = new JavaScriptSerializer(); readonly object trava = new object();
    readonly string pastaExporta; DateTime ultimo = DateTime.UtcNow; public readonly int Porta; int ocupados; bool saindo; public bool Vivo { get { return ocupados > 0 || (DateTime.UtcNow - ultimo).TotalSeconds < (saindo ? 8 : 300); } }

    public Servidor(Jogo j, Guarda g, int porta, string exporta)
    {
        jogo = j; guarda = g; Porta = porta; pastaExporta = exporta; js.MaxJsonLength = 1 << 26;
        using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html"), Encoding.UTF8)) Pagina = r.ReadToEnd().Replace("%SENHA%", senha);
        http.Prefixes.Add("http://localhost:" + porta + "/"); http.Start(); Thread t = new Thread(Ouve); t.IsBackground = true; t.Start();
    }
    /// <summary>Dentro do AMS2 Hub: quem escuta a porta é a Parte, que repassa os pedidos para Atende.</summary>
    public Servidor(Jogo j, Guarda g, int porta, string exporta, string senhaDoHub)
    {
        jogo = j; guarda = g; Porta = porta; pastaExporta = exporta; js.MaxJsonLength = 1 << 26; senha = senhaDoHub;
        using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("oficina.html"), Encoding.UTF8)) Pagina = r.ReadToEnd().Replace("%SENHA%", senha);
    }
    /// <summary>Configurações que estão no jogo agora: quantas são e o nome dos carros originais alterados.</summary>
    public void Ativos(out int total, out List<string> originais)
    {
        List<Projeto> no; lock (trava) no = guarda.Projetos.Where(p => jogo.NoJogo(p)).ToList();
        total = no.Count; originais = no.Where(p => p.modo == "original").Select(p => { try { return jogo.Carro(p.baseArq).Nome; } catch (Aviso) { return p.nome; } }).Distinct().ToList();
    }
    public void Para() { try { http.Stop(); } catch { } }
    void Ouve() { while (http.IsListening) { HttpListenerContext c; try { c = http.GetContext(); } catch { return; } ThreadPool.QueueUserWorkItem(delegate { Atende(c); }); } }

    static void Envia(HttpListenerContext c, int st, string tipo, byte[] b) { try { c.Response.StatusCode = st; c.Response.ContentType = tipo; c.Response.Headers["X-Content-Type-Options"] = "nosniff"; if (tipo != "image/png") c.Response.Headers["Cache-Control"] = "no-store"; else c.Response.Headers["Cache-Control"] = "max-age=86400"; c.Response.ContentLength64 = b.Length; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } catch { } }
    void Json(HttpListenerContext c, int st, object o) { Envia(c, st, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(js.Serialize(o))); }

    public void Atende(HttpListenerContext c)
    {
        ultimo = DateTime.UtcNow; saindo = false; Interlocked.Increment(ref ocupados);
        try
        {
            string host = c.Request.Headers["Host"] ?? ""; if (host != "localhost:" + Porta) { Json(c, 403, new { erro = "Address refused." }); return; }
            string p = c.Request.Url.AbsolutePath; System.Collections.Specialized.NameValueCollection q = c.Request.QueryString;
            if (p == "/") { Envia(c, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Pagina)); return; }
            if (p == "/sair" && q["s"] == senha) { Json(c, 200, new { ok = true }); saindo = true; return; }
            if (p == "/foto") { byte[] b = jogo.FotoPng(jogo.Carro(q["n"]), q["g"] == "1" ? 1 : 2); if (b == null) Json(c, 404, new { erro = "No picture." }); else Envia(c, 200, "image/png", b); return; }
            if (p.StartsWith("/api/") && c.Request.Headers["X-Oficina"] != senha) { Json(c, 403, new { erro = "Open Car Workshop again." }); return; }
            if (p == "/api/estado") { Json(c, 200, Estado()); return; }
            if (p == "/api/bases") { Json(c, 200, jogo.Carros().Select(Resumo).ToList()); return; }
            if (p == "/api/base") { CarroBase b = jogo.Carro(q["n"]); Json(c, 200, new { carro = Resumo(b), curva = jogo.CurvaDe(b), divide = jogo.Divide(b), emprestaveis = jogo.PrecisaNome(b) ? jogo.Emprestaveis().Count : -1, temPneu = jogo.TemPneu(b), chuva = jogo.MudaChuva(b) }); return; }
            if (c.Request.HttpMethod != "POST") { Json(c, 404, new { erro = "Not found." }); return; }
            string corpo; using (StreamReader r = new StreamReader(c.Request.InputStream, Encoding.UTF8)) corpo = r.ReadToEnd();
            lock (trava)
            {
                if (p == "/api/salvar") { Json(c, 200, SalvaCarro(corpo)); return; }
                Dictionary<string, string> d = js.Deserialize<Dictionary<string, string>>(corpo) ?? new Dictionary<string, string>(); string id = d.ContainsKey("id") ? d["id"] : null;
                if (p == "/api/colocar") { jogo.Coloca(Acha(id)); Json(c, 200, Estado()); return; }
                if (p == "/api/tirar") { if (!Regex.IsMatch(id ?? "", "^[A-Za-z0-9_]+$")) throw new Aviso("Car not found."); jogo.Tira(id); Json(c, 200, Estado()); return; }
                if (p == "/api/tirartodos") { jogo.TiraTodos(guarda.Projetos.Select(x => x.id).Concat(jogo.CopiasSoltas(guarda.Projetos.Select(x => x.id))).ToList()); Json(c, 200, Estado()); return; }
                if (p == "/api/excluir") { Projeto x = Acha(id); if (jogo.NoJogo(x)) jogo.Tira(x.id); guarda.Projetos.Remove(x); guarda.Salva(); Json(c, 200, Estado()); return; }
                if (p == "/api/exportar") { Projeto x = Acha(id); jogo.Confere(x); string a = Amigos.Exporta(pastaExporta, x); try { Process.Start("explorer.exe", "/select,\"" + a + "\""); } catch { } Json(c, 200, new { arquivo = Path.GetFileName(a) }); return; }
            }
            Json(c, 404, new { erro = "Not found." });
        }
        catch (Exception x) { Json(c, 400, new { erro = Programa.Explica(x) }); }
        finally { Interlocked.Decrement(ref ocupados); ultimo = DateTime.UtcNow; }
    }

    Projeto Acha(string id) { Projeto p = guarda.Projetos.FirstOrDefault(x => x.id == id); if (p == null) throw new Aviso("This configuration no longer exists."); return p; }
    static object Resumo(CarroBase b) { return new { arq = b.Arq, nome = b.Nome, classe = b.Classe, turbo = b.Turbo, hp = Math.Round(b.Hp), kg = Math.Round(b.Kg), cg = Math.Round(b.Cg * 100), tras = Math.Round(b.Tras * 100), ar = Math.Round(b.Ar * 100), ader = 100, freioMax = b.FreioMax, down = b.Down, downMax = b.DownMax }; }
    object Estado()
    {
        Dictionary<string, CarroBase> b = jogo.Carros().GroupBy(x => x.Arq.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        return new { aberto = Jogo.Aberto(), soltos = jogo.CopiasSoltas(guarda.Projetos.Select(x => x.id)), carros = guarda.Projetos.Select(p => { CarroBase c; b.TryGetValue(p.baseArq.ToLowerInvariant(), out c); return new { p = p, noJogo = jogo.NoJogo(p), b = c == null ? null : Resumo(c) }; }).ToList() };
    }

    class Pedido { public Projeto carro; public bool colocar; }
    object SalvaCarro(string corpo)
    {
        Pedido d = js.Deserialize<Pedido>(corpo); Projeto n = d.carro; jogo.Confere(n); Projeto a = string.IsNullOrEmpty(n.id) ? null : Acha(n.id); bool estava = a != null && jogo.NoJogo(a);
        if (guarda.Projetos.Any(x => x != a && string.Equals(x.nome, n.nome, StringComparison.OrdinalIgnoreCase))) throw new Aviso("You already have a configuration with this name.");
        if (a == null) { n.id = guarda.NovoId(n.nome); n.numero = guarda.NovoNumero(); } else n.numero = a.numero;
        if (estava) jogo.Tira(a.id); // a forma pode ter mudado
        if (a == null) guarda.Projetos.Add(n); else guarda.Projetos[guarda.Projetos.IndexOf(a)] = n; guarda.Salva();
        if (d.colocar || estava) jogo.Coloca(n); return Estado();
    }
}

/// <summary>O arquivo enviado a amigos: este mesmo programa com a receita do carro no fim. Nada da Reiza vai junto.</summary>
static class Amigos
{
    static readonly byte[] Marca = Encoding.ASCII.GetBytes("OFICINA-AMS2-CARROS-1");
    public static string Exporta(string pasta, Projeto p)
    {
        byte[] exe = SemCarga(Molde()), c = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new List<Projeto> { p })); Directory.CreateDirectory(pasta); string a = Path.Combine(pasta, "Install " + p.nome.Trim('.', ' ') + ".exe");
        using (FileStream f = File.Create(a)) { f.Write(exe, 0, exe.Length); f.Write(c, 0, c.Length); f.Write(BitConverter.GetBytes(c.Length), 0, 4); f.Write(Marca, 0, Marca.Length); } return a;
    }
    /// <summary>O programa que vai para os amigos. No hub, é a Oficina sozinha, guardada dentro dele.</summary>
    static byte[] Molde()
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("OficinaAmigos.exe"))
        {
            if (s == null) return File.ReadAllBytes(Application.ExecutablePath);
            MemoryStream m = new MemoryStream(); s.CopyTo(m); return m.ToArray();
        }
    }
    static bool Tem(byte[] b) { if (b.Length < Marca.Length + 4) return false; for (int i = 0; i < Marca.Length; i++) if (b[b.Length - Marca.Length + i] != Marca[i]) return false; return true; }
    static byte[] SemCarga(byte[] b) { if (!Tem(b)) return b; int n = BitConverter.ToInt32(b, b.Length - Marca.Length - 4); return b.Take(b.Length - Marca.Length - 4 - n).ToArray(); }
    public static List<Projeto> Carga(string exe) { byte[] b = File.ReadAllBytes(exe); if (!Tem(b)) return null; int n = BitConverter.ToInt32(b, b.Length - Marca.Length - 4); return new JavaScriptSerializer().Deserialize<List<Projeto>>(Encoding.UTF8.GetString(b, b.Length - Marca.Length - 4 - n, n)); }
}

class JanelaAmigos : Form
{
    readonly Jogo jogo; readonly List<Projeto> carros; readonly Label estado = new Label(); readonly Button poe = new Button(), tira = new Button(); readonly Color fundo = Color.FromArgb(17, 19, 23), claro = Color.FromArgb(232, 235, 239), azul = Color.FromArgb(28, 166, 255);
    public JanelaAmigos(Jogo j, List<Projeto> c)
    {
        jogo = j; carros = c; AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; Text = "AMS2 event car"; ClientSize = new Size(640, 400); BackColor = fundo; ForeColor = claro; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Label t = new Label(); t.Text = string.Join(", ", carros.Select(x => x.nome).ToArray()); t.Font = new Font("Segoe UI", 22, FontStyle.Bold); t.SetBounds(32, 24, 576, 48); t.AutoEllipsis = true;
        estado.Font = new Font("Segoe UI", 14); estado.SetBounds(32, 80, 576, 120);
        Botao(poe, "Add to the game", 216, azul, Color.FromArgb(4, 18, 29)); Botao(tira, "Remove from the game", 300, Color.FromArgb(38, 44, 53), claro);
        poe.Click += delegate { Faz(delegate { foreach (Projeto p in carros) jogo.Coloca(p); }, "Done. Open AMS2 and look for " + t.Text + "."); }; tira.Click += delegate { Faz(delegate { foreach (Projeto p in carros) jogo.Tira(p.id); }, "Done. AMS2 is back to how it was."); };
        Controls.AddRange(new Control[] { t, estado, poe, tira }); Atualiza(null);
    }
    void Botao(Button b, string s, int y, Color f, Color l) { b.Text = s; b.SetBounds(32, y, 576, 68); b.Font = new Font("Segoe UI", 18, FontStyle.Bold); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = f; b.ForeColor = l; }
    void Atualiza(string msg)
    {
        bool tem = carros.All(p => jogo.NoJogo(p)), algum = carros.Any(p => jogo.NoJogo(p)); poe.Enabled = tira.Enabled = true; poe.Visible = !tem; tira.Visible = algum; tira.Top = tem ? 216 : 300; bool orig = carros.Any(p => p.modo == "original");
        estado.Text = msg ?? (tem ? "The car is in your game. After the event, click \"Remove from the game\"." : orig ? "This event changes an original car in your game. Click \"Remove from the game\" when you finish, before racing with other people." : "The car is not in your game yet. Close AMS2 before you start.");
    }
    void Faz(Action a, string ok)
    {
        poe.Enabled = tira.Enabled = false; estado.Text = "Please wait, don't close this window."; Cursor = Cursors.WaitCursor; ControlBox = false;
        ThreadPool.QueueUserWorkItem(delegate { string m = ok; try { a(); } catch (Exception x) { m = Programa.Explica(x); } BeginInvoke((Action)delegate { ControlBox = true; Cursor = Cursors.Default; Atualiza(m); }); });
    }
}

static class Programa
{
    public static string Explica(Exception x)
    {
        if (x is Aviso) return x.Message; if (x is UnauthorizedAccessException) return "Windows didn't allow writing to the AMS2 folder. Close the game and Steam and try again.";
        if (x is IOException && !(x is InvalidDataException) && !(x is FileNotFoundException)) return "An AMS2 file is in use. Close the game and try again."; return "Something went wrong: " + x.Message;
    }
    static string Arg(string[] a, string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    [STAThread]
    static void Main(string[] a)
    {
        Application.EnableVisualStyles(); string exe = Application.ExecutablePath;
        try
        {
            List<Projeto> carga = Amigos.Carga(exe); string raiz = Arg(a, "--jogo") ?? Jogo.Encontra();
            if (raiz == null || !File.Exists(Path.Combine(raiz, @"Pakfiles\BOOTFLOW.bff")))
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog()) { d.Description = "Couldn't find Automobilista 2. Choose the folder where it is installed."; if (d.ShowDialog() != DialogResult.OK) return; raiz = d.SelectedPath; }
                if (!File.Exists(Path.Combine(raiz, @"Pakfiles\BOOTFLOW.bff"))) throw new Aviso("This is not the Automobilista 2 folder.");
            }
            Jogo jogo = new Jogo(raiz); jogo.IgnoraJogoAberto = a.Contains("--ignora-jogo-aberto"); jogo.Sincroniza();
            if (carga != null) { Application.Run(new JanelaAmigos(jogo, carga)); return; }
            string dados = Arg(a, "--dados") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OficinaAMS2"); int porta = int.Parse(Arg(a, "--porta") ?? "8789"); string url = "http://localhost:" + porta + "/"; bool primeiro;
            using (Mutex m = new Mutex(true, "OficinaAMS2-" + porta, out primeiro))
            {
                if (!primeiro) { if (!a.Contains("--sem-janela")) Tela(url); return; }
                Servidor s = new Servidor(jogo, new Guarda(dados), porta, Path.Combine(Path.GetDirectoryName(exe), "For friends")); if (!a.Contains("--sem-janela")) Tela(url);
                while (s.Vivo) Thread.Sleep(1000); s.Para();
            }
        }
        catch (Exception x) { MessageBox.Show(Explica(x), "AMS2 Car Workshop", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    static void Tela(string url)
    {
        foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }) { string e = Path.Combine(Environment.GetFolderPath(f), @"Microsoft\Edge\Application\msedge.exe"); if (File.Exists(e)) { Process.Start(e, "--app=" + url + " --window-size=1320,940"); return; } }
        Process.Start(url);
    }
}

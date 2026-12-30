// Car Workshop: local server with the screen (web\workshop.html) and, in the file sent to friends, a window with two buttons.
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
[assembly: AssemblyVersion("1.9.4.0")]
#endif

class Store
{
    readonly string fileName; public List<Project> Projects = new List<Project>();
    public Store(string folder) { Directory.CreateDirectory(folder); fileName = Path.Combine(folder, SavedFormat.ConfigurationsFile); if (File.Exists(fileName)) Projects = SavedFormat.Serializer().Deserialize<List<Project>>(File.ReadAllText(fileName)) ?? new List<Project>(); }
    public void Save() { string t = fileName + ".new"; File.WriteAllText(t, SavedFormat.Serializer().Serialize(Projects)); if (File.Exists(fileName)) File.Replace(t, fileName, null); else File.Move(t, fileName); }
    public string NewId(string name)
    {
        string b = "OF" + Regex.Replace(Game.PlainText(name), "[^A-Za-z0-9]", ""); if (b.Length > 22) b = b.Substring(0, 22); string r = b; int n = 2;
        while (Projects.Any(p => string.Equals(p.id, r, StringComparison.OrdinalIgnoreCase))) r = b + (n++); return r;
    }
    public int NewNumber() { foreach (int n in new int[] { 51, 349 }.Concat(Enumerable.Range(900, 90))) if (!Projects.Any(p => p.number == n)) return n; throw new UserError("You've reached the configuration limit. Delete one to create another."); }
}

class Server
{
    readonly Game game; readonly Store store; readonly HttpListener http = new HttpListener(); readonly string token = Guid.NewGuid().ToString("N"); public readonly string Page; readonly JavaScriptSerializer js = new JavaScriptSerializer(); readonly object gate = new object();
    readonly string exportFolder; DateTime last = DateTime.UtcNow; public readonly int Port; int busy; bool leaving; readonly HashSet<string> windows = new HashSet<string>(); /* the program stays open as long as one of its windows, also while the player is in the game */ public bool Alive { get { if (busy > 0) return true; int open; lock (windows) open = windows.Count; return (DateTime.UtcNow - last).TotalSeconds < (open > 0 ? 43200 : leaving ? 8 : 300); } }

    public Server(Game j, Store g, int port, string exportTo)
    {
        game = j; store = g; Port = port; exportFolder = exportTo; js.MaxJsonLength = 1 << 26;
        using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html"), Encoding.UTF8)) Page = r.ReadToEnd().Replace("%TOKEN%", token);
        http.Prefixes.Add("http://localhost:" + port + "/"); http.Start(); Thread t = new Thread(Listen); t.IsBackground = true; t.Start();
    }
    /// <summary>Inside AMS2 Hub, the hub listens to the port and passes the requests on to Serve.</summary>
    public Server(Game j, Store g, int port, string exportTo, string hubToken)
    {
        game = j; store = g; Port = port; exportFolder = exportTo; js.MaxJsonLength = 1 << 26; token = hubToken;
        using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("workshop.html"), Encoding.UTF8)) Page = r.ReadToEnd().Replace("%TOKEN%", token);
    }
    /// <summary>Configurations in the game right now: how many there are and the names of the changed original cars.</summary>
    public void ActiveOnes(out int total, out List<string> originals)
    {
        List<Project> installed; lock (gate) installed = store.Projects.Where(p => game.InGame(p)).ToList();
        total = installed.Count; originals = installed.Where(p => p.mode == "original").Select(p => { try { return game.Car(p.baseCar).Name; } catch (UserError) { return p.name; } }).Distinct().ToList();
    }
    public void Shutdown() { try { http.Stop(); } catch { } }
    void Listen() { while (http.IsListening) { HttpListenerContext c; try { c = http.GetContext(); } catch { return; } ThreadPool.QueueUserWorkItem(delegate { Serve(c); }); } }

    static void Send(HttpListenerContext c, int st, string type, byte[] b) { try { c.Response.StatusCode = st; c.Response.ContentType = type; c.Response.Headers["X-Content-Type-Options"] = "nosniff"; if (type != "image/png") c.Response.Headers["Cache-Control"] = "no-store"; else c.Response.Headers["Cache-Control"] = "max-age=86400"; c.Response.ContentLength64 = b.Length; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } catch { } }
    void Json(HttpListenerContext c, int st, object o) { Send(c, st, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(js.Serialize(o))); }

    public void Serve(HttpListenerContext c)
    {
        last = DateTime.UtcNow; leaving = false; Interlocked.Increment(ref busy);
        try
        {
            string host = c.Request.Headers["Host"] ?? ""; if (host != "localhost:" + Port) { Json(c, 403, new { error = "Address refused." }); return; }
            string p = c.Request.Url.AbsolutePath; System.Collections.Specialized.NameValueCollection q = c.Request.QueryString;
            if (p == "/") { Send(c, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page)); return; }
            if ((p == "/open" || p == "/exit") && q["s"] == token) { Json(c, 200, new { ok = true }); string w = q["w"] ?? ""; lock (windows) { if (p == "/open") windows.Add(w); else { windows.Remove(w); leaving = windows.Count == 0; } } return; }
            if (p == "/picture") { byte[] b = game.PicturePng(game.Car(q["n"]), q["g"] == "1" ? 1 : 2); if (b == null) Json(c, 404, new { error = "No picture." }); else Send(c, 200, "image/png", b); return; }
            if (p.StartsWith("/api/") && c.Request.Headers["X-Workshop"] != token) { Json(c, 403, new { error = "Open Car Workshop again." }); return; }
            if (p == "/api/state") { Json(c, 200, State()); return; }
            if (p == "/api/cars") { Json(c, 200, game.Cars().Select(Summary).ToList()); return; }
            if (p == "/api/car") { BaseCar b = game.Car(q["n"]); Json(c, 200, new { car = Summary(b), curve = game.PowerCurve(b), sharedWith = game.SharesWith(b), availableNames = game.NeedsName(b) ? game.AvailableNames().Count : -1, tireEditable = game.CanChangeTire(b), wet = game.ChangesWet(b), mods = game.ModsActive }); return; }
            if (c.Request.HttpMethod != "POST") { Json(c, 404, new { error = "Not found." }); return; }
            string body; using (StreamReader r = new StreamReader(c.Request.InputStream, Encoding.UTF8)) body = r.ReadToEnd();
            lock (gate)
            {
                if (p == "/api/save") { Json(c, 200, SaveCar(body)); return; }
                Dictionary<string, string> d = js.Deserialize<Dictionary<string, string>>(body) ?? new Dictionary<string, string>(); string id = d.ContainsKey("id") ? d["id"] : null;
                if (p == "/api/install") { game.Install(Find(id)); Json(c, 200, State()); return; }
                if (p == "/api/uninstall") { if (!Regex.IsMatch(id ?? "", "^[A-Za-z0-9_]+$")) throw new UserError("Car not found."); game.Uninstall(id); Json(c, 200, State()); return; }
                if (p == "/api/uninstallall") { game.UninstallAll(store.Projects.Select(x => x.id).Concat(game.OtherCopies(store.Projects.Select(x => x.id))).ToList()); Json(c, 200, State()); return; }
                if (p == "/api/delete") { Project x = Find(id); if (game.InGame(x)) game.Uninstall(x.id); store.Projects.Remove(x); store.Save(); Json(c, 200, State()); return; }
                if (p == "/api/export") { Project x = Find(id); game.Validate(x); string a = FriendFile.Export(exportFolder, x, game.Label(x)); try { Process.Start("explorer.exe", "/select,\"" + a + "\""); } catch { } Json(c, 200, new { fileName = Path.GetFileName(a) }); return; }
            }
            Json(c, 404, new { error = "Not found." });
        }
        catch (Exception x) { Json(c, 400, new { error = Program.Explain(x) }); }
        finally { Interlocked.Decrement(ref busy); last = DateTime.UtcNow; }
    }

    Project Find(string id) { Project p = store.Projects.FirstOrDefault(x => x.id == id); if (p == null) throw new UserError("This configuration no longer exists."); return p; }
    static object Summary(BaseCar b) { return new { fileName = b.FileName, name = b.Name, className = b.ClassName, turbo = b.Turbo, hp = Math.Round(b.Hp), kg = Math.Round(b.Kg), cg = Math.Round(b.Cg * 100), rear = Math.Round(b.Rear * 100), drag = Math.Round(b.Drag * 100), grip = 100, maxBrake = b.MaxBrake, downforce = b.Downforce, maxDownforce = b.MaxDownforce }; }
    object State()
    {
        Dictionary<string, BaseCar> b = game.Cars().GroupBy(x => x.FileName.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        return new { running = Game.IsRunning(), loose = game.OtherCopies(store.Projects.Select(x => x.id)), cars = store.Projects.Select(p => { BaseCar c; b.TryGetValue(p.baseCar.ToLowerInvariant(), out c); return new { p = p, inGame = game.InGame(p), b = c == null ? null : Summary(c) }; }).ToList() };
    }

    class SaveRequest { public Project car; public bool install; }
    object SaveCar(string body)
    {
        SaveRequest d = js.Deserialize<SaveRequest>(body); Project n = d.car; game.Validate(n); Project a = string.IsNullOrEmpty(n.id) ? null : Find(n.id); bool wasActive = a != null && game.InGame(a);
        if (store.Projects.Any(x => x != a && string.Equals(x.baseCar, n.baseCar, StringComparison.OrdinalIgnoreCase) && string.Equals(x.name, n.name, StringComparison.OrdinalIgnoreCase))) throw new UserError("This car already has a configuration with this name.");
        if (a == null) { n.id = store.NewId(n.name); n.number = store.NewNumber(); } else n.number = a.number;
        if (wasActive) game.Uninstall(a.id); // the mode may have changed
        if (a == null) store.Projects.Add(n); else store.Projects[store.Projects.IndexOf(a)] = n; store.Save();
        if (d.install || wasActive) game.Install(n); return State();
    }
}

/// <summary>The file sent to friends: this same program with the car's settings at the end. It contains nothing from Reiza.</summary>
static class FriendFile
{
    static readonly byte[] Marker = Encoding.ASCII.GetBytes("AMS2-CAR-WORKSHOP-1");
    public static string Export(string folder, Project p, string label)
    {
        byte[] exe = WithoutPayload(Template()), c = Encoding.UTF8.GetBytes(SavedFormat.Serializer().Serialize(new List<Project> { p })); Directory.CreateDirectory(folder); string a = Path.Combine(folder, "Install " + Regex.Replace(label, "[\\\\/:*?\"<>|]", " ").Trim('.', ' ') + ".exe");
        using (FileStream f = File.Create(a)) { f.Write(exe, 0, exe.Length); f.Write(c, 0, c.Length); f.Write(BitConverter.GetBytes(c.Length), 0, 4); f.Write(Marker, 0, Marker.Length); } return a;
    }
    /// <summary>The program that goes to friends. In the hub, it is Car Workshop alone, stored inside it.</summary>
    static byte[] Template()
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("FriendProgram.exe"))
        {
            if (s == null) return File.ReadAllBytes(Application.ExecutablePath);
            MemoryStream m = new MemoryStream(); s.CopyTo(m); return m.ToArray();
        }
    }
    static bool Has(byte[] b) { if (b.Length < Marker.Length + 4) return false; for (int i = 0; i < Marker.Length; i++) if (b[b.Length - Marker.Length + i] != Marker[i]) return false; return true; }
    static byte[] WithoutPayload(byte[] b) { if (!Has(b)) return b; int n = BitConverter.ToInt32(b, b.Length - Marker.Length - 4); return b.Take(b.Length - Marker.Length - 4 - n).ToArray(); }
    public static List<Project> Payload(string exe) { byte[] b = File.ReadAllBytes(exe); if (!Has(b)) return null; int n = BitConverter.ToInt32(b, b.Length - Marker.Length - 4); return SavedFormat.Serializer().Deserialize<List<Project>>(Encoding.UTF8.GetString(b, b.Length - Marker.Length - 4 - n, n)); }
}

class FriendWindow : Form
{
    readonly Game game; readonly List<Project> cars; readonly Label status = new Label(); readonly Button addButton = new Button(), removeButton = new Button(); readonly Color background = Color.FromArgb(17, 19, 23), light = Color.FromArgb(232, 235, 239), blue = Color.FromArgb(28, 166, 255);
    public FriendWindow(Game j, List<Project> c)
    {
        game = j; cars = c; AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; Text = "AMS2 event car"; ClientSize = new Size(640, 400); BackColor = background; ForeColor = light; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Label t = new Label(); t.Text = string.Join(", ", cars.Select(x => x.name).ToArray()); t.Font = new Font("Segoe UI", 22, FontStyle.Bold); t.SetBounds(32, 24, 576, 48); t.AutoEllipsis = true;
        status.Font = new Font("Segoe UI", 14); status.SetBounds(32, 80, 576, 120);
        SetupButton(addButton, "Add to the game", 216, blue, Color.FromArgb(4, 18, 29)); SetupButton(removeButton, "Remove from the game", 300, Color.FromArgb(38, 44, 53), light);
        addButton.Click += delegate { RunTask(delegate { foreach (Project p in cars) game.Install(p); }, "Done. Open AMS2 and look for " + t.Text + "."); }; removeButton.Click += delegate { RunTask(delegate { foreach (Project p in cars) game.Uninstall(p.id); }, "Done. AMS2 is back to how it was."); };
        Controls.AddRange(new Control[] { t, status, addButton, removeButton }); UpdateView(null);
    }
    void SetupButton(Button b, string s, int y, Color f, Color l) { b.Text = s; b.SetBounds(32, y, 576, 68); b.Font = new Font("Segoe UI", 18, FontStyle.Bold); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = f; b.ForeColor = l; }
    void UpdateView(string msg)
    {
        bool all = cars.All(p => game.InGame(p)), any = cars.Any(p => game.InGame(p)); addButton.Enabled = removeButton.Enabled = true; addButton.Visible = !all; removeButton.Visible = any; removeButton.Top = all ? 216 : 300; bool original = cars.Any(p => p.mode == "original");
        status.Text = msg ?? (all ? "The car is in your game. After the event, click \"Remove from the game\"." : original ? "This event changes an original car in your game. Click \"Remove from the game\" when you finish, before racing with other people." : "The car is not in your game yet. Close AMS2 before you start.");
    }
    void RunTask(Action a, string ok)
    {
        addButton.Enabled = removeButton.Enabled = false; status.Text = "Please wait, don't close this window."; Cursor = Cursors.WaitCursor; ControlBox = false;
        ThreadPool.QueueUserWorkItem(delegate { string m = ok; try { a(); } catch (Exception x) { m = Program.Explain(x); } BeginInvoke((Action)delegate { ControlBox = true; Cursor = Cursors.Default; UpdateView(m); }); });
    }
}

static class Program
{
    public static string Explain(Exception x)
    {
        if (x is UserError) return x.Message; if (x is UnauthorizedAccessException) return "Windows didn't allow writing to the AMS2 folder. Close the game and Steam and try again.";
        if (x is IOException && !(x is InvalidDataException) && !(x is FileNotFoundException)) return "An AMS2 file is in use. Close the game and try again."; return "Something went wrong: " + x.Message;
    }
    static string Arg(string[] a, string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    [STAThread]
    static void Main(string[] a)
    {
        Application.EnableVisualStyles(); string exe = Application.ExecutablePath;
        try
        {
            List<Project> payload = FriendFile.Payload(exe); string root = Arg(a, "--game") ?? Game.Locate();
            if (root == null || !File.Exists(Path.Combine(root, @"Pakfiles\BOOTFLOW.bff")))
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog()) { d.Description = "Couldn't find Automobilista 2. Choose the folder where it is installed."; if (d.ShowDialog() != DialogResult.OK) return; root = d.SelectedPath; }
                if (!File.Exists(Path.Combine(root, @"Pakfiles\BOOTFLOW.bff"))) throw new UserError("This is not the Automobilista 2 folder.");
            }
            Game game = new Game(root); game.IgnoreRunningGame = a.Contains("--ignore-running-game"); game.Sync();
            if (payload != null) { Application.Run(new FriendWindow(game, payload)); return; }
            string data = Arg(a, "--data") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), SavedFormat.Folder); int port = int.Parse(Arg(a, "--port") ?? "8789"); string url = "http://localhost:" + port + "/"; bool first;
            using (Mutex m = new Mutex(true, SavedFormat.Folder + "-" + port, out first))
            {
                if (!first) { if (!a.Contains("--no-window")) ShowPage(url); return; }
                Server s = new Server(game, new Store(data), port, Path.Combine(Path.GetDirectoryName(exe), "For friends")); if (!a.Contains("--no-window")) ShowPage(url);
                while (s.Alive) Thread.Sleep(1000); s.Shutdown();
            }
        }
        catch (Exception x) { MessageBox.Show(Explain(x), "AMS2 Car Workshop", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    static void ShowPage(string url)
    {
        foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }) { string e = Path.Combine(Environment.GetFolderPath(f), @"Microsoft\Edge\Application\msedge.exe"); if (File.Exists(e)) { Process.Start(e, "--app=" + url + " --window-size=1320,940"); return; } }
        Process.Start(url);
    }
}

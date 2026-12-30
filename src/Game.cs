// The installed game: where it is, which cars it has, and the two ways to change a car (copy or original).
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

/// <summary>Error with a text ready to show to the user.</summary>
class UserError : Exception { public UserError(string m) : base(m) { } }

class BaseCar
{
    public string FileName, Folder, InternalName, Name, ClassName, PhysicsName, Properties, Engine, Chassis, Tire; public bool Turbo;
    public double Hp, Kg, Cg, Rear, Drag, MaxBrake, Downforce, MaxDownforce;
}

class Project
{
    public string id, name, baseCar, mode, carClass; public int number;
    public double power, kg, cg, rear, drag, grip, brake, downforce; /* downforce: kilograms of air load at 200 km/h; 0 = same as the original */
}

class ChangedFile { public string rel, hash; }
class OriginalsState { public const int Current = 2; /* goes up when what Car Workshop writes to the originals changes */ public int version; public List<ChangedFile> changed = new List<ChangedFile>(); public List<Project> projects = new List<Project>(); /* only version 1.4 created these: tires with a new name, which crashed the game */ public List<string> loose = new List<string>(); }

class Game
{
    static readonly Encoding L1 = Encoding.GetEncoding(28591);
    const string Boot = @"Pakfiles\BOOTFLOW.bff", Persist = @"Pakfiles\PHYSICSPERSISTENT.bff", Menu = @"Pakfiles\PHYSICSMENU.bff", Pictures = @"Pakfiles\GUIVEHICLEIMAGES.bff", Liveries = @"Pakfiles\Vehicles\vehiclespersistent.bff";
    public readonly string Root;
    public bool IgnoreRunningGame;
    readonly object gate = new object();
    readonly Dictionary<string, KeyValuePair<DateTime, Package>> opened = new Dictionary<string, KeyValuePair<DateTime, Package>>();
    List<BaseCar> cars; Tires tires; string stamp;

    public Game(string root) { Root = root; }

    public static string Locate()
    {
        string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; if (steam == null) return null;
        List<string> libs = new List<string>(); libs.Add(steam); string v = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
        if (File.Exists(v)) foreach (Match m in Regex.Matches(File.ReadAllText(v), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        List<string> found = libs.Select(l => Path.Combine(l.Replace('/', '\\'), @"steamapps\common\Automobilista 2")).Where(p => File.Exists(Path.Combine(p, Boot))).ToList();
        return found.FirstOrDefault(p => (File.Exists(Path.Combine(p, Persist)) || File.Exists(Path.Combine(p, Persist) + ".orig")) && File.Exists(Path.Combine(p, Menu))) ?? found.FirstOrDefault(); // a leftover folder in another Steam library may be incomplete
    }

    string FullPath(string rel) { return Path.Combine(Root, rel); }
    public static bool IsRunning() { return Process.GetProcessesByName("AMS2").Length + Process.GetProcessesByName("AMS2AVX").Length > 0; }
    // Track mods and older car mods come with "bootfiles": AMS2 Content Manager renames BOOTFLOW.bff and PHYSICSPERSISTENT.bff to .orig, unpacks both and puts a copy of BOOTSPLASH.bff in place of the first.
    // Engine and chassis are in packages that bootfiles leave alone, so only the tire grip depends on them.
    const string CarList = @"vehicles\vehiclelist.lst";
    string Moved(string rel) { return FullPath(rel) + ".orig"; }
    bool HasCarList(string path) { if (!File.Exists(path)) return false; try { return OpenPackage(path).Has(CarList); } catch (Exception) { return false; } }
    /// <summary>Mods took the original packages out of place and kept them.</summary>
    public bool ModsActive { get { return (!File.Exists(FullPath(Persist)) && File.Exists(Moved(Persist))) || (File.Exists(Moved(Boot)) && !HasCarList(FullPath(Boot))); } }
    /// <summary>Stops before anything is read or restored when the original packages can't be trusted.</summary>
    public void RequireGameFiles()
    {
        string folder = "\n\nGame folder: " + Root;
        if (ModsActive && Originals().changed.Any(x => Same(x.rel, Persist))) throw new UserError("Mods were installed while a configuration with changed tire grip was active.\n\nUninstall the mods, open Car Workshop and click Deactivate all. Then install the mods again." + folder);
        foreach (string rel in new string[] { Boot, Persist, Menu })
        {
            string p = CleanPath(rel); if (rel == Boot ? HasCarList(p) : File.Exists(p)) continue;
            throw new UserError("Car Workshop didn't find the original " + Path.GetFileName(rel) + " in the Automobilista 2 folder.\n\nSome mods replace it, mostly tracks and older cars. If you use mods, uninstall them and open Car Workshop again. If you don't, verify the game files on Steam." + folder);
        }
    }
    void RequireClosed() { RequireGameFiles(); if (!IgnoreRunningGame && IsRunning()) throw new UserError("AMS2 is running. Close the game and try again."); }

    Package OpenPackage(string path)
    {
        lock (opened)
        {
            DateTime t = File.GetLastWriteTimeUtc(path); KeyValuePair<DateTime, Package> k;
            if (opened.TryGetValue(path, out k) && k.Key == t) return k.Value;
            Package p = new Package(path); opened[path] = new KeyValuePair<DateTime, Package>(t, p); return p;
        }
    }
    public Package Clean(string rel) { return OpenPackage(CleanPath(rel)); }

    // ------------------------------------------------------------------ cars in the game
    static string Field(string crd, string name) { Match m = Regex.Match(crd, "<prop\\s+name=\"" + Regex.Escape(name) + "\"\\s+data=\"([^\"]*)\""); return m.Success ? m.Groups[1].Value : ""; }

    public List<BaseCar> Cars()
    {
        lock (gate)
        {
            RequireGameFiles(); string c = File.GetLastWriteTimeUtc(CleanPath(Boot)).Ticks + "|" + File.GetLastWriteTimeUtc(CleanPath(Persist)).Ticks + "|" + File.GetLastWriteTimeUtc(CleanPath(Menu)).Ticks;
            if (cars != null && stamp == c) return cars;
            Package boot = Clean(Boot), per = Clean(Persist), menu = Clean(Menu); List<BaseCar> r = new List<BaseCar>();
            foreach (string line in boot.ReadText(@"vehicles\vehiclelist.lst").Split('\n'))
            {
                Match m = Regex.Match(line.Trim(), @"^vehicles\\(.+)\\([^\\]+)\.crd$", RegexOptions.IgnoreCase); if (!m.Success) continue;
                string t = boot.ReadText(@"vehicles\" + m.Groups[1].Value + @"\" + m.Groups[2].Value + ".crd"); if (t == null) continue;
                BaseCar b = new BaseCar(); b.Folder = m.Groups[1].Value; b.FileName = m.Groups[2].Value; b.InternalName = Field(t, "Name"); b.Name = Field(t, "Vehicle Name"); b.ClassName = Field(t, "Vehicle Class"); b.PhysicsName = Field(t, "Vehicle Physics Model"); b.Properties = Field(t, "Vehicle Properties");
                byte[] v = per.Read(@"vehicles\physics\vehicles\" + b.PhysicsName + ".vdfm"); if (v == null) continue;
                CarIndex ix = new CarIndex(v); b.Engine = ix.Name(CarIndex.Engine); b.Chassis = ix.Name(CarIndex.Chassis); b.Turbo = ix.Uses(CarIndex.Turbo); b.Tire = ix.Uses(CarIndex.Tire) ? ix.Name(CarIndex.Tire) : "";
                byte[] mo = menu.Read(EngineFile(b.Engine)), ch = menu.Read(ChassisFile(b.Chassis)); if (mo == null || ch == null) continue;
                FieldValue kg = Physics.Field(ch, Physics.MassCode), cg = Physics.Field(ch, Physics.CgHeightCode), tr = Physics.Field(ch, Physics.RearWeightCode), drag = Physics.Field(ch, Physics.DragCode); if (kg == null || cg == null || tr == null || drag == null) continue;
                b.Hp = Physics.Horsepower(Physics.TorqueCurve(mo)); b.Kg = kg.V; b.Cg = cg.V; b.Rear = tr.V; b.Drag = drag.V; List<FieldValue> fr = Physics.Brakes(ch); b.MaxBrake = fr.Count == 0 ? 0 : Physics.BrakeLimit(fr); if (Physics.HasDownforce(ch)) { b.Downforce = Math.Max(0, Math.Round(Physics.DownforceOf(ch) / 10) * 10); b.MaxDownforce = Math.Max(1100, b.Downforce + 500); } r.Add(b);
            }
            r.Sort(delegate(BaseCar x, BaseCar y) { return string.Compare(x.Name, y.Name, StringComparison.CurrentCultureIgnoreCase); });
            try { tires = new Tires(per.Read(Tires.TireBin)); } catch (Exception) { tires = null; } /* if AMS2 changes this file, only the tire grip stops working */ cars = r; stamp = c; return r;
        }
    }
    public BaseCar Car(string file) { BaseCar b = Cars().FirstOrDefault(x => string.Equals(x.FileName, file, StringComparison.OrdinalIgnoreCase)); if (b == null) throw new UserError("The base car doesn't exist in this version of the game."); return b; }

    static string EngineFile(string n) { return @"vehicles\physics\engines\" + n + ".edfbin"; }
    static string ChassisFile(string n) { return @"vehicles\physics\chassis\" + n + ".cdfbin"; }
    public List<double[]> PowerCurve(BaseCar b) { return Physics.TorqueCurve(Clean(Menu).Read(EngineFile(b.Engine))).Select(x => new double[] { Math.Round(x[0].V), Math.Round(x[0].V * x[1].V / 7120.9, 1) }).ToList(); }

    /// <summary>Other cars that use the same engine or chassis.</summary>
    public List<string> SharesWith(BaseCar b) { return Cars().Where(x => x != b && (Same(x.Engine, b.Engine) || Same(x.Chassis, b.Chassis))).Select(x => x.Name).Distinct().ToList(); }
    /// <summary>Tire names the game knows (Tyres list in PHYSICSBOOTFLOW.bff) and no car uses, not even the 281 outside the car list. A new name crashes the game.</summary>
    static readonly string[] KnownFreeNames = { "vintage", "GT4_305-660F_305-660R_SC", "GT4_305-660F_305-680R_SC" };
    static string TireFile(string n) { return @"vehicles\physics\tyres\" + n + ".hdtbin"; }
    /// <summary>The free names that are still free in this version of the game.</summary>
    public List<string> AvailableNames() { List<BaseCar> l = Cars(); Package per = Clean(Persist); return tires == null ? new List<string>() : KnownFreeNames.Where(n => per.Has(TireFile(n)) && !l.Any(x => Same(x.Tire, n)) && !tires.Models.Any(m => m.Tags.Contains(n))).ToList(); }
    /// <summary>Does the dry compound already belong to this car only?</summary>
    bool HasOwnCompound(BaseCar b) { return OwnCompounds(b, false).Count == tires.Compounds(b.Tire, false).Count; }
    /// <summary>The car shares even its tire name: to change only this car, it has to borrow a free name.</summary>
    public bool NeedsName(BaseCar b) { return Cars().Any(x => x != b && Same(x.Tire, b.Tire)); }
    /// <summary>Compounds of the car, dry or wet, that no other car uses.</summary>
    List<int> OwnCompounds(BaseCar b, bool wet) { HashSet<string> others = new HashSet<string>(Cars().Where(x => x != b).Select(x => x.Tire), StringComparer.OrdinalIgnoreCase); return tires.Compounds(b.Tire, wet).Where(c => !others.Any(o => tires.Uses(c, o))).ToList(); }
    public bool CanChangeTire(BaseCar b) { Cars(); if (tires == null) return false; List<int> c = tires.Compounds(b.Tire, false); return c.Count > 0 && c.Concat(tires.Compounds(b.Tire, true)).All(x => tires.Known(x)); }
    /// <summary>Does the change also apply to all the wet tires of the car?</summary>
    public bool ChangesWet(BaseCar b) { Cars(); return tires != null && (!HasOwnCompound(b) || OwnCompounds(b, true).Count == tires.Compounds(b.Tire, true).Count); }
    static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

    string PictureFile(BaseCar b, int n) { return @"gui\vehicleimages\vehicleimages_" + b.FileName + @"\" + b.FileName + "_livery_" + n.ToString("00") + ".dds"; }
    byte[] RawPicture(BaseCar b) { Package p = Clean(Pictures); foreach (int n in new int[] { 51, 50, 1 }) { byte[] d = p.Read(PictureFile(b, n)); if (d != null) return d; } return null; }

    public byte[] PicturePng(BaseCar b, int halvings)
    {
        byte[] d = RawPicture(b); if (d == null) return null; int h = BitConverter.ToInt32(d, 12), w = BitConverter.ToInt32(d, 16), o = 128;
        if (Encoding.ASCII.GetString(d, 84, 4) != "DXT5") return null;
        for (int i = 0; i < halvings; i++) { o += ((w + 3) / 4) * ((h + 3) / 4) * 16; w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); }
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

    // ------------------------------------------------------------------ physics of a project
    public static string PlainText(string s)
    {
        StringBuilder r = new StringBuilder(); foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) r.Append(c);
        return Regex.Replace(Regex.Replace(r.ToString(), @"[^A-Za-z0-9 .+\-]", " "), @"\s+", " ").Trim();
    }

    public void Validate(Project p)
    {
        p.name = PlainText(p.name); if (p.name.Length < 2 || p.name.Length > 40) throw new UserError("Use a name with 2 to 40 letters.");
        p.carClass = Regex.Replace(PlainText(p.carClass), @"[^A-Za-z0-9_\-]", ""); if (p.mode != "copy" && p.mode != "original") throw new UserError("Choose between creating a copy and changing the original.");
        BaseCar b = Car(p.baseCar);
        if (p.grip == 0) p.grip = 100; // old configurations had no tire grip
        if (p.brake == 0) p.brake = 100; // or brake force
        if (p.downforce == 0) p.downforce = b.Downforce; // or downforce
        if (p.downforce != b.Downforce && !(p.downforce > b.Downforce && p.downforce <= b.MaxDownforce)) throw new UserError(b.MaxDownforce == 0 ? "Downforce can't be changed on this car." : "Downforce must be between " + b.Downforce + " and " + b.MaxDownforce + " kg on this car.");
        if (ChangesBrake(p) && b.MaxBrake == 0) throw new UserError("Brake force can't be changed on this car.");
        if (ChangesBrake(p) && p.brake > b.MaxBrake) throw new UserError("Brake force can go up to " + b.MaxBrake + "% on this car.");
        if (ChangesTire(p) && p.mode == "copy") throw new UserError("Tire grip can only be changed with Change the original, because the game doesn't accept new tires.");
        if (ChangesTire(p) && !CanChangeTire(b)) throw new UserError("Tire grip can't be changed on this car.");
        if (!(p.grip >= 20 && p.grip <= 400) || !(p.brake >= 20 && p.brake <= 500) || !(p.power >= 10 && p.power <= 1000) || !(p.kg >= 50 && p.kg <= 12000) || !(p.cg >= 5 && p.cg <= 200) || !(p.rear >= 20 && p.rear <= 80) || !(p.drag >= 5 && p.drag <= 400)) throw new UserError("One of the values is out of range.");
    }

    void BuildPhysics(Project p, BaseCar b, int bits, out byte[] engine, out byte[] chassis)
    {
        Package menu = Clean(Menu); engine = menu.Read(EngineFile(b.Engine)); chassis = menu.Read(ChassisFile(b.Chassis));
        if (Math.Abs(p.power - 100) > 0.01) Physics.ScaleTorque(engine, p.power / 100, bits);
        if (Math.Round(b.Kg) != Math.Round(p.kg)) Physics.Change(chassis, Physics.MassCode, p.kg, "weight");
        if (Math.Round(b.Cg * 100) != Math.Round(p.cg)) Physics.Change(chassis, Physics.CgHeightCode, p.cg / 100, "center of gravity height");
        if (Math.Round(b.Rear * 100) != Math.Round(p.rear)) Physics.Change(chassis, Physics.RearWeightCode, p.rear / 100, "rear weight");
        if (Math.Round(b.Drag * 100) != Math.Round(p.drag)) Physics.Change(chassis, Physics.DragCode, p.drag / 100, "air drag");
        if (ChangesBrake(p)) Physics.ScaleBrakes(chassis, p.brake / 100);
        if (p.downforce > b.Downforce) chassis = Physics.AddDownforce(chassis, p.downforce - b.Downforce, p.rear / 100 + .03); // a little further back than the weight, so the rear stays planted
    }

    static bool ChangesBrake(Project p) { return p.brake != 0 && Math.Abs(p.brake - 100) > 0.01; }
    static bool ChangesTire(Project p) { return p.grip != 0 && Math.Abs(p.grip - 100) > 0.01; } // 0 = old configuration, without tire grip
    /// <summary>Changes the grip of this car only, in tire.bin. If the compound already belongs to this car, it changes in place. If it is shared, the car gets its own compounds; if even the tire name is shared, the car takes one of the free names.
    /// Tried on 2026-12-24: a tire with a new name crashes the game (it is not in the game's lists), and DRYLATLONG and DRYSLIDE in the .hdtbin don't change the player's car.</summary>
    void PutTire(Dictionary<string, byte[]> t, Project p, BaseCar b, Queue<string> freeNames)
    {
        Package per = Clean(Persist); byte[] tb; if (!t.TryGetValue(Tires.TireBin, out tb)) tb = per.Read(Tires.TireBin); double k = p.grip / 100;
        if (HasOwnCompound(b)) { t[Tires.TireBin] = Tires.Change(tb, OwnCompounds(b, false).Concat(OwnCompounds(b, true)), k); return; }
        if (!NeedsName(b)) { t[Tires.TireBin] = Tires.MakeOwn(tb, b.Tire, b.Tire, k); return; }
        string name = freeNames.Dequeue(), rv = @"vehicles\physics\vehicles\" + b.PhysicsName + ".vdfm"; CarIndex ix = new CarIndex(per.Read(rv)); ix.Point(CarIndex.Tire, name);
        t[Tires.TireBin] = Tires.MakeOwn(tb, b.Tire, name, k); t[TireFile(name)] = per.Read(TireFile(b.Tire)); t[rv] = ix.Build(PathHash.Of(rv));
    }
    /// <summary>Before touching the game: is there a free name for every car that needs one?</summary>
    /// <summary>Different cars may have configurations with the same name, so messages also say which car.</summary>
    public string Label(Project p) { try { return p.name + " (" + Car(p.baseCar).Name.Trim() + ")"; } catch (UserError) { return p.name; } }
    void CheckNames(List<Project> l, Project p)
    {
        List<Project> e = l.Where(x => ChangesTire(x) && NeedsName(Car(x.baseCar))).ToList(); int n = AvailableNames().Count; if (e.Count <= n) return; if (n == 0) throw new UserError("Tire grip can't be changed on this car in this version of the game.");
        throw new UserError("Only " + n + (n == 1 ? " car that shares its tire" : " cars that share their tire") + " can have the grip changed at the same time. Deactivate one of these first: " + string.Join(", ", e.Where(x => x.id != p.id).Select(x => Label(x)).ToArray()) + ".");
    }

    // ------------------------------------------------------------------ way 1: new car, copied from the original
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateHardLink(string updated, string existing, IntPtr z);
    static void Link(string updated, string existing) { Directory.CreateDirectory(Path.GetDirectoryName(updated)); if (!CreateHardLink(updated, existing, IntPtr.Zero)) File.Copy(existing, updated, false); }

    string ManifestFile(string id) { return FullPath(@"UserData\Mods\" + id + @"\" + SavedFormat.InstalledList); }
    public bool CopyInstalled(string id) { return File.Exists(ManifestFile(id)); }

    static string SetField(string crd, string name, string value)
    {
        Regex r = new Regex("(<prop\\s+name=\"" + Regex.Escape(name) + "\"\\s+data=\")[^\"]*"); if (!r.IsMatch(crd)) throw new UserError("This car's data doesn't have the field " + name + "."); return r.Replace(crd, delegate(Match m) { return m.Groups[1].Value + value; }, 1);
    }

    string Drivetrain(BaseCar b, string id)
    {
        string[] l = Clean(Persist).ReadText(@"vehicles\physics\driveline\driveline.rg").Split('\n');
        foreach (string name in new string[] { b.Chassis, b.InternalName, b.PhysicsName, b.FileName }) // the game looks it up by chassis name
            for (int i = 0; i + 1 < l.Length; i++)
            {
                if (!Regex.IsMatch(l[i], @"^\s*RECORD\s+\S+\s+l_driveline")) continue; Match m = Regex.Match(l[i + 1], "^\\s*name\\s+\"([^\"]+)\""); if (!m.Success || !Same(m.Groups[1].Value, name)) continue;
                StringBuilder s = new StringBuilder("RECORD " + SavedFormat.DrivelinePrefix + id.ToUpperInvariant() + " l_driveline\r\n\tname \"" + id.ToUpperInvariant() + "\"\r\n");
                for (int k = i + 2; k < l.Length && Regex.IsMatch(l[k], @"^\s*(contents|dl:)"); k++) s.Append("\t" + l[k].Trim() + "\r\n"); return s.ToString();
            }
        throw new UserError("Couldn't find this car's drivetrain. Use another base car.");
    }

    static void StampHash(byte[] d, string rel) { Buffer.BlockCopy(BitConverter.GetBytes(PathHash.Of(rel)), 0, d, 8, 8); }

    /// <summary>Builds the files that belong to the new car. The 3D packages are links to the ones already in the game.</summary>
    public void BuildCopy(Project p, Dictionary<string, byte[]> files, Dictionary<string, string> links)
    {
        BaseCar b = Car(p.baseCar); string id = p.id, folder = @"vehicles\" + b.Folder.ToLowerInvariant() + @"\", physics = @"vehicles\physics\", lower = id.ToLowerInvariant(); Package boot = Clean(Boot), per = Clean(Persist), liveries = Clean(Liveries), car = Clean(@"Pakfiles\Vehicles\" + b.FileName + ".bff");
        string crd = boot.ReadText(@"vehicles\" + b.Folder + @"\" + b.FileName + ".crd");
        foreach (string[] t in new string[][] { new[] { "Name", id }, new[] { "Vehicle Name", p.name }, new[] { "ShortVehicleName", p.name }, new[] { "VehicleModel", p.name }, new[] { "Vehicle Physics Model", id }, new[] { "Vehicle Properties", id }, new[] { "XLASTID", p.number.ToString() } }) crd = SetField(crd, t[0], t[1]);
        if (!string.IsNullOrEmpty(p.carClass)) crd = SetField(crd, "Vehicle Class", p.carClass);
        crd = Regex.Replace(crd, "[ \\t]*<prop\\s+name=\"Vehicle Variant[^\"]*\"\\s+data=[^>]*/>[ \\t]*\\r?\\n", ""); // oval versions would point to the original car
        files[folder + lower + ".crd"] = L1.GetBytes(crd);
        List<int> nums = new List<int>();
        foreach (string s in new string[] { "", "_hr" })
        {
            string rcf = @"vehicles\" + b.Folder + @"\" + b.Properties + s + ".rcf", t = liveries.ReadText(rcf) ?? car.ReadText(rcf); if (t == null) { if (s == "") throw new UserError("Couldn't find this car's liveries. Use another base car."); continue; }
            t = Regex.Replace(t, "(<NAME\\s+LIVERY\\s*=\\s*\"(\\d+)\"\\s+NAME\\s*=\\s*\")([^\"]*)", delegate(Match m) { int n = int.Parse(m.Groups[2].Value); if (s == "") nums.Add(n); int c = m.Groups[3].Value.LastIndexOf('#'); return m.Groups[1].Value + p.name + " " + (c >= 0 ? m.Groups[3].Value.Substring(c) : "#" + n); });
            t = Regex.Replace(t, "(<USEROVERRIDESFILE\\s+VALUE\\s*=\\s*\")[^\"]*", delegate(Match m) { return m.Groups[1].Value + @"Vehicles\Textures\CustomLiveries\Overrides\" + lower + @"\" + lower + ".xml"; });
            files[folder + lower + s + ".rcf"] = L1.GetBytes(t);
        }
        byte[] cs = car.Read(@"vehicles\" + b.Folder + @"\" + b.FileName + ".csdbin"); if (cs != null) { string r = folder + lower + ".csdbin"; StampHash(cs, r); files[r] = cs; }
        byte[] engine, chassis; BuildPhysics(p, b, 23, out engine, out chassis); files[physics + @"engines\" + lower + ".edfbin"] = engine; files[physics + @"chassis\" + lower + ".cdfbin"] = chassis;
        CarIndex ix = new CarIndex(per.Read(physics + @"vehicles\" + b.PhysicsName + ".vdfm")); ix.Point(CarIndex.Engine, id); ix.Point(CarIndex.Chassis, id);
        string rv = physics + @"vehicles\" + lower + ".vdfm"; files[rv] = ix.Build(PathHash.Of(rv));
        byte[] fi = per.Read(physics + @"statistics\" + b.PhysicsName + ".mrdf"); if (fi != null && fi.Length >= 0x4C) { string r = physics + @"statistics\" + lower + ".mrdf"; StampHash(fi, r); Buffer.BlockCopy(BitConverter.GetBytes((float)p.kg), 0, fi, 0x3C, 4); Buffer.BlockCopy(BitConverter.GetBytes((float)(BitConverter.ToSingle(fi, 0x48) * p.power / 100)), 0, fi, 0x48, 4); files[r] = fi; }
        byte[] picture = RawPicture(b); if (picture == null || nums.Count == 0) throw new UserError("Couldn't find this car's picture. Use another base car.");
        string dir = @"GUI\vehicleimages\vehicleimages_" + lower + @"\" + lower + "_livery_", first = dir + nums[0].ToString("00") + ".dds"; files[first] = picture; foreach (int n in nums.Distinct().Skip(1)) links[dir + n.ToString("00") + ".dds"] = first;
        foreach (string s in new string[] { "", "_Cockpit", "_Livery" }) { string r = @"Pakfiles\Vehicles\" + b.FileName + s + ".bff"; if (File.Exists(FullPath(r)) || s == "") links[@"Pakfiles\Vehicles\" + id + s + ".bff"] = "*" + r; }
        string mod = @"UserData\Mods\" + id + @"\"; files[mod + "vehiclelist.lst"] = L1.GetBytes(folder + lower + ".crd\r\n"); files[mod + "driveline.rg"] = L1.GetBytes(Drivetrain(b, id));
        files[mod + id + ".xml"] = L1.GetBytes("<?xml version=\"1.0\"?>\r\n<Reflection>\r\n    <class name=\"BRTTIRefCount\" base=\"root class\" />\r\n    <class name=\"BPersistent\" base=\"BRTTIRefCount\">\r\n        <prop name=\"Name\" type=\"String\" />\r\n    </class>\r\n    <class name=\"ModDetails\" base=\"BPersistent\">\r\n        <prop name=\"DisplayName\" type=\"String\" />\r\n    </class>\r\n    <data class=\"ModDetails\" id=\"0x" + ((uint)PathHash.Of(id)).ToString("X8") + "\">\r\n        <prop name=\"Name\" data=\"" + id + "\" />\r\n        <prop name=\"DisplayName\" data=\"" + p.name + "\" />\r\n    </data>\r\n</Reflection>\r\n");
    }

    void InstallCopy(Project p)
    {
        if (CopyInstalled(p.id)) RemoveCopy(p.id);
        Dictionary<string, byte[]> a = new Dictionary<string, byte[]>(); Dictionary<string, string> l = new Dictionary<string, string>(); BuildCopy(p, a, l);
        List<string> rels = a.Keys.Concat(l.Keys).ToList(); string taken = rels.FirstOrDefault(r => File.Exists(FullPath(r))); if (taken != null) throw new UserError("The game already has a file with this name: " + taken + ". Give the car another name.");
        Directory.CreateDirectory(Path.GetDirectoryName(ManifestFile(p.id))); File.WriteAllLines(ManifestFile(p.id), rels.ToArray(), new UTF8Encoding(false));
        try
        {
            foreach (KeyValuePair<string, byte[]> k in a) { string d = FullPath(k.Key); Directory.CreateDirectory(Path.GetDirectoryName(d)); File.WriteAllBytes(d, k.Value); }
            foreach (KeyValuePair<string, string> k in l) Link(FullPath(k.Key), k.Value[0] == '*' ? CleanPath(k.Value.Substring(1)) : FullPath(k.Value));
        }
        catch { RemoveCopy(p.id); throw; }
    }

    static readonly string[] FixedFolders = { "vehicles", @"vehicles\textures", "userdata", @"userdata\mods", "gui", @"gui\vehicleimages", "pakfiles", @"pakfiles\vehicles" };
    void RemoveCopy(string id)
    {
        string m = ManifestFile(id); if (!File.Exists(m)) return; HashSet<string> dirs = DeleteFiles(File.ReadAllLines(m)); File.Delete(m); DeleteEmpty(dirs);
    }
    /// <summary>Deletes files created by Car Workshop and returns the folders they were in.</summary>
    HashSet<string> DeleteFiles(IEnumerable<string> rels)
    {
        string root = Path.GetFullPath(Root).TrimEnd('\\') + "\\"; HashSet<string> dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string r in rels)
        {
            if (r.Trim().Length == 0) continue; string c = Path.GetFullPath(FullPath(r)); if (!c.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
            if (File.Exists(c)) File.Delete(c); for (string d = Path.GetDirectoryName(r); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) dirs.Add(d);
        }
        return dirs;
    }
    void DeleteEmpty(HashSet<string> dirs)
    {
        foreach (string d in dirs.OrderByDescending(x => x.Length)) if (!FixedFolders.Contains(d.ToLowerInvariant()) && Directory.Exists(FullPath(d)) && !Directory.EnumerateFileSystemEntries(FullPath(d)).Any()) Directory.Delete(FullPath(d));
    }

    /// <summary>Mods installed outside Car Workshop that left the same kind of file list.</summary>
    public List<string> OtherCopies(IEnumerable<string> mine)
    {
        string d = FullPath(@"UserData\Mods"); if (!Directory.Exists(d)) return new List<string>(); HashSet<string> m = new HashSet<string>(mine, StringComparer.OrdinalIgnoreCase);
        return Directory.GetDirectories(d).Select(x => Path.GetFileName(x)).Where(x => CopyInstalled(x) && !m.Contains(x)).ToList();
    }

    // ------------------------------------------------------------------ way 2: the original car itself
    string OriginalsFolder { get { return FullPath(@"UserData\" + SavedFormat.Folder); } }
    string StateFile { get { return Path.Combine(OriginalsFolder, SavedFormat.StateFile); } }
    string Backup(string rel) { return Path.Combine(OriginalsFolder, rel.Replace('\\', '_') + ".original"); }
    static string Hash(string p) { using (MD5 m = MD5.Create()) using (FileStream f = Package.OpenRead(p)) return BitConverter.ToString(m.ComputeHash(f)).Replace("-", ""); }

    OriginalsState cachedState; DateTime cachedTime;
    public OriginalsState Originals()
    {
        if (!File.Exists(StateFile)) { cachedState = null; return new OriginalsState(); }
        DateTime t = File.GetLastWriteTimeUtc(StateFile); if (cachedState == null || t != cachedTime) { cachedState = SavedFormat.Serializer().Deserialize<OriginalsState>(File.ReadAllText(StateFile)); cachedTime = t; } return cachedState;
    }
    /// <summary>Path of the unchanged package: the backup, if Car Workshop changed the one in the game, or the one that mods moved.</summary>
    string CleanPath(string rel)
    {
        if (Originals().changed.Any(x => Same(x.rel, rel)) && File.Exists(Backup(rel))) return Backup(rel);
        if (Same(rel, Persist) && !File.Exists(FullPath(rel)) && File.Exists(Moved(rel))) return Moved(rel);
        if (Same(rel, Boot) && File.Exists(Moved(rel)) && !HasCarList(FullPath(rel))) return Moved(rel); return FullPath(rel);
    }

    /// <summary>Puts the backed up packages back. If Steam already replaced a package with a new one, the new one stays.</summary>
    void RestoreOriginals()
    {
        OriginalsState e = Originals();
        foreach (ChangedFile a in e.changed)
        {
            string j = FullPath(a.rel), g = Backup(a.rel); if (!File.Exists(g)) continue;
            if (!File.Exists(j)) File.Move(g, j); else if (Hash(j) == a.hash) { File.Delete(j); File.Move(g, j); } else File.Delete(g);
        }
        DeleteEmpty(DeleteFiles(e.loose)); if (File.Exists(StateFile)) File.Delete(StateFile); cachedState = null; if (Directory.Exists(OriginalsFolder) && !Directory.EnumerateFileSystemEntries(OriginalsFolder).Any()) Directory.Delete(OriginalsFolder);
    }

    void ApplyOriginals(List<Project> active)
    {
        RestoreOriginals(); if (active.Count == 0) return;
        Dictionary<string, Dictionary<string, byte[]>> t = new Dictionary<string, Dictionary<string, byte[]>>(StringComparer.OrdinalIgnoreCase); t[Menu] = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase); Dictionary<string, string> owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); Queue<string> freeNames = new Queue<string>(AvailableNames());
        foreach (Project p in active)
        {
            BaseCar b = Car(p.baseCar); byte[] mo = null, ch = null; string pk = @"Pakfiles\Vehicles\" + b.FileName + ".bff"; Package pm = OpenPackage(FullPath(Menu)), pc = OpenPackage(FullPath(pk)); string am = EngineFile(b.Engine);
            foreach (int bits in new int[] { 23, 14, 12, 10 }) { BuildPhysics(p, b, bits, out mo, out ch); if (pm.Fits(am, mo) && (!pc.Has(am) || pc.Fits(am, mo))) break; if (bits == 10) BuildPhysics(p, b, 23, out mo, out ch); }
             t[pk] = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, byte[]> k in new Dictionary<string, byte[]> { { EngineFile(b.Engine), mo }, { ChassisFile(b.Chassis), ch } })
            {
                string o; if (owner.TryGetValue(k.Key, out o)) throw new UserError(Label(p) + " and " + o + " use the same game part. Deactivate one of them or use a copy."); owner[k.Key] = Label(p); t[Menu][k.Key] = k.Value; if (OpenPackage(FullPath(pk)).Has(k.Key)) t[pk][k.Key] = k.Value;
            }
            if (ChangesTire(p)) { if (!t.ContainsKey(Persist)) t[Persist] = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase); PutTire(t[Persist], p, b, freeNames); }
        }
        Directory.CreateDirectory(OriginalsFolder); OriginalsState e = new OriginalsState(); e.projects = active; e.version = OriginalsState.Current;
        try
        {
            foreach (KeyValuePair<string, Dictionary<string, byte[]>> k in t) { string updated = Backup(k.Key) + ".new"; new Package(FullPath(k.Key)).WriteCopy(updated, k.Value); ChangedFile a = new ChangedFile(); a.rel = k.Key; a.hash = Hash(updated); e.changed.Add(a); }
            File.WriteAllText(StateFile, SavedFormat.Serializer().Serialize(e)); cachedState = null;
            foreach (ChangedFile a in e.changed) { File.Move(FullPath(a.rel), Backup(a.rel)); File.Move(Backup(a.rel) + ".new", FullPath(a.rel)); }
        }
        catch { RestoreOriginals(); foreach (string r in t.Keys) if (File.Exists(Backup(r) + ".new")) File.Delete(Backup(r) + ".new"); throw; }
    }
    /// <summary>On start: puts the originals back if Steam replaced a changed package, if the last change stopped halfway or if it was made by a version that wrote something else.</summary>
    public void Sync()
    {
        lock (gate)
        {
            RequireGameFiles(); OriginalsState e = Originals(); bool intact = e.changed.All(a => File.Exists(FullPath(a.rel)) && File.Exists(Backup(a.rel)) && Hash(FullPath(a.rel)) == a.hash) && e.loose.Count == 0 && (e.changed.Count == 0 || e.version == OriginalsState.Current); if (!intact) { RequireClosed(); RestoreOriginals(); }
            if (Directory.Exists(OriginalsFolder) && (IgnoreRunningGame || !IsRunning())) foreach (string f in Directory.GetFiles(OriginalsFolder, "*.new")) File.Delete(f);
        }
    }
    public bool OriginalActive(string id) { return Originals().projects.Any(x => x.id == id); }

    // ------------------------------------------------------------------ what the screen uses
    public bool InGame(Project p) { return p.mode == "copy" ? CopyInstalled(p.id) : OriginalActive(p.id); }
    public void Install(Project p)
    {
        lock (gate) { RequireClosed(); Validate(p); if (ChangesTire(p) && ModsActive) throw new UserError("Tire grip can't be changed while track mods or older car mods are installed. Uninstall them, or set Tire grip to 100%."); if (p.mode == "copy") { InstallCopy(p); return; } List<Project> l = Originals().projects.Where(x => x.id != p.id && !Same(x.baseCar, p.baseCar)).ToList(); /* only one configuration at a time changes the same original */ List<Project> before = Originals().projects.ToList(); l.Add(p); CheckNames(l, p); try { ApplyOriginals(l); } catch { ApplyOriginals(before); throw; } }
    }
    public void Uninstall(string id) { lock (gate) { RequireClosed(); RemoveCopy(id); if (OriginalActive(id)) ApplyOriginals(Originals().projects.Where(x => x.id != id).ToList()); } }
    public void UninstallAll(IEnumerable<string> ids) { lock (gate) { RequireClosed(); foreach (string i in ids) RemoveCopy(i); RestoreOriginals(); } }
}

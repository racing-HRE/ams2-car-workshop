// How the configurations and the state of the game are saved on disk.
// The first versions used Portuguese names. They stay the same in the files, so that configurations, backups of the
// original game files and cars already sent to friends keep working in every version. The rest of the code uses English names.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Web.Script.Serialization;

static class SavedFormat
{
    /// <summary>Folder name, both in %LOCALAPPDATA% and in the UserData folder of the game.</summary>
    public const string Folder = "OficinaAMS2";
    /// <summary>The user's configurations.</summary>
    public const string ConfigurationsFile = "carros.json";
    /// <summary>Which original files of the game are changed right now.</summary>
    public const string StateFile = "estado.json";
    /// <summary>List of the files of a copied car, in its mod folder.</summary>
    public const string InstalledList = "instalado.txt";
    /// <summary>Goes into the game files of a copied car, which must be the same for everyone in the lobby.</summary>
    public const string DrivelinePrefix = "OFICINA_";

    public static JavaScriptSerializer Serializer()
    {
        JavaScriptSerializer s = new JavaScriptSerializer(); s.RegisterConverters(new JavaScriptConverter[] { new Converter() }); return s;
    }

    /// <summary>For each class: field in the code, name in the file. The order is the order in the file.</summary>
    static readonly Dictionary<Type, string[,]> Names = new Dictionary<Type, string[,]>
    {
        { typeof(Project), new string[,] { { "id", "id" }, { "name", "nome" }, { "baseCar", "baseArq" }, { "mode", "modo" }, { "carClass", "categoria" }, { "number", "numero" }, { "power", "pot" }, { "kg", "kg" }, { "cg", "cg" }, { "rear", "tras" }, { "drag", "ar" }, { "grip", "ader" }, { "brake", "freio" }, { "downforce", "down" } } },
        { typeof(ChangedFile), new string[,] { { "rel", "rel" }, { "hash", "hash" } } },
        { typeof(OriginalsState), new string[,] { { "version", "versao" }, { "changed", "alterados" }, { "projects", "projetos" }, { "loose", "soltos" } } }
    };
    const string Copy = "copy", SavedCopy = "copia"; // the only value that was also in Portuguese

    class Converter : JavaScriptConverter
    {
        public override IEnumerable<Type> SupportedTypes { get { return Names.Keys; } }
        public override IDictionary<string, object> Serialize(object o, JavaScriptSerializer s)
        {
            Dictionary<string, object> d = new Dictionary<string, object>(); string[,] n = Names[o.GetType()];
            for (int i = 0; i < n.GetLength(0); i++) { object v = o.GetType().GetField(n[i, 0]).GetValue(o); d[n[i, 1]] = n[i, 0] == "mode" && Equals(v, Copy) ? SavedCopy : v; }
            return d;
        }
        public override object Deserialize(IDictionary<string, object> d, Type t, JavaScriptSerializer s)
        {
            object o = Activator.CreateInstance(t), v; string[,] n = Names[t];
            for (int i = 0; i < n.GetLength(0); i++)
            {
                if (!d.TryGetValue(n[i, 1], out v) || v == null) continue; FieldInfo f = t.GetField(n[i, 0]);
                f.SetValue(o, n[i, 0] == "mode" && Equals(v, SavedCopy) ? Copy : s.ConvertToType(v, f.FieldType));
            }
            return o;
        }
    }
}

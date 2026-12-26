using System.Linq;
using Frosty.Core.Mod;
using FrostySdk.IO;
using System;
using System.IO;
using System.Reflection;
using Frosty.Core;
using FrostySdk;
using FrostySdk.Managers;
using FrostySdk.Interfaces;

public class ExportHost : ILogger
{
    public void Log(string s, params object[] a)
    {
        if (!s.Contains("progress"))
            Console.WriteLine(s, a);
    }

    public void LogWarning(string s, params object[] a)
    {
        Log(s, a);
    }

    public void LogError(string s, params object[] a)
    {
        Log(s, a);
    }

    [STAThread]
    static int Main(string[] args)
    {
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string n = new AssemblyName(e.Name).Name;
            string p = n == "EbxClasses" ? "Profiles/BF1SDK.dll" : "ThirdParty/" + n + ".dll";
            return File.Exists(p) ? Assembly.LoadFrom(p) : (App.PluginManager == null ? null : App.PluginManager.GetPluginAssembly(n));
        };
        try
        {
            Run(args);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    static void Run(string[] a)
    {
        var l = new ExportHost();
        App.Logger = l;
        TypeLibrary.Initialize(false);
        App.PluginManager = new PluginManager(l, PluginManagerType.ModManager);
        ProfilesLibrary.Initialize(App.PluginManager.Profiles);
        ProfilesLibrary.Initialize("bf1");
        App.FileSystem = new FileSystem(a[0]);
        foreach (var src in ProfilesLibrary.Sources)
            App.FileSystem.AddSource(src.Path, src.SubDirs);
        App.FileSystem.Initialize(null);
        App.ResourceManager = new ResourceManager(App.FileSystem);
        App.ResourceManager.Initialize();
        App.AssetManager = new AssetManager(App.FileSystem, App.ResourceManager);
        TypeLibrary.Initialize();
        Config.Load(Path.Combine(Environment.CurrentDirectory, "export-config.json"));

        App.AssetManager.Initialize(true, null);
        const int Capacity = 24;
        const string Folder = "Gameplay/Weapons/VehicleKits/FrommerStopAuto/";
        string[] names = { Folder + "FrommerStopAuto", Folder + "U_FrommerStopAuto" };
        if (Capacity < 1 || Capacity > 60 || App.FileSystem.Head != 1386013 || File.Exists(a[1]))
            throw new InvalidDataException("Capacity, game head or output path");
        foreach (string name in names)
        {
            var asset = App.AssetManager.GetEbx(App.AssetManager.GetEbxEntry(name));
            CheckOrChange(asset, name == names[0], true, Capacity);
            App.AssetManager.ModifyEbx(name, asset);
        }
        new FrostyProject().WriteToMod(a[1], new ModSettings {
            Title = "Workshop - Frommer Stop Auto " + Capacity,
            Version = "1.0", Author = "Workshop example", Category = "Gameplay"
        }, false, System.Threading.CancellationToken.None);
        var result = new FrostyMod(a[1]);
        if (!result.NewFormat || result.GameVersion != 1386013 ||
            result.Resources.Count(x => x.Type != ModResourceType.Embedded) != 2)
            throw new InvalidDataException("Unexpected resource list");
        foreach (string name in names)
        {
            var row = result.Resources.Single(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            using (var cas = new CasReader(new MemoryStream(result.GetResourceData(row))))
            using (var reader = EbxReader.CreateReader(new MemoryStream(cas.Read()), App.FileSystem))
                CheckOrChange(reader.ReadAsset<EbxAsset>(), name == names[0], false, Capacity);
        }
        Console.WriteLine("Verified both magazine fields: " + Capacity);
    }

    static void CheckOrChange(EbxAsset asset, bool weapon, bool write, int capacity)
    {
        string type = weapon ? "FiringFunctionData" : "SoldierWeaponUnlockAsset";
        dynamic obj = asset.Objects.Single(x => x.GetType().Name == type);
        int current = weapon ? (int)obj.Ammo.MagazineCapacity : (int)obj.WeaponData.MagCapacity;
        if (current != (write ? 16 : capacity)) throw new InvalidDataException(type);
        if (!write) return;
        if (weapon) obj.Ammo.MagazineCapacity = capacity;
        else obj.WeaponData.MagCapacity = capacity;
    }
}

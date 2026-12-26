using System;
using System.IO;
using System.Collections.Generic;
using Frosty.Core.Mod;
using FrostySdk.Ebx;
using FrostySdk.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Collections;
using Frosty.Core.IO;
using Frosty.Core;
using Frosty.ModSupport;
using FrostySdk;
using FrostySdk.Interfaces;
using FrostySdk.Managers;

sealed class BuildInfiltrator : ILogger
{
    private static readonly string GamePath = Environment.GetEnvironmentVariable("BF1_WORKSHOP_GAME");
    public void Log(string message, params object[] args)
    {
        string formatted = args.Length == 0 ? message : string.Format(message, args);
        if (!formatted.StartsWith("progress:", StringComparison.Ordinal))
            Console.WriteLine(formatted);
    }

    public void LogWarning(string message, params object[] args)
    {
        Log(message, args);
    }

    public void LogError(string message, params object[] args)
    {
        Log(message, args);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Need(args.Length == 3, "Usage: command input output");
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            AppDomain.CurrentDomain.AssemblyResolve += (sender, request) =>
            {
                var name = new AssemblyName(request.Name).Name;
                foreach (var candidate in new[]
                {
                    name == "EbxClasses" ? "Profiles/BF1SDK.dll" : "ThirdParty/" + name + ".dll",
                    "Plugins/" + name + ".dll"
                }

                )
                    if (File.Exists(candidate))
                        return Assembly.LoadFrom(candidate);
                return null;
            };
            var ui = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            foreach (string name in new[]
            {
                "FrostyCore",
                "FrostyControls",
                "FrostyEditor"
            }

            )
                ui.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/" + name + ";component/Themes/Generic.xaml") });
            ui.MainWindow = new Window();
            var runner = new BuildInfiltrator();
            App.Logger = runner;
            TypeLibrary.Initialize(false);
            App.PluginManager = new PluginManager(runner, PluginManagerType.Editor);
            Config.Load(Path.Combine(Environment.CurrentDirectory, "export-config.json"));
            ProfilesLibrary.Initialize(App.PluginManager.Profiles);
            if (!ProfilesLibrary.Initialize("bf1"))
                throw new InvalidOperationException("Cannot initialize Frosty BF1 profile.");
            var fs = new FileSystem(GamePath);
            foreach (var source in ProfilesLibrary.Sources)
                fs.AddSource(source.Path, source.SubDirs);
            fs.Initialize(null);
            App.FileSystem = fs;
            App.ResourceManager = new ResourceManager(fs);
            App.ResourceManager.Initialize();
            App.AssetManager = new AssetManager(fs, App.ResourceManager);
            TypeLibrary.Initialize();
            App.PluginManager.Initialize();
            App.AssetManager.SetLogger(runner);
            App.AssetManager.Initialize(true, null);
            Need(App.FileSystem.Head == 1386013, "Unexpected game head.");
            switch (args[0])
            {
                case "export":
                    Export(args[1], args[2]);
                    break;
                case "verify":
                    VerifyExport(args[1], args[2]);
                    break;
                default:
                    throw new ArgumentException("Unknown command.");
            }

            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Need(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static bool IsAsset(BaseModResource resource)
    {
        return resource.Type == ModResourceType.Ebx || resource.Type == ModResourceType.Res || resource.Type == ModResourceType.Chunk;
    }

    private static string Key(BaseModResource resource)
    {
        return resource.Type + ":" + resource.Name.ToLowerInvariant();
    }

    private static FrostyMod Open(string file)
    {
        var mod = new FrostyMod(file);
        Need(mod.NewFormat && mod.GameVersion == App.FileSystem.Head, "Unexpected format or game head: " + file);
        Console.WriteLine("BF1 head {0}: {1} [{2} asset records]", mod.GameVersion, Path.GetFileName(file), mod.Resources.Count(IsAsset));
        return mod;
    }

    private static EbxAsset ReadEbx(FrostyMod mod, string name)
    {
        var row = mod.Resources.Single(r => r.Type == ModResourceType.Ebx && StringComparer.OrdinalIgnoreCase.Equals(r.Name, name));
        var data = mod.GetResourceData(row);
        Need(data != null, "Missing modified EBX data: " + name);
        using (var cas = new CasReader(new MemoryStream(data)))
        using (var reader = EbxReader.CreateReader(new MemoryStream(cas.Read()), App.FileSystem))
            return reader.ReadAsset<EbxAsset>();
    }

    private const string Kit = "Gameplay/Kits/AHURunner";
    private const string Flare = "Gameplay/Gadgets/Scout/FlareGun/FlareGun";
    private const string Periscope = "Gameplay/Gadgets/Scout/TrPeriscope/U_TrPeriscope_Elite";
    private static EbxAsset Original(string path)
    {
        var entry = App.AssetManager.GetEbxEntry(path);
        Need(entry != null, "Missing source: " + path);
        return App.AssetManager.GetEbx(entry);
    }

    private static string Describe(PointerRef value) => PathOf(value) + "/" + value.External.ClassGuid;
    private const string EliteInput = "BF1-Player-Elite-Menu.fbmod";
    private const string CombinedOutput = "BF1-Player-Elite-Menu-Infiltrator-01.fbmod";
    private const string VickersInput = "BF1-Deployable-Vickers.fbmod";
    private const string Stage = "BF1Bot-Infiltrator-01-Build";
    private const string FlareUnlock = "Gameplay/Gadgets/Scout/FlareGun/U_FlareGun_Elite";
    private const string Beacon = "Xpack3/Gameplay/Weapons/MartiniGrenadeLauncher/U_SpawnBeacon";
    private const string RunnerProjectile = "Gameplay/Gadgets/Scout/FlareGun/Runner_Flare_Unlit";
    private static string PathOf(PointerRef pointer)
    {
        Need(pointer.Type == PointerRefType.External, "Expected external reference.");
        var entry = App.AssetManager.GetEbxEntry(pointer.External.FileGuid);
        Need(entry != null, "Cannot resolve " + pointer.External.FileGuid);
        return entry.Name;
    }

    private static bool Same(string left, string right) => StringComparer.OrdinalIgnoreCase.Equals(left, right);
    private static string Selected(dynamic slot) => PathOf(slot.SelectableUnlocks[(int)slot.DefaultSelectionIndex]);
    private static dynamic Slot(EbxAsset asset, string marker)
    {
        return asset.Objects.Where(obj => obj.GetType().Name == "CustomizationUnlockParts").Single(obj =>
        {
            var choices = (IList)obj.GetType().GetProperty("SelectableUnlocks").GetValue(obj);
            return choices.Cast<PointerRef>().Any(pointer => pointer.Type == PointerRefType.External && Same(PathOf(pointer), "Gameplay/Weapons/Common/" + marker));
        });
    }

    private static readonly HashSet<string> RunnerKits = new HashSet<string>(new[] { "AHU", "UK", "GER", "USA", "OTM", "ITA", "FRA", "RUS", "BOL", "OTT", "UKG", "UKM" }.Select(faction => "Gameplay/Kits/" + faction + "Runner"), StringComparer.OrdinalIgnoreCase);
    private static void EditKit(EbxAsset kit)
    {
        dynamic first = Slot(kit, "NoGadget1");
        dynamic second = Slot(kit, "NoGadget2");
        Need(Same(Selected(first), FlareUnlock) && Same(Selected(second), Beacon), "Unexpected source kit slots.");
        var scope = Original(Periscope);
        Need(scope.FileGuid == Guid.Parse("6624c1c7-2b80-485e-bc61-2c2f5b10aded"), "Unexpected periscope unlock GUID.");
        dynamic elite = scope.RootObject;
        dynamic scout = Original("Gameplay/Gadgets/Scout/TrPeriscope/U_TrPeriscope").RootObject;
        Need(Describe((PointerRef)elite.NonStreamedBlueprint) == Describe((PointerRef)scout.NonStreamedBlueprint), "Unlocks resolve to different weapon blueprints.");
        var bundle = App.AssetManager.GetBundleId("win32/gameplay/weapons/bundling/weaponsbundlecommon");
        Need(bundle >= 0 && App.AssetManager.GetEbxEntry(scope.FileGuid).IsInBundle(bundle) && App.AssetManager.GetEbxEntry(((PointerRef)elite.NonStreamedBlueprint).External.FileGuid).IsInBundle(bundle), "Periscope is missing from the common weapon bundle.");
        second.SelectableUnlocks[(int)second.DefaultSelectionIndex] = new PointerRef(new EbxImportReference { FileGuid = scope.FileGuid, ClassGuid = scope.RootInstanceGuid });
        kit.AddDependency(scope.FileGuid);
    }

    private static Dictionary<string, dynamic> Branches(EbxAsset asset)
    {
        var result = new Dictionary<string, dynamic>(StringComparer.OrdinalIgnoreCase);
        foreach (dynamic firing in asset.Objects.Where(o => o.GetType().Name == "FiringFunctionData"))
            result.Add(PathOf((PointerRef)firing.Shot.ProjectileData), firing);
        Need(result.Count == 3 && result.ContainsKey(RunnerProjectile) && result.Keys.Any(k => k.EndsWith("/Flare_Projectile", StringComparison.OrdinalIgnoreCase)) && result.Keys.Any(k => k.IndexOf("flash", StringComparison.OrdinalIgnoreCase) >= 0), "Unexpected flare branches.");
        return result;
    }

    private static void EditFlare(EbxAsset asset)
    {
        dynamic ammo = Branches(asset)[RunnerProjectile].Ammo;
        Need((float)ammo.AutoReplenishDelay == 60f && (int)ammo.MagazineCapacity == 1 && (int)ammo.NumberOfMagazines == 1, "Unexpected Runner ammo values.");
        ammo.AutoReplenishDelay = 0f;
    }

    private static byte[] Encode(EbxAsset asset)
    {
        using (var writer = EbxBaseWriter.CreateWriter(new MemoryStream()))
        {
            writer.WriteAsset(asset);
            return writer.ToByteArray();
        }
    }

    private static EbxAsset Decode(byte[] bytes)
    {
        using (var cas = new CasReader(new MemoryStream(bytes)))
        using (var reader = EbxReader.CreateReader(new MemoryStream(cas.Read()), App.FileSystem))
            return reader.ReadAsset<EbxAsset>();
    }

    private static void VerifyKit(string path, EbxAsset kit, FrostyMod sourceElite)
    {
        var expected = ReadEbx(sourceElite, path);
        EditKit(expected);
        Need(Encode(kit).SequenceEqual(Encode(expected)), "Kit has differences outside the second slot: " + path);
        dynamic root = kit.RootObject;
        Console.WriteLine("{0} [{1}]: category={2}; authority={3}; first={4}; second={5}", path, kit.FileGuid, root.Category, root.AllowedAsClientAuthorative, Selected(Slot(kit, "NoGadget1")), Selected(Slot(kit, "NoGadget2")));
    }

    private static void VerifyFlare(EbxAsset flare)
    {
        var expected = Original(Flare);
        EditFlare(expected);
        Need(Encode(flare).SequenceEqual(Encode(expected)), "Flare blueprint has differences outside the Runner refill delay.");
        foreach (var branch in Branches(flare))
        {
            dynamic ammo = branch.Value.Ammo;
            Console.WriteLine("{0}: delay={1}; magazine={2}; spare={3}", branch.Key, ammo.AutoReplenishDelay, ammo.MagazineCapacity, ammo.NumberOfMagazines);
        }
    }

    private sealed class Row
    {
        public BaseModResource Resource;
        public byte[] Record;
        public byte[] Payload;
    }

    private static byte[] Prefix(string path, out List<Row> rows, out uint version)
    {
        var file = File.ReadAllBytes(path);
        using (var reader = new FrostyModReader(new MemoryStream(file)))
        {
            Need(reader.IsValid && reader.GameVersion == 1386013 && reader.Version >= 5, "Unsupported mod header: " + path);
            version = reader.Version;
            reader.ReadModDetails();
            var prefix = file.Take(checked((int)reader.Position)).ToArray();
            int count = reader.ReadInt();
            rows = new List<Row>(count);
            for (int i = 0; i < count; i++)
            {
                long start = reader.Position;
                var type = (ModResourceType)reader.ReadByte();
                var resourceType = typeof(BaseModResource).Assembly.GetType("Frosty.Core.Mod." + type + "Resource", true);
                var row = (BaseModResource)Activator.CreateInstance(resourceType, true);
                row.Read(reader);
                long end = reader.Position;
                rows.Add(new Row { Resource = row, Record = file.Skip(checked((int)start)).Take(checked((int)(end - start))).ToArray(), Payload = reader.GetResourceData(row) });
                reader.Position = end;
            }

            Need(reader.Position == BitConverter.ToInt64(file, 12), "Mod resource list boundary mismatch.");
            return prefix;
        }
    }

    private static Row Replacement(Row source, EbxAsset asset, string path)
    {
        byte[] ebx = Encode(asset);
        byte[] payload = Utils.CompressFile(ebx);
        using (var writer = new NativeWriter(new MemoryStream()))
        {
            writer.Write((byte)ModResourceType.Ebx);
            writer.Write(0);
            writer.WriteNullTerminatedString(path.ToLowerInvariant());
            writer.Write(Utils.GenerateSha1(payload));
            writer.Write((long)ebx.Length);
            writer.Write(source == null ? (byte)0 : source.Record[5 + System.Text.Encoding.UTF8.GetByteCount(source.Resource.Name) + 1 + 20 + 8]);
            writer.Write(source?.Resource.Handler ?? 0);
            writer.WriteNullTerminatedString(source?.Resource.UserData ?? "");
            var bundles = source?.Resource.AddedBundles.ToArray() ?? new int[0];
            writer.Write(bundles.Length);
            foreach (int bundle in bundles)
                writer.Write(bundle);
            return new Row
            {
                Record = writer.ToByteArray(),
                Payload = payload
            };
        }
    }

    private static void Export(string input, string output)
    {
        string elitePath = Path.Combine(input, EliteInput);
        var elite = Open(elitePath);
        var vickers = Open(Path.Combine(input, VickersInput));
        var flare = Original(Flare);
        EditFlare(flare);
        byte[] prefix = Prefix(elitePath, out var rows, out _);
        var kitRows = rows.Where(r => r.Resource.Type == ModResourceType.Ebx && RunnerKits.Contains(r.Resource.Name)).ToArray();
        Need(kitRows.Length == RunnerKits.Count && RunnerKits.SetEquals(kitRows.Select(r => r.Resource.Name)) && !rows.Any(r => r.Resource.Type == ModResourceType.Ebx && Same(r.Resource.Name, Flare)), "Unexpected elite resource layout.");
        foreach (var row in kitRows)
        {
            Need(row.Resource.IsModified && !row.Resource.HasHandler, "Unexpected kit resource: " + row.Resource.Name);
            var kit = ReadEbx(elite, row.Resource.Name);
            EditKit(kit);
            rows[rows.IndexOf(row)] = Replacement(row, kit, row.Resource.Name);
        }

        rows.Add(Replacement(null, flare, Flare));
        using (var writer = new NativeWriter(File.Open(Path.Combine(output, CombinedOutput), FileMode.Create)))
        {
            var manifest = new FrostyModWriter.Manifest();
            writer.Write(prefix);
            writer.Write(rows.Count);
            foreach (var row in rows)
            {
                var index = row.Payload == null ? -1 : manifest.Add(row.Payload);
                Buffer.BlockCopy(BitConverter.GetBytes(index), 0, row.Record, 1, 4);
                writer.Write(row.Record);
            }

            long offset = writer.Position;
            manifest.Write(writer);
            writer.Position = 12;
            writer.Write(offset);
            writer.Write(manifest.Count);
        }

        File.Copy(Path.Combine(input, VickersInput), Path.Combine(output, VickersInput), true);
        VerifyExport(input, output);
    }

    private static void VerifyExport(string input, string output)
    {
        var original = Open(Path.Combine(input, EliteInput));
        var combined = Open(Path.Combine(output, CombinedOutput));
        var vickers = Open(Path.Combine(output, VickersInput));
        Prefix(Path.Combine(input, EliteInput), out var originalRows, out uint originalVersion);
        Prefix(Path.Combine(output, CombinedOutput), out var newRows, out uint newVersion);
        Need(originalVersion == newVersion && newRows.Count == originalRows.Count + 1, "Unexpected record count or version.");
        foreach (var pair in originalRows.Zip(newRows, (left, right) => new { left, right }))
        {
            if (pair.left.Resource.Type == ModResourceType.Ebx && RunnerKits.Contains(pair.left.Resource.Name))
            {
                Need(pair.right.Resource.Type == ModResourceType.Ebx && Same(pair.right.Resource.Name, pair.left.Resource.Name) && pair.left.Resource.AddedBundles.SequenceEqual(pair.right.Resource.AddedBundles) && pair.left.Resource.Handler == pair.right.Resource.Handler && pair.left.Resource.UserData == pair.right.Resource.UserData, "Kit resource metadata changed.");
                continue;
            }

            Need(pair.left.Record.Skip(5).SequenceEqual(pair.right.Record.Skip(5)) && (pair.left.Payload ?? new byte[0]).SequenceEqual(pair.right.Payload ?? new byte[0]), "Changed elite resource: " + pair.left.Resource.Name);
        }

        Need(File.ReadAllBytes(Path.Combine(input, VickersInput)).SequenceEqual(File.ReadAllBytes(Path.Combine(output, VickersInput))), "Vickers package differs from the original.");
        var all = combined.Resources.Concat(vickers.Resources).Where(IsAsset).ToArray();
        Need(all.GroupBy(Key).All(g => g.Count() == 1), "Duplicate EBX, RES or chunk.");
        Need(!all.Any(r => r.Type == ModResourceType.Ebx && Same(r.Name, "Gameplay/Gadgets/Support/Mortar/Mortar")), "Airburst mortar changed.");
        const string he = "Gameplay/Gadgets/Support/Mortar/Mortar_HE";
        dynamic projectile = ReadEbx(vickers, he).Objects.Single(o => o.GetType().Name == "VehicleProjectileEntityData");
        Need(Same(PathOf((PointerRef)projectile.Vehicle), "Gameplay/Vehicles/GBR_VickersHMG/GBR_VickersHMG_Wheeled"), "HE mortar no longer targets Vickers.");
        Console.WriteLine("Verified {0} unique assets; Vickers package byte-identical; airburst not overridden.", all.Length);
        foreach (string path in RunnerKits)
            VerifyKit(path, ReadEbx(combined, path), original);
        VerifyFlare(ReadEbx(combined, Flare));
    }
}

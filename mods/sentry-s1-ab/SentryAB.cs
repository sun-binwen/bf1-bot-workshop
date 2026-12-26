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
using Frosty.Core;
using Frosty.ModSupport;
using FrostySdk;
using FrostySdk.Interfaces;
using FrostySdk.Managers;

sealed class BuildAB : ILogger
{
    private static readonly string GamePath = Environment.GetEnvironmentVariable("BF1_WORKSHOP_GAME");
    const string Final = "BF1Bot-Verdun-S1-AB", VK = "BF1-Deployable-Vickers.fbmod", Map = "BF1-Verdun-Frontline.fbmod";
    static readonly string Pack = Environment.GetEnvironmentVariable("AB_STAGE");
    static readonly string[] Packages =
    {
        Menu,
        MgSound,
        VK,
        Map
    };
    sealed class Finished : Exception
    {
    }

    static string Digest(string file)
    {
        using (var h = System.Security.Cryptography.SHA256.Create())
        using (var f = File.OpenRead(file))
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
    }

    static void Guard(string inputs, string mode)
    {
        var dir = new DirectoryInfo(inputs);
        Need(dir.FullName.TrimEnd('\\').Equals(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && dir.Name == "editor" && dir.Parent.Name.StartsWith("build-"), "Wrong editor root");
        Need(Pack == "BF1Workshop-AB5" || (mode == "verify-deployed" && Pack == Final), "Unsafe profile");
        foreach (var path in new[]
        {
            inputs,
            GamePath
        }

        )
            for (var p = new DirectoryInfo(path); p != null; p = p.Parent)
                Need((p.Attributes & FileAttributes.ReparsePoint) == 0, "Linked root");
        var dll = typeof(FrostyModExecutor).Assembly.Location;
        Need(dll == Path.Combine(inputs, "FrostyModSupport.dll") && Digest(dll) == "81C350FD7FC35919457F27818CC73D9C410F214C77EF64E1DDB83149EDBDF672", "Wrong executor");
        if (mode == "generate")
        {
            Need(!System.Diagnostics.Process.GetProcessesByName("BF1OFFLINE").Any(), "Game active");
            var mods = Path.Combine(GamePath, "ModData");
            if (Directory.Exists(mods))
            {
                Need((File.GetAttributes(mods) & FileAttributes.ReparsePoint) == 0, "Linked ModData");
                Need(!Directory.EnumerateFileSystemEntries(mods).Any(p => string.Equals(Path.GetFileName(p), Pack, StringComparison.OrdinalIgnoreCase)), "Stage occupied");
            }
        }

        var test = new BuildAB();
        foreach (var line in new[]
        {
            "Launching with previously generated data.",
            "Launching Game",
            "Error Launching Game: test"
        }

        )
        {
            bool blocked = false;
            try
            {
                test.Log(line);
            }
            catch (InvalidDataException)
            {
                blocked = true;
            }

            Need(blocked && !test.generated, "Launch guard");
        }

        test.Log("unknown");
        Need(!test.generated, "Unknown log");
        try
        {
            test.Log("Applied Mods in 0m 1s");
            throw new Exception("Guard returned");
        }
        catch (Finished)
        {
            Need(test.generated && test.cancellation.IsCancellationRequested, "Completion");
        }

        Console.WriteLine("Launch guard tests passed");
    }

    private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
    private bool generated;
    public void Log(string message, params object[] args)
    {
        string formatted = args.Length == 0 ? message : string.Format(message, args);
        if (formatted.StartsWith("Launching with") || formatted.StartsWith("Launching Game") || formatted.StartsWith("Error Launching Game"))
            throw new InvalidDataException(formatted);
        if (!formatted.StartsWith("progress:", StringComparison.Ordinal))
            Console.WriteLine(formatted);
        if (formatted.StartsWith("Applied Mods in ", StringComparison.Ordinal))
        {
            generated = true;
            cancellation.Cancel();
            throw new Finished();
        }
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
            if (args.Length != 2 || (args[1] != "export" && args[1] != "verify" && args[1] != "generate" && args[1] != "verify-deployed"))
                throw new InvalidOperationException("Expected AB editor and mode.");
            var inputs = Path.GetFullPath(args[0]);
            Guard(inputs, args[1]);
            bool verifyOnly = args[1] != "generate";
            if (!verifyOnly && !File.Exists(Path.Combine(GamePath, "BF1OFFLINE.exe")))
                throw new InvalidOperationException("Missing offline executable.");
            string destination = Path.Combine(GamePath, "ModData", Pack);
            if (!verifyOnly && (Directory.Exists(destination) || File.Exists(destination)))
                throw new InvalidOperationException("Combined pack already exists. Inspect it before retrying.");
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
            if (!verifyOnly)
            {
                ui.MainWindow.Title = "S1 AB - Frosty ModData";
                ui.MainWindow.Width = 460;
                ui.MainWindow.Height = 145;
                ui.MainWindow.Content = "  Building offline AB. Confirm Frosty link prompts only.";
                ui.MainWindow.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                ui.MainWindow.Show();
            }

            var runner = new BuildAB();
            App.Logger = runner;
            TypeLibrary.Initialize(false);
            App.PluginManager = new PluginManager(runner, args[1] == "export" ? PluginManagerType.Editor : PluginManagerType.ModManager);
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
            App.AssetManager.Initialize(false, null);
            if (args[1] == "export")
            {
                Export();
                return 0;
            }

            VerifyInputs(inputs);
            if (args[1] == "verify-deployed")
                VerifyAppliedPayloads(inputs, destination);
            if (verifyOnly)
                return 0;
            Guard(inputs, args[1]);
            try
            {
                new FrostyModExecutor().Run(fs, runner.cancellation.Token, runner, inputs, Pack, "", Packages);
                throw new InvalidOperationException("Frosty did not reach the expected generation checkpoint.");
            }
            catch (Finished)when (runner.generated && runner.cancellation.IsCancellationRequested)
            {
            }

            if (!File.Exists(Path.Combine(destination, "Patch", "mods.json")) || !File.Exists(Path.Combine(destination, "Patch", "layout.toc")))
                throw new InvalidOperationException("Combined pack files missing after Frosty generation.");
            Console.WriteLine("Combined ModData generated. Frosty launch phase cancelled at the documented checkpoint.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private const string Registry = "gameplay/weapons/bundling/weaponsbundlecommon_networkregistry_win32";
    private const string Variations = "gameplay/weapons/bundling/weaponsbundlecommon/meshvariationdb_win32";
    private const string Bundle = "win32/gameplay/weapons/bundling/weaponsbundlecommon";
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

    private static string Pointer(PointerRef value)
    {
        Need(value.Type != PointerRefType.Internal, "Unexpected internal pointer in shared asset");
        return value.Type == PointerRefType.External ? value.External.FileGuid + "/" + value.External.ClassGuid : value.Type.ToString();
    }

    private static HashSet<string> Records(EbxAsset asset, bool mesh)
    {
        dynamic root = asset.RootObject;
        var records = new HashSet<string>(StringComparer.Ordinal);
        if (!mesh)
        {
            foreach (PointerRef reference in root.Objects)
                records.Add(Pointer(reference));
            return records;
        }

        foreach (dynamic entry in root.Entries)
        {
            var materials = new List<string>();
            foreach (dynamic material in entry.Materials)
                materials.Add(Pointer((PointerRef)material.Material) + ":" + Pointer((PointerRef)material.MaterialVariation));
            records.Add(Pointer((PointerRef)entry.Mesh) + "|" + (uint)entry.VariationAssetNameHash + "|" + string.Join(",", materials));
        }

        return records;
    }

    private static void CheckVehicle(FrostyMod mod, string path, string target)
    {
        dynamic projectile = ReadEbx(mod, path).Objects.Single(obj => obj.GetType().Name == "VehicleProjectileEntityData");
        var entry = App.AssetManager.GetEbxEntry(target);
        var expected = entry.Guid + "/" + App.AssetManager.GetEbx(entry).RootInstanceGuid;
        Need(Pointer((PointerRef)projectile.Vehicle) == expected, "Wrong vehicle in " + path);
        var row = mod.Resources.Single(r => r.Type == ModResourceType.Ebx && StringComparer.OrdinalIgnoreCase.Equals(r.Name, target));
        uint bundleHash = unchecked((uint)Frosty.Hash.Fnv1.HashString(Bundle));
        Need(row.AddedBundles.Any(id => unchecked((uint)id) == bundleHash), "Missing vehicle bundle membership: " + target);
        Console.WriteLine("{0} -> {1}", path, target);
    }

    private static void CheckOriginalResources(FrostyMod mod)
    {
        int checkedCount = 0;
        foreach (var row in mod.Resources.Where(IsAsset))
        {
            if (mod.GetResourceData(row) != null)
                continue;
            AssetEntry entry;
            switch (row.Type)
            {
                case ModResourceType.Ebx:
                    entry = App.AssetManager.GetEbxEntry(row.Name);
                    break;
                case ModResourceType.Res:
                    entry = App.AssetManager.GetResEntry(row.Name);
                    break;
                default:
                    entry = App.AssetManager.GetChunkEntry(Guid.Parse(row.Name));
                    break;
            }

            using (var stream = entry == null ? null : App.AssetManager.GetRawStream(entry))
            {
                Need(stream != null && stream.ReadByte() >= 0, "Unreadable original resource: " + Key(row));
                stream.CopyTo(Stream.Null);
            }

            checkedCount++;
        }

        Console.WriteLine("{0}: read {1} source assets with no payload in the mod.", mod.ModDetails.Title, checkedCount);
    }

    const string G = "Gameplay/Characters/Soldiers/MPSoldier_GameplayPrefab", U = "Xpack2/Gameplay/Weapons/ParabellumLMG/U_ParabellumLMG_Wep_Suppression";
    const string MgSound = "MG1417-Sound.fbmod";
    const string Menu = "BF1-Sentry-S1-AB.fbmod";
    static readonly Guid M = new Guid("0b575357-b536-45ff-bc1b-386560ae2163");
    static bool Target(string k) => k.StartsWith("gameplay/kits/", StringComparison.OrdinalIgnoreCase) && k.EndsWith("sentry", StringComparison.OrdinalIgnoreCase);
    static dynamic Slot(EbxAsset a) => a.Objects.Cast<object>().Where(o => o.GetType().Name == "CustomizationUnlockParts").Single(o => ((IEnumerable<PointerRef>)((dynamic)o).SelectableUnlocks).Any(p => p.External.ClassGuid == M));
    static readonly string[] Boxes =
    {
        "Gameplay/Gadgets/Medic/Medicbag/U_MedicBag",
        "Gameplay/Gadgets/Support/AmmoCrate/U_AmmoCrate"
    };
    static PointerRef Ref(string path)
    {
        var am = App.AssetManager;
        var a = am.GetEbx(am.GetEbxEntry(path));
        return new PointerRef(new EbxImportReference { FileGuid = a.FileGuid, ClassGuid = a.RootInstanceGuid });
    }

    const string AutoPrimary = "Gameplay/Weapons/VehicleKits/FrommerStopAuto/U_FrommerStopAuto";
    const string Mortar = "Gameplay/Gadgets/Support/Mortar/";
    static readonly string[][] Plan =
    {
        new[]
        {
            "Gameplay/Weapons/Common/NoPrimaryWeapon",
            "Gameplay/Weapons/FieldKits/ArmoredLMG/U_MaximMG0815",
            "Gameplay/Weapons/FieldKits/VillarPerosa/U_VillarPerosa",
            U,
            Mortar + "U_Mortar",
            Mortar + "U_Mortar_HE"
        },
        new[]
        {
            "Gameplay/Weapons/Common/NoSecondaryWeapon",
            AutoPrimary,
            "Gameplay/Weapons/SideArms/SmithWesson/U_SmithWesson",
            "Gameplay/Weapons/SideArms/LugerP08/U_LugerP08_VhKit",
            "Gameplay/Weapons/SideArms/ColtM1911/U_M1911",
            "Gameplay/Weapons/SideArms/MarsAutoPistol/U_MarsAutoPistol",
            "Gameplay/Weapons/SideArms/FrommerStop/U_FrommerStop"
        },
        new[]
        {
            Boxes[0]
        },
        new[]
        {
            Boxes[1],
            BeaconPath,
            FlareBase + "U_FlareGun_Elite",
            FlareBase + "U_FlareGun"
        },
        new[]
        {
            "Gameplay/Weapons/Common/NoGrenadeWeapon",
            "Gameplay/Gadgets/Grenades/Fragmented/U_FragGrenade",
            "Gameplay/Gadgets/Grenades/Incendiary/U_Incendiary"
        },
        new[]
        {
            "Gameplay/Weapons/Common/NoMeleeWeapon",
            "Gameplay/Gadgets/Melee/Club/U_Club",
            ClubPath
        }
    };
    static IEnumerable<object> Parts(EbxAsset a) => a.Objects.Where(x => x.GetType().Name == "CustomizationUnlockParts");
    static List<PointerRef> Choices(object o) => (List<PointerRef>)((dynamic)o).SelectableUnlocks;
    static dynamic Locate(EbxAsset a, string key) => Parts(a).Single(x => Choices(x).Select(Pointer).Contains(Pointer(Ref(key))));
    static void SentryOptions(EbxAsset before, EbxAsset kit, bool apply)
    {
        string[] cats =
        {
            "PRIMARY",
            "SECONDARY",
            "GADGET1",
            "GADGET2",
            "GRENADES",
            "MELEE"
        };
        var support = App.AssetManager.GetEbx(App.AssetManager.GetEbxEntry("Gameplay/Kits/GERSupport"));
        var used = new HashSet<string>();
        for (int i = 0; i < 6; i++)
        {
            var key = i == 2 || i == 3 ? "Gameplay/Weapons/Common/NoGadget" + (i - 1) : Plan[i][0];
            dynamic old = Locate(before, key);
            Guid id = old.GetInstanceGuid().ExportedGuid;
            dynamic dst = Parts(kit).Single(x => ((dynamic)x).GetInstanceGuid().ExportedGuid == id);
            var list = Choices((object)dst);
            var expected = Plan[i].Select(Ref).ToArray();
            var original = (i == 2 || i == 3 ? new[]
            {
                key
            }

            : Plan[i].Take(new[] { 3, 1, 1, 1, 2, 2 }[i])).Select(Ref).Select(Pointer);
            var prior = Choices((object)old).Select(Pointer);
            Need(prior.SequenceEqual(original) || (i == 5 && prior.SequenceEqual(new[] { Pointer(expected[0]), Pointer(Ref("Gameplay/Gadgets/Melee/ScoutKnife/U_ScoutKnife")) })), "Original slot " + i);
            int index = new[]
            {
                1,
                1,
                0,
                0,
                1,
                1
            }[i];
            if (apply)
            {
                if (i == 3)
                    dst.UICategorySid = Locate(support, key).UICategorySid;
                dst.DefaultSelectionIndex = Convert.ChangeType(index, dst.DefaultSelectionIndex.GetType());
                list.Clear();
                list.AddRange(expected);
                foreach (var p in expected)
                    if (!kit.Dependencies.Contains(p.External.FileGuid))
                        kit.AddDependency(p.External.FileGuid);
            }

            Need(dst.UICategorySid.ToString() == "ID_M_SOLDIER_" + cats[i] && dst.DefaultSelectionIndex == index && index < list.Count, "Category/default " + i);
            Need(list.Select(Pointer).SequenceEqual(expected.Select(Pointer)), "Options " + i);
            foreach (var p in list)
                Need(used.Add(Pointer(p)) && kit.Dependencies.Contains(p.External.FileGuid), "Dependency " + Pointer(p));
            if (!apply)
                Console.WriteLine("slot {0} default={1} choices={2}", cats[i], index, string.Join(",", list.Select(p => App.AssetManager.GetEbxEntry(p.External.FileGuid).Name.Split('/').Last())));
        }
    }

    static void Identity(EbxAsset a, bool edit, FrostyMod source = null)
    {
        var boxes = Boxes.Select(path => Ref(path).External.ClassGuid).ToArray();
        Need(boxes.Length == 2 && boxes.Distinct().Count() == 2, "Distinct box IDs required");
        var am = App.AssetManager;
        var stock = edit ? a : am.GetEbx(am.GetEbxEntry(G));
        dynamic node = stock.Objects.Single(o => o.GetType().Name == "UnlockEntityData" && ((List<Guid>)((dynamic)o).UnlockGuids).Contains(M));
        var ids = (List<Guid>)node.UnlockGuids;
        Need(ids.Count == 2 && ids.Contains(new Guid("bcf1dddf-c812-43e6-9f5a-f08109bab746")) && node.Logic.ToString().EndsWith("_OR") && node.ContextPlayer && !node.InvertTest && node.ContextPlayerQueryType.ToString().EndsWith("_AllWeaponUnlocks"), "Unexpected stock sentry node");
        ids.Clear();
        ids.Add(boxes[0]);
        node.Logic = Enum.Parse(node.Logic.GetType(), "UnlockEntityLogic_AND");
        Guid club = Ref(ClubPath).External.ClassGuid;
        Guid smoke = Ref("Gameplay/Gadgets/Grenades/Smoke/U_SmokeGrenade").External.ClassGuid;
        Guid launcher = Ref("Xpack3/Gameplay/Weapons/MartiniGrenadeLauncher/U_MartiniGrenadeLauncher").External.ClassGuid;
        Guid beacon = Ref(BeaconPath).External.ClassGuid;
        void CheckQuery(EbxAsset graph, Guid[] keys, string logic)
        {
            dynamic query = graph.Objects.Single(o => o.GetType().Name == "UnlockEntityData" && ((List<Guid>)((dynamic)o).UnlockGuids).Contains(keys[0]));
            Need(((List<Guid>)query.UnlockGuids).SequenceEqual(keys) && query.Logic.ToString() == "UnlockEntityLogic_" + logic && query.ContextPlayer && !query.InvertTest && query.ContextPlayerQueryType.ToString().EndsWith("_AllWeaponUnlocks") && query.Realm.ToString() == "Realm_ClientAndServer", "Unexpected kit query " + keys[0]);
        }

        Need(stock.Objects.Count() == 108, "Unexpected graph size");
        CheckQuery(stock, new[] { club }, "OR");
        CheckQuery(stock, new[] { launcher, beacon }, "OR");
        foreach (dynamic query in stock.Objects.Where(o => o.GetType().Name == "UnlockEntityData"))
        {
            var keys = (List<Guid>)query.UnlockGuids;
            if (keys.Contains(club))
            {
                keys.Add(smoke);
                query.Logic = Enum.Parse(query.Logic.GetType(), "UnlockEntityLogic_AND");
            }
            else if (keys.Contains(launcher))
            {
                Need(keys.Remove(beacon), "Missing beacon");
            }
        }

        var alt = Plan[3].Select(path => Ref(path).External.ClassGuid).ToArray();
        Wire(stock, (object)node, alt, true);
        if (!edit)
            Wire(a, a.Objects.Single(o => o.GetType().Name == "UnlockEntityData" && ((List<Guid>)((dynamic)o).UnlockGuids).Contains(boxes[0])), alt, false);
        CheckQuery(a, new[] { boxes[0] }, "AND");
        CheckQuery(a, alt, "OR");
        CheckQuery(a, new[] { club, smoke }, "AND");
        CheckQuery(a, new[] { launcher }, "OR");
        Console.WriteLine("Kit queries checked: Raider=RoyalClub AND SmokeGrenade, Runner=MartiniGrenadeLauncher only");
        if (!edit)
        {
            var row = source.Resources.Single(r => r.Name.Equals(G, StringComparison.OrdinalIgnoreCase));
            using (var cas = new CasReader(new MemoryStream(source.GetResourceData(row))))
            {
                var expected = Encode(stock);
                var actual = cas.Read();
                Console.WriteLine("Graph bytes " + expected.Length + "/" + actual.Length + " diff=" + expected.Zip(actual, (x, y) => x != y).Count(v => v));
                Need(expected.SequenceEqual(actual), "Unexpected changes to stock sentry graph");
            }

            Console.WriteLine("Identity verified: Medic AND (Ammo OR Beacon OR Elite OR Spot), objects=" + a.Objects.Count());
        }
    }

    static object Clone(object src)
    {
        var type = src.GetType();
        var dst = Activator.CreateInstance(type);
        foreach (var p in type.GetProperties().Where(p => p.CanWrite && !p.Name.StartsWith("__") && p.Name != "UnlockGuids"))
            p.SetValue(dst, p.GetValue(src));
        return dst;
    }

    static void Wire(EbxAsset a, object med, Guid[] choices, bool edit)
    {
        dynamic root = a.RootObject;
        var props = (System.Collections.IList)root.PropertyConnections;
        var events = (System.Collections.IList)root.EventConnections;
        var objects = (System.Collections.IList)root.Objects;
        Func<object, object> from = z => ((dynamic)z).Source.Internal, to = z => ((dynamic)z).Target.Internal;
        var pulse = events.Cast<object>().Single(z => to(z) == med);
        var split = from(pulse);
        var cmp = events.Cast<object>().Single(z => from(z) == split && to(z).GetType().Name == "CompareBoolEntityData");
        Need(split.GetType().Name == "EventSplitterEntityData" && !((dynamic)split).RunOnce, "Splitter");
        const uint qFlag = 0x063dc0b6u, gFlag = 0x18177d5fu;
        object Find(uint f) => a.Objects.Single(o => o.GetType().GetProperty("Flags") != null && ((dynamic)o).Flags == f);
        object query, gate;
        if (edit)
        {
            dynamic q = Clone(med);
            q.Logic = Enum.Parse(q.Logic.GetType(), "UnlockEntityLogic_OR");
            q.Flags = qFlag;
            ((List<Guid>)q.UnlockGuids).AddRange(choices);
            dynamic g = Clone(a.Objects.First(o => o.GetType().Name == "AndEntityData" && ((dynamic)o).InputCount == 2 && ((dynamic)o).Realm == ((dynamic)med).Realm));
            g.Flags = gFlag;
            query = q;
            gate = g;
            foreach (var o in new[]
            {
                query,
                gate
            }

            )
            {
                dynamic n = o;
                n.SetInstanceGuid(new AssetClassGuid(a.Objects.Count()));
                a.AddObject(o, false);
                objects.Add(new PointerRef(o));
            }

            dynamic second = Clone(pulse);
            second.Target = new PointerRef(query);
            events.Insert(events.IndexOf(pulse) + 1, second);
            var outs = props.Cast<object>().Where(z => from(z) == med).ToArray();
            Need(outs.Length == 2, "Original outputs");
            var direct = outs.Single(z => to(z) == to(cmp));
            int at = props.IndexOf(direct);
            foreach (var o in new[]
            {
                med,
                query
            }

            )
            {
                dynamic link = Clone(direct);
                link.Source = new PointerRef(o);
                link.Target = new PointerRef(gate);
                link.TargetFieldId = o == med ? 193450864 : 193450867;
                props.Insert(at++, link);
            }

            foreach (dynamic l in outs)
            {
                l.Source = new PointerRef(gate);
                l.SourceFieldId = 193453899;
            }
        }
        else
        {
            query = Find(qFlag);
            gate = Find(gFlag);
        }

        Need(Find(qFlag) == query && Find(gFlag) == gate && a.Objects.Count() == 110, "Node identity");
        Need(gate.GetType().Name == "AndEntityData" && ((dynamic)gate).InputCount == 2 && ((dynamic)gate).Realm == ((dynamic)med).Realm, "Gate");
        foreach (var o in new[]
        {
            med,
            query
        }

        )
        {
            Need(objects.Cast<PointerRef>().Count(p => p.Internal == o) == 1, "Root references");
            var evt = events.Cast<object>().Single(z => to(z) == o);
            Need(from(evt) == split && events.IndexOf(evt) < events.IndexOf(cmp) && ((dynamic)evt).TargetType == ((dynamic)pulse).TargetType, "Query order");
            var input = props.Cast<object>().Single(z => from(z) == o);
            Need(to(input) == gate && ((dynamic)input).SourceFieldId == -1001694132 && ((dynamic)input).TargetFieldId == (o == med ? 193450864 : 193450867), "AND input");
        }

        var output = props.Cast<object>().Where(z => from(z) == gate).ToArray();
        Need(objects.Cast<PointerRef>().Count(p => p.Internal == gate) == 1 && props.Cast<object>().Count(z => to(z) == gate) == 2 && output.Length == 2 && output.All(z => ((dynamic)z).SourceFieldId == 193453899) && output.Any(z => to(z) == to(cmp) && ((dynamic)z).TargetFieldId == 2088812747) && output.Any(z => to(z).GetType().Name == "AndEntityData" && ((dynamic)z).TargetFieldId == 193450867), "AND outputs");
        Console.WriteLine("Identity events med={0} OR={1} compare={2}", events.IndexOf(pulse), events.IndexOf(events.Cast<object>().Single(z => to(z) == query)), events.IndexOf(cmp));
    }

    const string FirePath = "Gameplay/Gadgets/Grenades/Incendiary/Incendiary_Projectile";
    const string Ember = "fx/weapons/grenades/emitters/em_incend_grenade_base";
    static bool StockFire(string name)
    {
        return Eq(name, FirePath) || Eq(name, Ember);
    }

    // maniac1um/BF1-MODS, Airbust Motar V0.4, Antigravity 1.1
    static EbxAsset Salvo(string path)
    {
        const string source = "Salvo40.fbmod";
        Need(Digest(source) == "17CB0DBA24C5F0DC784E8347701845757A0022C6662F7B26C5E4369C9A1161D8", "Salvo reference");
        var asset = ReadEbx(Open(source), path);
        var stock = Original(path);
        Need(asset.FileGuid == stock.FileGuid && asset.RootInstanceGuid == stock.RootInstanceGuid, "Salvo identity " + path);
        foreach (dynamic f in asset.Objects.Where(x => x.GetType().Name == "FiringFunctionData"))
        {
            Need(f.Ammo.MagazineCapacity == 99 && f.Ammo.NumberOfMagazines == 1, "Salvo input ammo");
            f.Ammo.MagazineCapacity = -1;
        }

        return asset;
    }

    static void CheckSalvo(string path, EbxAsset a)
    {
        var guns = a.Objects.Where(x => x.GetType().Name == "FiringFunctionData").ToArray();
        Need(guns.Length == (path == ABFire ? 1 : path == ABDeploy ? 2 : 0), "Salvo functions");
        foreach (dynamic f in guns)
        {
            dynamic s = f.Shot;
            Need(f.Ammo.MagazineCapacity == -1 && f.Ammo.NumberOfMagazines == 1 && f.FireLogic.RateOfFire == 30f && s.SpawnDelay == 0.5f, "Salvo cadence");
            Need(s.NumberOfBulletsPerShell == (path == ABFire ? 20 : 10) && s.NumberOfBulletsPerBurst == 1 && s.NumberOfBulletsPerShot == 1, "Salvo count");
            Need(f.WeaponDispersion.StandDispersion.MinAngle == 5f && f.WeaponDispersion.StandDispersion.MaxAngle == 5f, "Salvo spread");
            Console.WriteLine("Salvo " + Pointer((PointerRef)s.Projectile) + " count=" + s.NumberOfBulletsPerShell + " speed=" + s.InitialSpeed.z + " ammo=" + f.Ammo.MagazineCapacity);
        }

        if (path == ABShot)
            Need(a.Objects.Any(x => x.GetType().Name == "VeniceExplosionEntityData" && ((dynamic)x).BlastDamage == 65f && ((dynamic)x).InnerBlastRadius == 6f && ((dynamic)x).BlastRadius == 12f), "Salvo blast");
        if (path != ABDeploy)
            return;
        var group = a.Objects.Where(x => x.GetType().Name == "UnlockComponentData").Select(x => ((IEnumerable<PointerRef>)((dynamic)x).Components).Select(p => p.Internal).ToArray()).Single(g => g.Length == 3 && g.All(x => x.GetType().Name == "WeaponComponentData"));
        Need(group.All(x => !((dynamic)x).SequentialFiring), "Salvo grouping");
        var targets = new[]
        {
            ABFire,
            Mortar + "Mortar_Projectile_Frag",
            FirePath
        };
        for (int i = 0; i < 3; i++)
        {
            PointerRef firing = ((dynamic)group[i]).WeaponFiring;
            if (i == 0)
            {
                Need(firing.External.FileGuid == Ref(ABFire).External.FileGuid && firing.External.ClassGuid == new Guid("994d538f-f68b-491d-8d4b-09302e14d6c4"), "Main fire");
                continue;
            }

            dynamic fn = ((PointerRef)((dynamic)firing.Internal).PrimaryFire).Internal;
            Need(((PointerRef)fn.Shot.Projectile).External.FileGuid == Ref(targets[i]).External.FileGuid, "Salvo projectile");
            Need(Math.Abs(fn.Shot.InitialSpeed.z - (i == 1 ? 50f : 23.57f)) < 0.001f, "Salvo speed");
        }
    }

    const string BeaconPath = "Xpack3/Gameplay/Weapons/MartiniGrenadeLauncher/U_SpawnBeacon";
    const string ClubPath = "Xpack1/Gameplay/Weapons/Gadgets/Melee/SteelClub/U_RoyalClub";
    const string FlareBase = "Gameplay/Gadgets/Scout/FlareGun/";
    static readonly string[] FlarePaths =
    {
        FlareBase + "FlareGun",
        FlareBase + "Runner_Flare_Unlit",
        FlareBase + "Flare_Projectile_Signal"
    };
    static byte[] Encode(EbxAsset asset)
    {
        using (var writer = EbxBaseWriter.CreateWriter(new MemoryStream()))
        {
            writer.WriteAsset(asset);
            return writer.ToByteArray();
        }
    }

    static void Tune(FrostyMod mod)
    {
        var am = App.AssetManager;
        for (int i = 0; i < 3; i++)
        {
            string path = FlarePaths[i];
            var a = am.GetEbx(am.GetEbxEntry(path));
            if (i == 0)
            {
                var all = a.Objects.Where(o => o.GetType().Name == "FiringFunctionData").ToArray();
                Need(all.Length == 3, "flare branches");
                var runner = Ref(FlarePaths[1]);
                dynamic firing = all.Single(o => ((PointerRef)((dynamic)o).Shot.ProjectileData).External.FileGuid == runner.External.FileGuid);
                dynamic ammo = firing.Ammo;
                Need((float)ammo.AutoReplenishDelay == 60f && (int)ammo.MagazineCapacity == 1 && (int)ammo.NumberOfMagazines == 1, "Runner ammo mismatch");
                ammo.AutoReplenishDelay = 0f;
            }
            else
            {
                dynamic flare = a.Objects.Single(o => o.GetType().Name == "FlareEntityData");
                Need((uint)flare.MaxCount == (i == 1 ? 1u : 2u) && (float)flare.TimeToLive == (i == 1 ? 5f : 30f), "Flare limits mismatch");
                flare.MaxCount = 10u;
            }

            if (mod == null)
                am.ModifyEbx(path, a);
            else
            {
                var read = ReadEbx(mod, path);
                Need(Encode(a).SequenceEqual(Encode(read)), "Unexpected differences: " + path);
                Console.WriteLine("Validated " + path + (i == 0 ? " delay=0" : " MaxCount=10"));
            }
        }
    }

    const string Shell = "XPack1/Gameplay/Vehicles/common/WeaponData/GBR_BL9/GBR_BL9_Artillery_Shell";
    static void CheckShell(FrostyMod mod)
    {
        var am = App.AssetManager;
        var asset = am.GetEbx(am.GetEbxEntry(Shell));
        dynamic e = asset.Objects.Single(o => o.GetType().Name == "VeniceExplosionEntityData");
        Need(e.InnerBlastRadius == 3f && e.BlastDamage == 100f && e.BlastRadius == 9f && e.ShockwaveRadius == 15f, "Unexpected original BL9 HE");
        e.InnerBlastRadius = 10f;
        e.BlastDamage = 200f;
        e.BlastRadius = 40f;
        e.ShockwaveRadius = 60f;
        if (mod == null)
            am.ModifyEbx(Shell, asset);
        else
            Need(Encode(asset).SequenceEqual(Encode(ReadEbx(mod, Shell))), "BL9 HE roundtrip");
    }

    const string SpotProjectile = FlareBase + "Flare_Projectile";
    static void SupportSpot(FrostyMod mod)
    {
        var am = App.AssetManager;
        var spot = Ref(FlareBase + "U_FlareGun");
        var mortar = Pointer(Ref("Gameplay/Gadgets/Support/Mortar/U_Mortar"));
        var wrench = Pointer(Ref("Gameplay/Gadgets/Medic/Wrench/U_Wrench"));
        foreach (string path in new[]
        {
            "Gameplay/Kits/GERSupport",
            "Gameplay/Kits/FRASupport"
        }

        )
        {
            var a = am.GetEbx(am.GetEbxEntry(path));
            for (int i = 1; i <= 2; i++)
            {
                var empty = Pointer(Ref("Gameplay/Weapons/Common/NoGadget" + i));
                dynamic slot = a.Objects.Cast<object>().Single(o => o.GetType().Name == "CustomizationUnlockParts" && ((List<PointerRef>)((dynamic)o).SelectableUnlocks).Select(Pointer).Contains(empty));
                var opts = (List<PointerRef>)slot.SelectableUnlocks;
                var before = opts.Select(Pointer).ToList();
                Need(before.Contains(mortar) && before.Contains(wrench) && !before.Contains(Pointer(spot)), path + " unexpected gadget choices");
                Console.WriteLine("{0} slot {1} {2} default={3} choices={4}", path, i, slot.UICategorySid, slot.DefaultSelectionIndex, before.Count);
                if (i == 2)
                {
                    opts.Add(spot);
                    a.AddDependency(spot.External.FileGuid);
                }
            }

            if (mod == null)
                am.ModifyEbx(path, a);
            else
                Need(Encode(a).SequenceEqual(Encode(ReadEbx(mod, path))), path + " unexpected kit changes");
        }

        var flare = am.GetEbx(am.GetEbxEntry(SpotProjectile));
        dynamic entity = flare.Objects.Single(o => o.GetType().Name == "FlareEntityData");
        dynamic radar = flare.Objects.Single(o => o.GetType().Name == "RadarSweepComponentData");
        Need(entity.MaxCount == 2u && entity.TimeToLive == 25f && radar.ControllableSweepRadius == 30f && radar.ControllableSweepInterval == 1f && radar.SweepForControllables && !radar.ExcludeVehicles && !radar.ExcludeSoldiers, "Unknown spotting flare baseline");
        entity.TimeToLive = 1800f;
        radar.ControllableSweepRadius = 2000f;
        if (mod == null)
            am.ModifyEbx(SpotProjectile, flare);
        else
            Need(Encode(flare).SequenceEqual(Encode(ReadEbx(mod, SpotProjectile))), "Unexpected spotting flare changes");
    }

    const string No3Weapon = "Gameplay/Weapons/SideArms/SmithWesson/SmithWesson";
    const string No3Round = "Gameplay/Weapons/Common/Bullets/44_American";
    const string Club = "Xpack1/Gameplay/Weapons/Gadgets/Melee/SteelClub/SteelClub_Projectile";
    static void Club350(FrostyMod mod)
    {
        var am = App.AssetManager;
        var a = am.GetEbx(am.GetEbxEntry(Club));
        dynamic b = a.Objects.Single(o => o.GetType().Name == "BulletEntityData");
        dynamic shell = am.GetEbx(am.GetEbxEntry("Gameplay/Vehicles/common/WeaponData/FortressTurret_Shell")).Objects.Single(o => o.GetType().Name == "BulletEntityData");
        Need(a.FileGuid == new Guid("85ca6e4d-e1db-4f3d-9def-00831d0faaf5") && b.InstantHit && (int)b.Explosion.Type == 0 && b.StartDamage == 100f && b.EndDamage == 100f && b.MaterialPair.Packed == 2915991552u && shell.MaterialPair.Packed == 1007779840u, "Club baseline");
        b.MaterialPair = shell.MaterialPair;
        b.StartDamage = 350f;
        b.EndDamage = 350f;
        if (mod == null)
            am.ModifyEbx(Club, a);
        else
            Need(Encode(a).SequenceEqual(Encode(ReadEbx(mod, Club))), "Club changes");
    }

    static void No3(FrostyMod mod)
    {
        var am = App.AssetManager;
        var entry = am.GetEbxEntry(No3Round);
        Need(am.EnumerateEbx().Where(e => e.DependentAssets.Contains(entry.Guid)).Single().Guid == am.GetEbxEntry(No3Weapon).Guid, "Unexpected projectile consumer");
        var weapon = am.GetEbx(am.GetEbxEntry(No3Weapon));
        var round = am.GetEbx(entry);
        dynamic f = weapon.Objects.Single(o => o.GetType().Name == "FiringFunctionData");
        dynamic b = round.Objects.Single(o => o.GetType().Name == "BulletEntityData");
        dynamic curve = round.Objects.Single(o => o.GetType().Name == "FloatCurve");
        Need(((PointerRef)f.Shot.ProjectileData).External.FileGuid == entry.Guid && (int)f.Ammo.MagazineCapacity == 6 && (int)f.Ammo.NumberOfMagazines == 6, "No3 ammo");
        Need((float)f.FireLogic.RateOfFire == 163f && (float)f.FireLogic.RateOfFireForBurst == 138f && (float)f.Shot.InitialSpeed.z == 210f, "No3 defaults");
        Need((float)b.InitialSpeed == 350f && (float)b.StartDamage == 53f && (float)b.EndDamage == 13.5f && (int)curve.Points.Count == 14, "No3 curve");
        f.Ammo.MagazineCapacity = 12;
        f.Ammo.NumberOfMagazines = 11;
        f.FireLogic.RateOfFire = 450f;
        f.FireLogic.RateOfFireForBurst = 450f;
        dynamic speed = f.Shot.InitialSpeed;
        speed.z = 1000f;
        f.Shot.InitialSpeed = speed;
        b.InitialSpeed = 1000f;
        b.StartDamage = b.EndDamage = 150f;
        for (int i = 0; i < 14; i++)
        {
            dynamic point = curve.Points[i];
            point.Y = 150f;
            curve.Points[i] = point;
        }

        foreach (var pair in new Dictionary<string, EbxAsset>
        {
            {
                No3Weapon,
                weapon
            },
            {
                No3Round,
                round
            }
        }

        )
        {
            if (mod == null)
                am.ModifyEbx(pair.Key, pair.Value);
            else
                Need(Encode(pair.Value).SequenceEqual(Encode(ReadEbx(mod, pair.Key))), "Unexpected No3 changes " + pair.Key);
        }

        Console.WriteLine("No3 12 x 11, 450, 1000, flat 150");
    }

    static readonly string[] GrenadeDefaults =
    {
        "Gameplay/Gadgets/Grenades/Fragmented/FragGrenade",
        "Gameplay/Gadgets/Grenades/GermanStick/GermanStick",
        "Gameplay/Gadgets/Grenades/Incendiary/Incendiary"
    };
    static void CheckGrenadeDefaults(FrostyMod mod)
    {
        var am = App.AssetManager;
        foreach (string path in GrenadeDefaults)
        {
            var asset = am.GetEbx(am.GetEbxEntry(path));
            dynamic weapon = asset.Objects.Single(o => o.GetType().Name == "SoldierWeaponData");
            dynamic ammo = weapon.WeaponFiring.Internal.PrimaryFire.Internal.Ammo;
            Need((int)ammo.MagazineCapacity == 1 && (int)ammo.NumberOfMagazines == 1 && (float)ammo.AutoReplenishDelay == 49f && (bool)ammo.AutoReplenishMagazine, "Unexpected default: " + path);
            ammo.NumberOfMagazines = 4;
            if (mod == null)
                am.ModifyEbx(path, asset);
            else
            {
                var actual = ReadEbx(mod, path);
                dynamic saved = actual.Objects.Single(o => o.GetType().Name == "SoldierWeaponData");
                Need((int)saved.WeaponFiring.Internal.PrimaryFire.Internal.Ammo.NumberOfMagazines == 4 && Encode(asset).SequenceEqual(Encode(actual)), "Grenade verification: " + path);
                Console.WriteLine("Verified default 1 x 4: " + path);
            }
        }
    }

    const string AutoDir = "Gameplay/Weapons/VehicleKits/FrommerStopAuto/", Auto = AutoDir + "FrommerStopAuto", Sway = Auto + "_Gunsway", Bullet = "Gameplay/Weapons/Common/Bullets/32ACP_Auto", MGRef = "Xpack2/Gameplay/Weapons/ParabellumLMG/ParabellumLMG_Gunsway";
    static EbxAsset Original(string name) => App.AssetManager.GetEbx(App.AssetManager.GetEbxEntry(name));
    const string ABFire = Mortar + "Mortar_Airburst", ABShot = Mortar + "Mortar_Projectile_Airburst", ABDeploy = Mortar + "Mortar_Deployed", Indirect = Mortar + "IndirectFire_Mortar";
    static readonly string[] Changes =
    {
        Auto,
        AutoPrimary,
        Bullet,
        Sway,
        ABFire,
        ABShot,
        ABDeploy
    };
    static dynamic One(EbxAsset a, string t) => a.Objects.Single(o => o.GetType().Name == t);
    static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    static void SwayValues(EbxAsset a, FrostyMod mg)
    {
        dynamic dst = One(a, "GunSwayData");
        var refAsset = ReadEbx(mg, MGRef);
        dynamic src = One(refAsset, "GunSwayData");
        Need(dst.Dispersion.Count == 24 && dst.Recoil.Count == 6 && src.Dispersion.Count == 24 && src.Recoil.Count == 6, "Sway shape");
        foreach (string group in new[]
        {
            "Dispersion",
            "Recoil",
            "StanceTransitionDispersion",
            "SuppressionDispersionModifiers",
            "SuppressionRecoilModifiers"
        }

        )
        {
            var p = ((object)dst).GetType().GetProperty(group);
            var left = (System.Collections.IList)p.GetValue(dst);
            var right = (System.Collections.IList)p.GetValue(src);
            Need(left.Count == right.Count, "Sway " + group);
            for (int i = 0; i < left.Count; i++)
                left[i] = right[i];
        }

        foreach (var name in new[]
        {
            "Stand",
            "Crouch",
            "Prone",
            "StandToCrouch",
            "StandToProne",
            "CrouchToStand",
            "CrouchToProne",
            "ProneToStand",
            "ProneToCrouch",
            "FirstShotRecoilMultiplier",
            "FirstShotNoZoomDispersionMultiplier",
            "FirstShotZoomDispersionMultiplier",
            "PowerOfDispersionRandom",
            "ShootingRecoilDecreaseScale",
            "SuppressionModifierUnzoomed",
            "SuppressionModifierZoomed"
        }

        )
        {
            var p = ((object)dst).GetType().GetProperty(name);
            Need(p != null && p.CanWrite, name);
            p.SetValue(dst, p.GetValue(src));
        }

        dynamic camera = One(a, "CameraRecoilData"), refCam = One(refAsset, "CameraRecoilData");
        camera.SpringDamping = refCam.SpringDamping;
        Need(Math.Abs(dst.FirstShotRecoilMultiplier - 0.135f) < 1e-6 && Math.Abs(dst.Recoil[0].RecoilAmplitudeIncPerShot - 0.0285f) < 1e-6 && Math.Abs(dst.Dispersion[4].MinAngle - 0.018f) < 1e-6, "MG reference");
    }

    static void ApplyP2(string path, EbxAsset a, FrostyMod mg)
    {
        if (path == Auto)
        {
            dynamic f = One(a, "FiringFunctionData");
            dynamic ammo = f.Ammo, fire = f.FireLogic, shot = f.Shot;
            {
                Need(ammo.MagazineCapacity == 16 && ammo.NumberOfMagazines == 8 && shot.InitialSpeed.z == 350f && fire.RateOfFire == 900f, "Auto original");
                ammo.MagazineCapacity = 60;
                fire.RateOfFire = 1200f;
                fire.RateOfFireForBurst = 1200f;
                shot.InitialSpeed.z = 800f;
            }
        }
        else if (path == AutoPrimary)
        {
            dynamic u = One(a, "SoldierWeaponUnlockAsset");
            Need(u.WeaponData.MagCapacity == 16 && u.WeaponData.MagCount == 8, "Unlock");
            u.WeaponData.MagCapacity = 60;
        }
        else if (path == Sway)
            SwayValues(a, mg);
        else if (path == Bullet)
        {
            dynamic b = One(a, "BulletEntityData");
            dynamic points = One(a, "FloatCurve").Points;
            Need(points.Count == 10 && b.StartDamage == 23f && b.EndDamage == 12f && b.InitialSpeed == 350f, "Curve");
            for (int i = 0; i < 10; i++)
            {
                dynamic pt = points[i];
                float x = pt.X, y = pt.Y;
                pt.X = i == 9 ? 80f : 20f + (x - 6f) * 60f / 36.16f;
                pt.Y = 25f + (y - 12f) * 10f / 11f;
            }

            b.InitialSpeed = 800f;
            b.StartDamage = 35f;
            b.EndDamage = 25f;
            b.DamageFalloffStartDistance = 20f;
            b.DamageFalloffEndDistance = 80f;
        }
        else
            throw new InvalidOperationException(path);
    }

    static void Phase2(FrostyMod mod)
    {
        var mg = Open(MgSound);
        foreach (var path in Changes)
        {
            bool salvo = path == ABFire || path == ABShot || path == ABDeploy;
            var expected = salvo ? Salvo(path) : Original(path);
            if (!salvo)
                ApplyP2(path, expected, mg);
            if (mod == null)
            {
                App.AssetManager.ModifyEbx(path, expected);
                continue;
            }

            var actual = ReadEbx(mod, path);
            Need(actual.FileGuid == expected.FileGuid && actual.RootInstanceGuid == expected.RootInstanceGuid, "Identity " + path);
            var row = mod.Resources.Single(r => Eq(r.Name, path));
            using (var cas = new CasReader(new MemoryStream(mod.GetResourceData(row))))
                Need(Encode(expected).SequenceEqual(cas.Read()), "P2 bytes " + path);
            if (salvo)
                CheckSalvo(path, actual);
            else
                CheckP2(path, actual);
        }
    }

    static void CheckP2(string path, EbxAsset a)
    {
        if (path == Auto)
        {
            dynamic f = One(a, "FiringFunctionData");
            Need(f.FireLogic.RateOfFire == 1200f && f.Shot.InitialSpeed.z == 800f && f.Ammo.MagazineCapacity == 60 && f.Ammo.NumberOfMagazines == 8, "Auto readback");
            Console.WriteLine("Verified rpm " + f.FireLogic.RateOfFire + " ammo " + f.Ammo.MagazineCapacity + " x " + f.Ammo.NumberOfMagazines);
        }
        else if (path == AutoPrimary)
        {
            dynamic u = One(a, "SoldierWeaponUnlockAsset");
            Need(u.WeaponData.MagCapacity == 60 && u.WeaponData.MagCount == 8, "HUD");
        }
        else if (path == Bullet)
        {
            dynamic b = One(a, "BulletEntityData");
            dynamic p = One(a, "FloatCurve").Points;
            Need(b.InitialSpeed == 800f && b.StartDamage == 35f && b.EndDamage == 25f && b.DamageFalloffStartDistance == 20f && b.DamageFalloffEndDistance == 80f, "Auto damage");
            Need(p.Count == 10 && p[0].X == 20f && p[0].Y == 35f && p[9].X == 80f && p[9].Y == 25f, "Curve endpoints");
            for (int i = 0; i < 10; i++)
            {
                if (i > 0)
                    Need(p[i].X > p[i - 1].X && p[i].Y < p[i - 1].Y, "Curve order");
                Console.WriteLine("Point " + p[i].X + " " + p[i].Y);
            }
        }
        else if (path == Sway)
        {
            dynamic s = One(a, "GunSwayData");
            Need(s.Dispersion.Count == 24 && s.Recoil.Count == 6 && Math.Abs(s.Stand.Zoom.BaseValue.MinAngle - 0.018f) < 1e-6 && Math.Abs(s.FirstShotRecoilMultiplier - 0.135f) < 1e-6, "MG sway");
            var r = One(ReadEbx(Open(MgSound), MGRef), "GunSwayData");
            for (int i = 0; i < 24; i++)
                Need(s.Dispersion[i].MinAngle == r.Dispersion[i].MinAngle && s.Dispersion[i].MaxAngle == r.Dispersion[i].MaxAngle && s.Dispersion[i].IncreasePerShot == r.Dispersion[i].IncreasePerShot, "Spread " + i);
            for (int i = 0; i < 6; i++)
                Need(s.Recoil[i].RecoilAmplitudeMax == r.Recoil[i].RecoilAmplitudeMax && s.Recoil[i].RecoilAmplitudeIncPerShot == r.Recoil[i].RecoilAmplitudeIncPerShot && s.Recoil[i].HorizontalRecoilAmplitudeIncPerShotMin == r.Recoil[i].HorizontalRecoilAmplitudeIncPerShotMin && s.Recoil[i].HorizontalRecoilAmplitudeIncPerShotMax == r.Recoil[i].HorizontalRecoilAmplitudeIncPerShotMax, "Recoil " + i);
            Console.WriteLine("Verified MG reference, 24 dispersion / 6 recoil");
        }
    }

    const string Experiment = Mortar + "Mortar";
    static void Export()
    {
        Phase2(null);
        CheckGrenadeDefaults(null);
        No3(null);
        Club350(null);
        SupportSpot(null);
        CheckShell(null);
        Tune(null);
        var am = App.AssetManager;
        var orig = Open("BF1-Player-Elite-Menu.fbmod");
        var e = am.GetEbxEntry(U);
        var a = am.GetEbx(e);
        var F = a.FileGuid;
        var R = a.RootInstanceGuid;
        Need(R == new Guid("95bdd2de-cf36-45e1-b2f6-1dc5b8f8e632"), "Unexpected stock unlock");
        var ptr = new PointerRef(new EbxImportReference { FileGuid = F, ClassGuid = R });
        foreach (var row in orig.Resources.Where(IsAsset))
        {
            var kit = ReadEbx(orig, row.Name);
            if (Target(row.Name))
            {
                Console.WriteLine(row.Name);
                SentryOptions(ReadEbx(orig, row.Name), kit, true);
            }

            am.ModifyEbx(row.Name, kit);
        }

        var graph = am.GetEbx(am.GetEbxEntry(G));
        Identity(graph, true);
        am.ModifyEbx(G, graph);
        am.ModifyEbx(Experiment, am.GetEbx(am.GetEbxEntry(Experiment)));
        new FrostyProject().WriteToMod(Menu, new ModSettings { Title = "BF1 Player Elite Menu Sentry S1 AB", Author = "Local", Version = "3.3.0-ab.5", Category = "BF1BOT Elite Resources" }, false, CancellationToken.None);
    }

    static void CheckS1(FrostyMod mod)
    {
        var old = Open("BF1-Player-Elite-Menu.fbmod");
        var am = App.AssetManager;
        Need(mod.Resources.Count(IsAsset) == 82 && mod.Resources.Where(IsAsset).All(r => Eq(r.Name, Club) || Changes.Contains(r.Name, StringComparer.OrdinalIgnoreCase) || r.Name.Equals(Experiment, StringComparison.OrdinalIgnoreCase) || GrenadeDefaults.Contains(r.Name, StringComparer.OrdinalIgnoreCase) || r.Name.Equals(No3Weapon, StringComparison.OrdinalIgnoreCase) || r.Name.Equals(No3Round, StringComparison.OrdinalIgnoreCase) || r.Name.Equals(SpotProjectile, StringComparison.OrdinalIgnoreCase) || r.Name.Equals(Shell, StringComparison.OrdinalIgnoreCase) || FlarePaths.Contains(r.Name, StringComparer.OrdinalIgnoreCase) || r.Name.Equals(G, StringComparison.OrdinalIgnoreCase) || r.Name.StartsWith("gameplay/kits/", StringComparison.OrdinalIgnoreCase)), "Only original kits allowed");
        CheckGrenadeDefaults(mod);
        No3(mod);
        Club350(mod);
        SupportSpot(mod);
        CheckShell(mod);
        Tune(mod);
        Identity(ReadEbx(mod, G), false, mod);
        // Verify against stock and upstream inputs, without private development snapshots.
        var rows = mod.Resources.Where(IsAsset).ToDictionary(Key);
        Need(rows.Count == 82, "S1 keys");
        var extra = mod.Resources.Where(IsAsset).Single(r => r.Name.Equals(Experiment, StringComparison.OrdinalIgnoreCase));
        Need(extra.Type == ModResourceType.Ebx && !extra.AddedBundles.Any() && mod.GetResourceData(extra) != null, "Repack without new membership");
        var stockBP = am.GetEbx(am.GetEbxEntry(Experiment));
        var bp = ReadEbx(mod, Experiment);
        Need(bp.FileGuid == stockBP.FileGuid && bp.RootInstanceGuid == stockBP.RootInstanceGuid, "Mortar identity");
        using (var cas = new CasReader(new MemoryStream(mod.GetResourceData(extra))))
        {
            Need(Encode(stockBP).SequenceEqual(cas.Read()), "Stock serializer output mismatch");
        }

        Need(Encode(stockBP).SequenceEqual(Encode(bp)), "Round trip mismatch");
        dynamic deploy = bp.Objects.Single(o => o.GetType().Name == "VehicleDeployWeaponData");
        Need(deploy.UsePreview && Pointer((PointerRef)deploy.PreviewObject) == Pointer(Ref(Mortar + "Mortar_Deployed_Preview")), "Preview drift");
        dynamic vehicle = bp.Objects.Single(o => o.GetType().Name == "VehicleProjectileEntityData");
        Need(Pointer((PointerRef)vehicle.Vehicle) == Pointer(Ref(Mortar + "Mortar_Deployed")), "Vehicle drift");
        Console.WriteLine("Verified stock airburst preview and vehicle");
        Phase2(mod);
        int edits = 0;
        foreach (var r in old.Resources.Where(IsAsset))
        {
            var after = ReadEbx(mod, r.Name);
            var before = ReadEbx(old, r.Name);
            Need(before.FileGuid == after.FileGuid && before.RootInstanceGuid == after.RootInstanceGuid, "kit ID");
            if (Target(r.Name))
            {
                SentryOptions(before, after, false);
                var expected = ReadEbx(old, r.Name);
                SentryOptions(before, expected, true);
                Need(Encode(expected).SequenceEqual(Encode(after)), "Kit round trip " + r.Name);
                edits++;
                Console.WriteLine("S1 verified " + r.Name);
            }
            else
                Need(old.GetResourceData(r).SequenceEqual(mod.GetResourceData(rows[Key(r)])), "Non-sentry change");
        }

        Need(edits == 12, "Expected 12 factions");
        AuditKits(mod);
    }

    static void AuditKits(FrostyMod mod)
    {
        var am = App.AssetManager;
        var keys = mod.Resources.Where(IsAsset).Select(r => r.Name).ToArray();
        var med = Ref(Boxes[0]).External.ClassGuid;
        var alt = Plan[3].Select(p => Ref(p).External.ClassGuid).ToArray();
        var smoke = Ref("Gameplay/Gadgets/Grenades/Smoke/U_SmokeGrenade").External.ClassGuid;
        var launcher = Ref("Xpack3/Gameplay/Weapons/MartiniGrenadeLauncher/U_MartiniGrenadeLauncher").External.ClassGuid;
        var spotId = Ref(FlareBase + "U_FlareGun").External.ClassGuid;
        Need(alt.Length == 4 && alt[3] == spotId && Plan[1].Length == 7, "Flare layout");
        var ids = Plan.SelectMany(x => x).Select(Ref).ToDictionary(x => x.External.ClassGuid, x => x.External.FileGuid);
        int count = 0, total = 0, sentry = 0, slots = 0;
        foreach (var en in am.EnumerateEbx().Where(x => x.Name.StartsWith("gameplay/kits/", StringComparison.OrdinalIgnoreCase)))
        {
            var a = keys.Contains(en.Name, StringComparer.OrdinalIgnoreCase) ? ReadEbx(mod, en.Name) : am.GetEbx(en);
            count++;
            var parts = Parts(a).Select(x => Choices(x).Select(p =>
            {
                Need(p.Type == PointerRefType.External && am.GetEbxEntry(p.External.FileGuid) != null, "Unresolved " + en.Name);
                if (ids.ContainsKey(p.External.ClassGuid))
                    Need(ids[p.External.ClassGuid] == p.External.FileGuid, "Alias " + en.Name);
                return p.External.ClassGuid;
            }).ToList()).ToList();
            slots += parts.Count;
            if (!Target(en.Name))
            {
                foreach (var part in parts.Where(x => x.Contains(med)))
                    Need(!parts.Any(x => x != part && x.Intersect(alt).Any()), "False positive " + en.Name);
                continue;
            }

            sentry++;
            var pools = Plan.Select(x => parts.Single(p => p.Contains(Ref(x[0]).External.ClassGuid))).ToArray();
            int n = 0;
            foreach (var p in pools[0])
                foreach (var q in pools[1])
                    foreach (var m in pools[2])
                        foreach (var t in pools[3])
                            foreach (var h in pools[4])
                                foreach (var l in pools[5])
                                {
                                    var all = new[]
                                    {
                                        p,
                                        q,
                                        m,
                                        t,
                                        h,
                                        l
                                    };
                                    Need(m == med && alt.Contains(t) && !all.Contains(smoke) && !all.Contains(launcher), "Identity matrix");
                                    n++;
                                }

            Need(n == 1512, "Combination count");
            total += n;
        }

        Need(count == 167 && total == 18144 && sentry == 12, "Kit population");
        int transient = 0;
        for (int a = 0; a < 32; a++)
            for (int b = 0; b < 32; b++)
                for (int order = 0; order < 2; order++)
                {
                    bool m = (a & 1) != 0, t = (a & 30) != 0, prior = m && t;
                    if (order == 0)
                        m = (b & 1) != 0;
                    else
                        t = (b & 30) != 0;
                    bool mid = m && t;
                    if (order == 0)
                        t = (b & 30) != 0;
                    else
                        m = (b & 1) != 0;
                    Need((m && t) == ((b & 1) == 1 && b >= 3), "Transition");
                    if (mid != prior && mid != (m && t))
                        transient++;
                }

        Console.WriteLine("Kit audit: {0} entries, {1} slots, {2} legal candidates; 2048 transitions, {3} possible intermediate pulses before compare", count, slots, total, transient);
    }

    static void CheckVK(FrostyMod vk)
    {
        Need(vk.Resources.Count(IsAsset) == 92, "VK count");
        uint common = unchecked((uint)Frosty.Hash.Fnv1.HashString(Bundle));
        var names = new HashSet<string>(new[] { Registry, Variations, Mortar + "Mortar_HE" }, StringComparer.OrdinalIgnoreCase);
        foreach (var r in vk.Resources.Where(IsAsset))
        {
            if (vk.GetResourceData(r) != null)
                Need(r.Type == ModResourceType.Ebx && names.Remove(r.Name), "VK key " + r.Name);
            else
                Need(r.AddedBundles.Any(b => unchecked((uint)b) == common), "VK membership " + r.Name);
        }

        Need(names.Count == 0, "VK missing");
        CheckVehicle(vk, Mortar + "Mortar_HE", "Gameplay/Vehicles/GBR_VickersHMG/GBR_VickersHMG_Wheeled");
        CheckOriginalResources(vk);
        foreach (var name in new[]
        {
            Registry,
            Variations
        }

        )
        {
            bool mesh = name == Variations;
            var stock = Records(App.AssetManager.GetEbx(App.AssetManager.GetEbxEntry(name)), mesh);
            var current = Records(ReadEbx(vk, name), mesh);
            Need(stock.IsSubsetOf(current) && current.Count == stock.Count + (mesh ? 5 : 2), "VK shared " + name);
            Console.WriteLine("{0} stock {1} VK {2}", name, stock.Count, current.Count);
            foreach (var k in current.Except(stock))
                Console.WriteLine("VK addition " + k);
        }

        var am = App.AssetManager;
        dynamic o = am.GetEbx(am.GetEbxEntry(Mortar + "Mortar")).Objects.Single(x => x.GetType().Name == "VehicleProjectileEntityData");
        Need(Pointer((PointerRef)o.Vehicle) == Pointer(Ref(Mortar + "Mortar_Deployed")), "Stock airburst");
        Console.WriteLine("Mortar -> Mortar_Deployed stock");
    }

    static void VerifyInputs(string inputs)
    {
        Need(Digest("BF1-Player-Elite-Menu.fbmod") == "276C3DFB078D70C8EB32AC2B6EC49E7419EDECE423AAE661F61C63A7DABEC80B" && File.Exists(VK) && File.Exists(Map) && Digest(MgSound) == "439089E32BBB11899C8F83BDF2507765CB33A62907DCC2EAFB494E8B006391BE", "Input drift");
        var elite = Open(Menu);
        var vk = Open(VK);
        CheckVK(vk);
        var map = Open(Path.Combine(inputs, "BF1-Verdun-Frontline.fbmod"));
        var actual = ReadEbx(map, "Xpack1/Levels/MP_Verdun/Breakthrough0/Layer3_Breakthrough0_Sector3");
        float[, ] pts =
        {
            {
                179.884f,
                -322.820f,
                135.075f,
                109.259f,
                -320.457f
            },
            {
                186.406f,
                -337.926f,
                142.741f,
                108.380f,
                -335.542f
            },
            {
                178.350f,
                -371.436f,
                139.507f,
                107.373f,
                -379.094f
            },
            {
                188.502f,
                -346.178f,
                132.542f,
                108.550f,
                -343.105f
            }
        };
        int found = 0;
        foreach (dynamic obj in actual.Objects)
            if (obj.GetType().Name == "AlternateSpawnEntityData")
            {
                dynamic v = obj.Transform.trans;
                for (int i = 0; i < 4; i++)
                {
                    if (Math.Abs(v.x - pts[i, 0]) < 0.01f && Math.Abs(v.z - pts[i, 1]) < 0.01f)
                        throw new InvalidDataException("Original spawn retained");
                    if (Math.Abs(v.x - pts[i, 2]) < 0.01f && Math.Abs(v.z - pts[i, 4]) < 0.01f)
                        found |= 1 << i;
                }
            }

        if (found != 15)
            throw new InvalidDataException("Round-trip failed");
        var mg = Open(Path.Combine(inputs, MgSound));
        var records = new[]
        {
            elite,
            vk,
            map,
            mg
        }.SelectMany(x => x.Resources.Where(IsAsset)).ToArray();
        Need(records.GroupBy(Key).All(x => x.Count() == 1), "Package collision");
        Need(records.Count(r => r.Name.Equals(Experiment, StringComparison.OrdinalIgnoreCase)) == 1, "One Mortar payload required");
        CheckS1(elite);
        Need(mg.Resources.Count(IsAsset) == 6 && mg.Resources.Where(IsAsset).All(r => r.Type == ModResourceType.Ebx), "Sound mod structure");
        var unlock = ReadEbx(mg, U);
        Need(unlock.RootInstanceGuid == Ref(U).External.ClassGuid && unlock.FileGuid == Ref(U).External.FileGuid, "Sentry ID mismatch");
        var weapon = ReadEbx(mg, "Xpack2/Gameplay/Weapons/ParabellumLMG/ParabellumLMG");
        int foundMG = 0;
        foreach (dynamic obj in weapon.Objects.Where(o => o.GetType().Name == "FiringFunctionData"))
        {
            if ((int)obj.Ammo.MagazineCapacity != 1000)
                continue;
            Need((int)obj.Ammo.NumberOfMagazines == 2, "MG reserve");
            Need((float)obj.FireLogic.RateOfFire == 1200f && (float)obj.OverHeat.HeatPerBullet == 0f, "MG stats");
            foundMG++;
        }

        Need(foundMG == 1, "MG1417 branch");
        dynamic magazine = weapon.Objects.Single(o => o.GetType().Name == "WeaponMagazineModifier");
        Need((int)magazine.MagazineCapacity == 1000 && (int)magazine.NumberOfMagazines == 2, "MG1417 magazine override");
        Console.WriteLine("MG1417 WeaponMagazineModifier 1000 x 2 verified");
        foreach (var r in mg.Resources.Where(IsAsset))
        {
            var asset = ReadEbx(mg, r.Name);
            Console.WriteLine("MG verified " + r.Name + " bundles=" + r.AddedBundles.Count());
        }

        Console.WriteLine("MG1417 1200 / 1000 x 2 / 0 verified");
    }

    static IEnumerable<string> Files(string dir)
    {
        Need((File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0, "Linked directory");
        foreach (var path in Directory.EnumerateFileSystemEntries(dir))
        {
            var attr = File.GetAttributes(path);
            if ((attr & FileAttributes.ReparsePoint) != 0)
                continue;
            if ((attr & FileAttributes.Directory) != 0)
            {
                foreach (var f in Files(path))
                    yield return f;
            }
            else if (path.EndsWith(".cas", StringComparison.OrdinalIgnoreCase))
                yield return path;
        }
    }

    static void VerifyAppliedPayloads(string inputs, string destination)
    {
        var payloads = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Packages)
        {
            var m = Open(file);
            foreach (var r in m.Resources.Where(IsAsset))
            {
                var data = m.GetResourceData(r);
                if (data == null)
                    continue;
                Need(r.Type == ModResourceType.Ebx, "Non EBX payload");
                payloads.Add(r.Name, data);
            }
        }

        Need(payloads.Count == 92, "Expected 92");
        Console.WriteLine("Checking 92 EBX payloads");
        Need((File.GetAttributes(destination) & FileAttributes.ReparsePoint) == 0, "Linked deployment");
        foreach (var path in Files(Path.Combine(destination, "Patch")))
        {
            byte[] cas = File.ReadAllBytes(path);
            foreach (var asset in payloads.ToArray())
            {
                int offset = -1;
                while ((offset = Array.IndexOf(cas, asset.Value[0], offset + 1)) >= 0 && offset <= cas.Length - asset.Value.Length)
                {
                    int i = 1;
                    while (i < asset.Value.Length && cas[offset + i] == asset.Value[i])
                        i++;
                    if (i != asset.Value.Length)
                        continue;
                    Console.WriteLine("Applied payload verified: {0} in {1} at {2}", asset.Key, path.Substring(destination.Length + 1), offset);
                    payloads.Remove(asset.Key);
                    break;
                }
            }
        }

        Need(payloads.Count == 0, "Missing " + string.Join(", ", payloads.Keys));
    }
}

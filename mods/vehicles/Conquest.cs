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

sealed class BuildFourTanks : ILogger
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
            if (args.Length != 2 || !new[]
            {
                "export",
                "export-health",
                "verify",
                "variants"
            }.Contains(args[1]))
                throw new ArgumentException();
            var inputs = Path.GetFullPath(args[0]);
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
            var runner = new BuildFourTanks();
            App.Logger = runner;
            TypeLibrary.Initialize(false);
            App.PluginManager = new PluginManager(runner, PluginManagerType.ModManager);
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
                ExportFourTanks(inputs);
                return 0;
            }

            if (args[1] == "variants")
            {
                Variants(inputs, true);
                return 0;
            }

            if (args[1] == "export-health")
            {
                ExportTankHealth(inputs);
                return 0;
            }

            VerifyFourTanks(inputs);
            VerifyTankHealth(inputs);
            Variants(inputs, false);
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

    private static string Pointer(PointerRef value)
    {
        Need(value.Type != PointerRefType.Internal, "Unexpected internal pointer in shared asset");
        return value.Type == PointerRefType.External ? value.External.FileGuid + "/" + value.External.ClassGuid : value.Type.ToString();
    }

    private const string Tanker = "Gameplay/VehicleSpawnerPrefabs/SpawnerPrefab_Tanker";
    private static List<dynamic> TankPoints(EbxAsset asset, Guid tanker)
    {
        dynamic root = asset.RootObject;
        var points = new List<dynamic>();
        foreach (PointerRef pointer in root.Objects)
        {
            if (pointer.Type != PointerRefType.Internal)
                continue;
            object instance = pointer.Internal;
            if (instance == null || instance.GetType().Name != "SpatialPrefabReferenceObjectData")
                continue;
            dynamic reference = instance;
            PointerRef blueprint = reference.Blueprint;
            if (blueprint.Type == PointerRefType.External && blueprint.External.FileGuid == tanker)
                points.Add(reference);
        }

        return points;
    }

    private static object CloneData(object instance)
    {
        return typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instance, null);
    }

    private static string ObjectSignature(object obj)
    {
        return string.Join("|", obj.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(prop => prop.CanRead && prop.GetIndexParameters().Length == 0 && prop.Name != "__InstanceGuid").OrderBy(prop => prop.Name, StringComparer.Ordinal).Select(prop => prop.GetValue(obj, null)).Select(value => value is PointerRef ? (((PointerRef)value).Type == PointerRefType.External ? ((PointerRef)value).External.FileGuid.ToString() + "/" + ((PointerRef)value).External.ClassGuid : ((PointerRef)value).Type.ToString()) : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)));
    }

    const string AiMod = "BF1-MarkV-PlayerOnly-Variants.fbmod";
    static void Variants(string inputs, bool write)
    {
        var am = App.AssetManager;
        FrostyMod mod = write ? null : Open(Path.Combine(inputs, AiMod));
        var others = new[]
        {
            "BF1-Player-Elite-Menu.fbmod",
            "BF1-Vickers-and-FK96.fbmod",
            MapMod,
            TankHealthMod
        };
        var keys = new HashSet<string>(others.SelectMany(n => Open(Path.Combine(inputs, n)).Resources.Where(IsAsset)).Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
        if (!write)
            Need(mod.Resources.Count(IsAsset) == 2, "variant package must be two assets");
        foreach (string part in new[]
        {
            "Mortar",
            "AntiTank",
            "SquadSupport"
        }

        )
        {
            string name = "Gameplay/Vehicles/GBR_MarkV/Unlocks/U_GBR_MarkV_Package_" + part;
            var entry = am.GetEbxEntry(name);
            Need(entry != null && !keys.Contains(name), "missing/conflicting variant " + name);
            var asset = am.GetEbx(entry);
            object root = asset.RootObject;
            var field = root.GetType().GetProperty("AvailableForPlayer");
            Need(field.GetValue(root, null).ToString() == "UnlockAvailability_All", "unexpected default");
            if (part == "SquadSupport")
                continue;
            var human = Enum.Parse(field.PropertyType, "UnlockAvailability_HumanPlayerOnly");
            field.SetValue(root, human, null);
            if (write)
                am.ModifyEbx(name, asset);
            else
            {
                var changed = ReadEbx(mod, name);
                Need(field.GetValue(changed.RootObject, null).Equals(human) && asset.Objects.Count() == changed.Objects.Count(), "availability mismatch");
                Need(ObjectSignature(root) == ObjectSignature(changed.RootObject), "unexpected variant changes");
                Console.WriteLine("PLAYER_ONLY " + name + " " + mod.Resources.Single(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Sha1);
            }
        }

        if (write)
        {
            var p = new FrostyProject();
            p.Save(Path.Combine(inputs, Path.ChangeExtension(AiMod, ".fbproject")));
            p.WriteToMod(Path.Combine(inputs, AiMod), new ModSettings { Title = "Mark V - Squad Support AI test", Author = "Local offline", Version = "1.0", Category = "Gameplay", Description = "Mark V alternate packages marked HumanPlayerOnly" }, false, CancellationToken.None);
        }
    }

    const string MapMod = "BF1-Conquest-2T-5s.fbmod";
    const int Limit = unchecked((int)0xbdc6bc64), Seconds = unchecked((int)0xbdc6bc63), Delay = unchecked((int)0xcf04cd4b);
    const int Team = 0x7c885558, Channel = 0x2e0c36fd;
    // Map, then per team the stock HQ instance identifiers (little endian), then candidate positions.
    static string[] plans =
    {
        "mp_amiens 1d573eec,daebb553 237,64.2,161;244,64.2,171 237d0b0e,8062393f -307,65.9,-93;-284,65.9,-92",
        "mp_chateau 5e503e5c,e1ce6024 365,107.5,711;374,107.2,699 81c3b411,cba7be64 -204,84,191;-216,83.2,166",
        "mp_desert 2f9f42f3,ed4d05d2 -532.05,123.47,31.55;-503.66,125.51,72.75 8af25971,fef364e4 331,137,-510;310,139.5,-538",
        "mp_faofortress a63b8247 -253,72.6,481;-231,72.6,481;-242,72.5,495 501993b2 2,73,-401;24,73,-401;13,73,-415",
        "mp_italiancoast 007a4930,d2bed22b -26,124.3,467;-10,121.6,456 34609fdb,abd7b10e -109,68,-427;-128,68.3,-434",
        "mp_mountainfort 94e01484,c18822c5 518,279,344;508,280,349 4a2ffdb8,d9832a7d -219.5,312.2,-119;-237,315,-118",
        "mp_scar 141ad3c8,4529ef2e 99,130.6,-414;125,130.6,-394 5d3f048c,e60189f3 -512,114.1,153;-478,117,135",
        "mp_suez a71860f9 -302,52,327;-281,52,333;-295,52,343 c9ed1bcf 50,56,-281;72,56,-285;58,56,-296",
        "mp_giant 2256ae38,e735c4c6 -417,139.7,-199;-402,137,-186 8517de84,f8d40fc6 76,114,664;86,114,682",
        "mp_shoveltown 6590e9bc 309,136.6,-164;297,136.6,-164;333,136.6,-164 36945245 749,141.3,-196;761,141.3,-196;725,141.3,-196",
        "mp_trench f48cf30f 225,110.2,125;246,110.2,127;234,110.2,139 3d868e6c 235,116.6,-426;251,116.6,-442;233,116.6,-444",
        "mp_fields 4f1ec96e,98f5324f 268,102.8,590;234,105,605 238cfa87,bc57b0e0 175,71.8,161;167,71.8,153",
        "mp_graveyard 552cd8b8,686d4b42 229,30.3,337;202,30.3,370 7eeec871,e8c207d2 -127.5,38.2,-164;-129,38.7,-156"
    };
    static Guid Id(dynamic p)
    {
        return ((AssetClassGuid)p.GetInstanceGuid()).ExportedGuid;
    }

    static string Tag(Guid g)
    {
        return BitConverter.ToString(g.ToByteArray(), 0, 4).Replace("-", "").ToLowerInvariant();
    }

    static IEnumerable<dynamic> Rows(object x)
    {
        return ((System.Collections.IEnumerable)x).Cast<dynamic>();
    }

    static bool Is(object value, Guid file, Guid id)
    {
        PointerRef p = (PointerRef)value;
        return p.Type == PointerRefType.External && p.External.FileGuid == file && p.External.ClassGuid == id;
    }

    static string Hex(int x)
    {
        return "0x" + x.ToString("x8");
    }

    static void ProcessMaps(string inputs, FrostyMod package)
    {
        bool writing = package == null;
        var m = App.AssetManager;
        Guid tanker = m.GetEbxEntry(Tanker).Guid;
        var all = m.EnumerateEbx().Where(x => x.Name.ToLowerInvariant().EndsWith("/conquest0")).ToList();
        var unique = new HashSet<uint>();
        var resources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int mi = 0; mi < plans.Length; mi++)
        {
            string[] spec = plans[mi].Split(' ');
            string name = all.Single(a => a.Name.ToLowerInvariant().EndsWith("/" + spec[0] + "/conquest0")).Name.ToLowerInvariant();
            string reg = name + "_networkregistry_win32";
            Console.WriteLine("Processing " + name);
            Func<string, EbxAsset> stock = n => m.GetEbx(m.GetEbxEntry(n), false);
            Func<string, EbxAsset> get = n =>
            {
                resources.Add(n);
                return writing ? m.GetEbx(m.GetEbxEntry(n)) : ReadEbx(package, n);
            };
            bool expand = !spec[1].Contains(",");
            Need(expand == !spec[3].Contains(","), "asymmetric");
            var level = get(name);
            var registry = expand ? get(reg) : stock(reg);
            dynamic root = level.RootObject, rr = registry.RootObject;
            var props = Rows((object)root.PropertyConnections).ToList();
            var links = Rows((object)root.LinkConnections).ToList();
            dynamic template = props.First(c => ((PointerRef)c.Source).Type == PointerRefType.Internal && ((PointerRef)c.Source).Internal.GetType().Name == "InterfaceDescriptorData");
            dynamic desc = ((PointerRef)template.Source).Internal;
            var fields = Rows((object)desc.Fields).ToList();
            foreach (int key in new[]
            {
                Limit,
                Seconds
            }

            )
            {
                string val = key == Limit ? "Int32 2" : "Float32 5";
                if (writing)
                {
                    Need(!fields.Any(f => (int)f.Id == key), "field collision");
                    dynamic field = CloneData((object)(fields.FirstOrDefault(f => f.Value.ToString().StartsWith(key == Limit ? "Int32 " : "Float32 ")) ?? fields.First()));
                    field.Id = key;
                    field.Name = new CString(Hex(key));
                    field.Value = new CString(val);
                    desc.Fields.Add(field);
                }
                else
                    Need(fields.Single(f => (int)f.Id == key).Value.ToString() == val, "value mismatch");
            }

            int total = 0, added = 0;
            for (int side = 1; side <= 2; side++)
            {
                string layer = name + "/layer" + (side + 1) + "_conquest0_team" + side;
                Guid file = m.GetEbxEntry(layer).Guid;
                var asset = expand ? get(layer) : stock(layer);
                dynamic world = asset.RootObject;
                var pts = TankPoints(asset, tanker);
                string[] donors = spec[side * 2 - 1].Split(','), sites = spec[side * 2].Split(';');
                sites = sites.Take(2 - donors.Length).ToArray();
                foreach (string tag in donors)
                    Need(pts.Count(p => Tag(Id(p)) == tag) == 1, "HQ missing");
                Need(donors.Length + sites.Length == 2, "HQ count");
                int teamField = (int)fields.First(f => f.Value.ToString() == "TeamId Team" + side).Id;
                int cap = side == 1 ? 0x2f6cbdb5 : 0x2f6cbdb6;
                for (int j = 0; j < sites.Length; j++)
                {
                    dynamic donor = pts.Single(p => Tag(Id(p)) == donors[j % donors.Length]);
                    Guid orig = Id(donor);
                    Guid id = new Guid(0x43b50000 + 256 * mi + 16 * side + j, 0x1369, 0x4656, 0xa3, 0xbc, 0xab, 0xd1, 0x30, 0x81, 0x63, 0x04);
                    var target = new PointerRef(new EbxImportReference { FileGuid = file, ClassGuid = id });
                    uint low = BitConverter.ToUInt32(id.ToByteArray(), 0) & 0xffffffu;
                    Need(unique.Add(low), "duplicate id");
                    dynamic link = links.Single(c => Is((object)c.Target, file, orig) && (int)c.TargetFieldId == Channel);
                    float[] xyz = sites[j].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    if (writing)
                    {
                        dynamic copy = CloneData((object)donor);
                        dynamic pose = CloneData((object)donor.BlueprintTransform);
                        dynamic pos = CloneData((object)pose.trans);
                        pos.x = xyz[0];
                        pos.y = xyz[1];
                        pos.z = xyz[2];
                        pose.trans = pos;
                        copy.BlueprintTransform = pose;
                        copy.SetInstanceGuid(new AssetClassGuid(id, -1));
                        copy.Flags = ((uint)donor.Flags & 0xff000000u) | low;
                        asset.AddObject((object)copy, false);
                        world.Objects.Add(new PointerRef((object)copy));
                        pts.Add(copy);
                        rr.Objects.Add(target);
                        dynamic binding = CloneData((object)link);
                        binding.Target = target;
                        root.LinkConnections.Add(binding);
                        dynamic tc = CloneData((object)template);
                        tc.SourceFieldId = teamField;
                        tc.SourceField = new CString(Hex(teamField));
                        tc.Target = target;
                        tc.TargetFieldId = Team;
                        tc.TargetField = new CString(Hex(Team));
                        root.PropertyConnections.Add(tc);
                    }
                    else
                    {
                        dynamic p = pts.Single(o => Id(o) == id);
                        dynamic pos = p.BlueprintTransform.trans;
                        Need(pos.x == xyz[0] && pos.y == xyz[1] && pos.z == xyz[2] && ((uint)p.Flags & 0xffffffu) == low, "placement mismatch");
                        Need(Rows((object)world.Objects).Count(v => ((PointerRef)v).Internal != null && ((PointerRef)v).Internal.GetType().Name == "SpatialPrefabReferenceObjectData" && ((uint)((dynamic)((PointerRef)v).Internal).Flags & 0xffffffu) == low) == 1, "flags clash");
                        Need(links.Count(c => Is((object)c.Target, file, id) && (int)c.TargetFieldId == Channel && ((PointerRef)c.Source).Equals((PointerRef)link.Source)) == 1, "HQ link");
                        Need(props.Count(c => Is((object)c.Target, file, id) && (int)c.TargetFieldId == Team && (int)c.SourceFieldId == teamField) == 1, "wrong team");
                        foreach (dynamic other in pts.Where(o => Id(o) != id))
                        {
                            dynamic b = other.BlueprintTransform.trans;
                            double dx = pos.x - b.x, dz = pos.z - b.z;
                            Need(dx * dx + dz * dz >= 36, "placement spacing");
                        }
                    }

                    added++;
                }

                foreach (dynamic p in pts)
                {
                    Guid id = Id(p);
                    if (!writing)
                        Need(Rows((object)rr.Objects).Count(x => Is((object)x, file, id)) == 1, "registry " + id);
                    foreach (int dest in new[]
                    {
                        cap,
                        Delay
                    }

                    )
                    {
                        int src = dest == Delay ? Seconds : Limit;
                        var existing = props.Where(c => Is((object)c.Target, file, id) && (int)c.TargetFieldId == dest).ToList();
                        if (writing)
                        {
                            Need(existing.Count <= 1, "multiple overrides");
                            dynamic c = existing.Count == 1 ? existing[0] : CloneData((object)template);
                            c.Source = template.Source;
                            c.SourceFieldId = src;
                            c.SourceField = new CString(Hex(src));
                            c.Target = new PointerRef(new EbxImportReference { FileGuid = file, ClassGuid = id });
                            c.TargetFieldId = dest;
                            c.TargetField = new CString(Hex(dest));
                            if (existing.Count == 0)
                                root.PropertyConnections.Add(c);
                        }
                        else
                            Need(existing.Count == 1 && (int)existing[0].SourceFieldId == src && ReferenceEquals(((PointerRef)existing[0].Source).Internal, (object)desc), "cap/delay binding");
                    }
                }

                if (writing)
                {
                    if (expand)
                    {
                        m.ModifyEbx(layer, asset);
                        registry.AddDependency(file);
                        level.AddDependency(file);
                    }
                }
                else
                {
                    var baseline = stock(layer);
                    Need(asset.Objects.Count() == baseline.Objects.Count() + sites.Length, "layer count");
                    foreach (dynamic p in TankPoints(baseline, tanker))
                        Need(ObjectSignature((object)p) == ObjectSignature(asset.GetObject(Id(p))), "changed original");
                    Console.WriteLine("CHECK {0} team={1} HQ=2 added={2} all={3} cap=2 delay=5", spec[0], side, sites.Length, pts.Count);
                }

                total += pts.Count;
            }

            if (writing)
            {
                if (expand)
                    m.ModifyEbx(reg, registry);
                m.ModifyEbx(name, level);
            }
            else
            {
                dynamic before = stock(name).RootObject;
                dynamic origReg = stock(reg).RootObject;
                Need(rr.Objects.Count == origReg.Objects.Count + added && root.LinkConnections.Count == before.LinkConnections.Count + added && root.EventConnections.Count == before.EventConnections.Count, "logic changes");
                Need(props.Count(c => (int)c.SourceFieldId == Limit) == total && props.Count(c => (int)c.SourceFieldId == Seconds) == total, "binding counts");
            }
        }

        if (!writing)
        {
            var rows = package.Resources.Where(IsAsset).ToArray();
            Need(rows.Length == 25 && resources.SetEquals(rows.Select(r => r.Name)), "map resource set");
            foreach (string file in new[]
            {
                "BF1-Player-Elite-Menu.fbmod",
                "BF1-Vickers-and-FK96.fbmod"
            }

            )
                Need(!Open(Path.Combine(inputs, file)).Resources.Any(r => IsAsset(r) && resources.Contains(r.Name)), "overlap");
        }
    }

    static void ExportFourTanks(string inputs)
    {
        ProcessMaps(inputs, null);
        var project = new FrostyProject();
        project.Save(Path.Combine(inputs, Path.ChangeExtension(MapMod, ".fbproject")));
        project.WriteToMod(Path.Combine(inputs, MapMod), new ModSettings { Title = "Conquest 2 Tanks - 13 maps", Author = "Local offline", Version = "1.2", Category = "Gameplay", Description = "2 HQ tank slots per team, 5 second delay" }, false, CancellationToken.None);
    }

    static void VerifyFourTanks(string inputs)
    {
        ProcessMaps(inputs, Open(Path.Combine(inputs, MapMod)));
    }

    private static string PointerSignature(PointerRef pointer)
    {
        if (pointer.Type == PointerRefType.External)
            return pointer.External.FileGuid + "/" + pointer.External.ClassGuid;
        if (pointer.Type == PointerRefType.Internal)
        {
            object node = pointer.Internal;
            var id = (AssetClassGuid)((dynamic)node).GetInstanceGuid();
            // Internal EBX object indices can change when Frosty reserializes the graph.
            if (id.ExportedGuid != Guid.Empty)
                return node.GetType().Name + "/" + id.ExportedGuid;
            if (node.GetType().Name == "InterfaceDescriptorData")
            {
                var fields = ((System.Collections.IEnumerable)((dynamic)node).Fields).Cast<dynamic>();
                return "InterfaceDescriptorData/" + string.Join(",", fields.Where(field => (int)field.Id != Seconds && (int)field.Id != Limit).Select(field => (string)field.Name.ToString() + "=" + Convert.ToString((object)field.Value, System.Globalization.CultureInfo.InvariantCulture)));
            }

            return node.GetType().Name + "/" + ObjectSignature(node);
        }

        return pointer.Type.ToString();
    }

    private const string TankHealthMod = "BF1-Tanks-MaxHealth-x10.fbmod";
    private const float TankHealthMultiplier = 10.0f;
    private static readonly string[] TankHealthAssets =
    {
        "Gameplay/Vehicles/GER_A7V/GER_A7V",
        "Gameplay/Vehicles/FRA_Renault-FT17/FRA_Renault-FT17",
        "Gameplay/Vehicles/GBR_MarkV/GBR_MarkV",
        "Xpack1/Gameplay/Vehicles/FRA_Saint-Chamond/FRA_Saint-Chamond",
        "Xpack1/Gameplay/Vehicles/FRA_Char_2c/FRA_Char-2C"
    };
    private static readonly string[] HealthZones =
    {
        "FrontHealthZone",
        "RearHealthZone",
        "LeftHealthZone",
        "RightHealthZone",
        "TopHealthZone"
    };
    private static object TankVehicleObject(EbxAsset asset)
    {
        return asset.Objects.Single(obj => obj.GetType().Name == "VehicleEntityData");
    }

    private static void ExportTankHealth(string inputs)
    {
        var manager = App.AssetManager;
        foreach (string name in TankHealthAssets)
        {
            var entry = manager.GetEbxEntry(name);
            Need(entry != null, "Tank asset missing: " + name);
            var asset = manager.GetEbx(entry);
            object vehicle = TankVehicleObject(asset);
            int updated = 0;
            foreach (string property in HealthZones)
            {
                var field = vehicle.GetType().GetProperty(property);
                var zone = field.GetValue(vehicle, null);
                var maximum = zone.GetType().GetProperty("MaxHealth");
                float stock = Convert.ToSingle(maximum.GetValue(zone, null));
                if (stock <= 0)
                    continue;
                maximum.SetValue(zone, stock * TankHealthMultiplier, null);
                field.SetValue(vehicle, zone, null);
                updated++;
            }

            Need(updated == 4, "Unexpected active tank health-zone count for " + name);
            manager.ModifyEbx(name, asset);
        }

        var project = new FrostyProject();
        project.Save(Path.Combine(inputs, Path.ChangeExtension(TankHealthMod, ".fbproject")));
        project.WriteToMod(Path.Combine(inputs, TankHealthMod), new ModSettings { Title = "BF1 Tanks - 10x Maximum Health", Author = "Local BF1 offline build", Version = "1.0", Category = "Gameplay", Description = "Maximum hull health only for four deployment tank types and the Char 2C." }, false, CancellationToken.None);
    }

    private static string TankValueSignature(object value, string exclude = "")
    {
        if (value == null)
            return "";
        return string.Join("|", value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.Name != exclude && p.Name != "__InstanceGuid").OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Name + "=" + FormatTankValue(p.GetValue(value, null))));
    }

    private static string FormatTankValue(object value)
    {
        if (value is PointerRef)
            return PointerSignature((PointerRef)value);
        if (value is System.Collections.IList)
            return string.Join(",", ((System.Collections.IList)value).Cast<object>().Select(FormatTankValue));
        if (value != null && value.GetType().Name == "VehicleHealthZoneData")
            return TankValueSignature(value, "MaxHealth");
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void VerifyTankHealth(string inputs)
    {
        var manager = App.AssetManager;
        var health = Open(Path.Combine(inputs, TankHealthMod));
        var rows = health.Resources.Where(IsAsset).ToArray();
        var prior = new HashSet<string>(new[] { "BF1-Player-Elite-Menu.fbmod", "BF1-Vickers-and-FK96.fbmod", MapMod }.SelectMany(name => Open(Path.Combine(inputs, name)).Resources.Where(IsAsset).Select(Key)), StringComparer.OrdinalIgnoreCase);
        Need(rows.Length == TankHealthAssets.Length && rows.All(row => row.Type == ModResourceType.Ebx && TankHealthAssets.Contains(row.Name, StringComparer.OrdinalIgnoreCase) && !prior.Contains(Key(row))), "Health package contains an unexpected or overlapping asset.");
        foreach (string name in TankHealthAssets)
        {
            var row = rows.Single(record => name.Equals(record.Name, StringComparison.OrdinalIgnoreCase));
            var stock = manager.GetEbx(manager.GetEbxEntry(name), false);
            using (var cas = new CasReader(new MemoryStream(health.GetResourceData(row))))
            using (var reader = EbxReader.CreateReader(new MemoryStream(cas.Read()), App.FileSystem))
            {
                var modified = reader.ReadAsset<EbxAsset>();
                Need(stock.Objects.Count() == modified.Objects.Count(), "Unexpected tank object count change.");
                object before = TankVehicleObject(stock);
                object after = TankVehicleObject(modified);
                Need(TankValueSignature(before) == TankValueSignature(after), "Tank properties other than MaxHealth changed: " + name);
                foreach (string zone in HealthZones)
                {
                    var prop = before.GetType().GetProperty(zone);
                    object a = prop.GetValue(before, null);
                    object b = prop.GetValue(after, null);
                    var maximum = a.GetType().GetProperty("MaxHealth");
                    float old = Convert.ToSingle(maximum.GetValue(a, null));
                    float hp = Convert.ToSingle(maximum.GetValue(b, null));
                    Need(hp == (old > 0 ? old * TankHealthMultiplier : old), "Unexpected maximum health value in " + name + " " + zone);
                    Console.WriteLine("TANK_HEALTH asset={0} zone={1} before={2} after={3} sha1={4}", name, zone, old, hp, row.Sha1);
                }
            }
        }
    }
}

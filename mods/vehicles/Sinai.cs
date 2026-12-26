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

sealed class BuildSinaiTanks : ILogger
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
            var runner = new BuildSinaiTanks();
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
                ExportSinaiTanks(inputs);
                return 0;
            }

            if (args[1] == "export-health")
            {
                ExportTankHealth(inputs);
                return 0;
            }

            VerifySinaiTanks(inputs);
            VerifyTankHealth(inputs);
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

    private const string ConquestLogic = "levels/mp/mp_desert/conquest0";
    private const string NetworkRegistry = "levels/mp/mp_desert/conquest0_networkregistry_win32";
    private const string MapMod = "BF1-Sinai-Conquest-Extra-Tanks.fbmod";
    private const string Tanker = "Gameplay/VehicleSpawnerPrefabs/SpawnerPrefab_Tanker";
    private static readonly string[] TeamLayers =
    {
        "levels/mp/mp_desert/conquest0/layer2_conquest0_team1",
        "levels/mp/mp_desert/conquest0/layer3_conquest0_team2"
    };
    private static readonly Guid[] AdditionalGuids =
    {
        new Guid("34a8d6b4-04d9-4a1f-93a9-38b97c9e3e71"),
        new Guid("c257e95c-13c0-4c68-a9f5-423de723c56d")
    };
    private const int TanksPerTeam = 12;
    private const int AddedPerTeam = TanksPerTeam - 2;
    // Candidate positions require a live clearance and terrain check.
    private static readonly float[,, ] ExtraPositions =
    {
        {
            {
                -560.06f,
                121.66f,
                103.52f
            },
            {
                -581,
                121,
                101
            },
            {
                -599,
                119.5f,
                94
            },
            {
                -577,
                121,
                87
            },
            {
                -503.66f,
                125.51f,
                72.75f
            },
            {
                -532.05f,
                123.47f,
                31.55f
            },
            {
                -513.08f,
                124.91f,
                13.15f
            },
            {
                -551,
                122,
                50
            },
            {
                -569,
                121,
                63
            },
            {
                -583,
                120.6f,
                76
            }
        },
        {
            {
                342,
                134.6f,
                -530
            },
            {
                320,
                138.3f,
                -530
            },
            {
                310,
                139.5f,
                -538
            },
            {
                331,
                137,
                -510
            },
            {
                345,
                135,
                -514
            },
            {
                290,
                141.6f,
                -521
            },
            {
                278,
                142.5f,
                -520
            },
            {
                268,
                142.3f,
                -531
            },
            {
                285,
                142,
                -505
            },
            {
                299,
                141,
                -504
            }
        }
    };
    private static Guid PointId(int team, int index)
    {
        if (index == 0)
            return AdditionalGuids[team];
        return new Guid(0x35af8000 + 0x100 * team + index, 0x5623, 0x4c46, 0x82, 0x2a, 0x1a, 0x10, 0xea, 0x7b, 0x65, 0x91);
    }

    private static IEnumerable<Guid> PointIds(int team)
    {
        return Enumerable.Range(0, AddedPerTeam).Select(index => PointId(team, index));
    }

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

    private static void ExportSinaiTanks(string inputs)
    {
        var manager = App.AssetManager;
        Guid tanker = manager.GetEbxEntry(Tanker).Guid;
        for (int team = 0; team < TeamLayers.Length; team++)
        {
            string name = TeamLayers[team];
            var asset = manager.GetEbx(manager.GetEbxEntry(name));
            var stock = TankPoints(asset, tanker).OrderBy(point => (team == 0 ? 1 : -1) * (float)point.BlueprintTransform.trans.x).ToList();
            Need(stock.Count == 4, "Expected exactly two stock tank placements in " + name);
            dynamic firstPosition = stock[0].BlueprintTransform.trans;
            dynamic root = asset.RootObject;
            for (int index = 0; index < AddedPerTeam; index++)
            {
                Guid id = PointId(team, index);
                Guid origin = index < 5 ? DonorPointIds[team] : new Guid(team == 0 ? "f3429f2f-4754-48d5-853f-e0a4b581b6a0" : "e464f3fe-0832-458d-abca-3935528928d7");
                dynamic source = asset.GetObject(origin);
                dynamic added = CloneData((object)source);
                dynamic transform = CloneData((object)source.BlueprintTransform);
                dynamic position = CloneData((object)transform.trans);
                position.x = ExtraPositions[team, index, 0];
                position.y = ExtraPositions[team, index, 1];
                position.z = ExtraPositions[team, index, 2];
                transform.trans = position;
                added.BlueprintTransform = transform;
                added.SetInstanceGuid(new AssetClassGuid(id, -1));
                uint guidBits = BitConverter.ToUInt32(id.ToByteArray(), 0) & 0x00ffffffu;
                added.Flags = ((uint)source.Flags & 0xff000000u) | guidBits;
                asset.AddObject((object)added, false);
                root.Objects.Add(new PointerRef((object)added));
                Console.WriteLine("PLACEMENT team={0} guid={1} position=({2:F2}, {3:F2}, {4:F2})", team + 1, id, (float)position.x, (float)position.y, (float)position.z);
            }

            manager.ModifyEbx(name, asset);
        }

        var registryEntry = manager.GetEbxEntry(NetworkRegistry);
        var registryAsset = manager.GetEbx(registryEntry);
        dynamic registry = registryAsset.RootObject;
        for (int team = 0; team < TeamLayers.Length; team++)
        {
            var layer = manager.GetEbxEntry(TeamLayers[team]);
            foreach (Guid pointId in PointIds(team))
                registry.Objects.Add(new PointerRef(new EbxImportReference { FileGuid = layer.Guid, ClassGuid = pointId }));
            registryAsset.AddDependency(layer.Guid);
        }

        manager.ModifyEbx(NetworkRegistry, registryAsset);
        ExportConquestConnections(manager);
        var project = new FrostyProject();
        project.Save(Path.Combine(inputs, Path.ChangeExtension(MapMod, ".fbproject")));
        project.WriteToMod(Path.Combine(inputs, MapMod), new ModSettings { Title = "Sinai Desert Conquest - Extra Tanks", Author = "Local BF1 offline build", Version = "1.5", Category = "Gameplay", Description = "Twelve stock tank deployment points per team with a 15-second tank respawn input in Sinai Desert Conquest." }, false, CancellationToken.None);
    }

    private static string ObjectSignature(object obj)
    {
        return string.Join("|", obj.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(prop => prop.CanRead && prop.GetIndexParameters().Length == 0 && prop.Name != "__InstanceGuid").OrderBy(prop => prop.Name, StringComparer.Ordinal).Select(prop => prop.GetValue(obj, null)).Select(value => value is PointerRef ? (((PointerRef)value).Type == PointerRefType.External ? ((PointerRef)value).External.FileGuid.ToString() + "/" + ((PointerRef)value).External.ClassGuid : ((PointerRef)value).Type.ToString()) : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static void VerifySinaiTanks(string inputs)
    {
        var manager = App.AssetManager;
        Guid tanker = manager.GetEbxEntry(Tanker).Guid;
        var map = Open(Path.Combine(inputs, MapMod));
        var sourceFiles = new[]
        {
            "BF1-Player-Elite-Menu.fbmod",
            "BF1-Vickers-and-FK96.fbmod"
        };
        var priorKeys = new HashSet<string>(sourceFiles.SelectMany(name => Open(Path.Combine(inputs, name)).Resources.Where(IsAsset).Select(Key)), StringComparer.OrdinalIgnoreCase);
        var resources = map.Resources.Where(IsAsset).ToArray();
        var expectedResources = TeamLayers.Concat(new[] { NetworkRegistry, ConquestLogic }).ToArray();
        Need(resources.Length == 4 && resources.All(row => row.Type == ModResourceType.Ebx && expectedResources.Contains(row.Name, StringComparer.OrdinalIgnoreCase) && !priorKeys.Contains(Key(row))), "The map mod must contain exactly four EBX resources with no cross-mod asset collision.");
        VerifyConquestConnections(manager, map, resources.Single(row => row.Name.Equals(ConquestLogic, StringComparison.OrdinalIgnoreCase)));
        var registryEntry = manager.GetEbxEntry(NetworkRegistry);
        var stockRegistry = manager.GetEbx(registryEntry, false);
        var registryRow = resources.Single(row => row.Name.Equals(NetworkRegistry, StringComparison.OrdinalIgnoreCase));
        EbxAsset editedRegistry;
        using (var cas = new CasReader(new MemoryStream(map.GetResourceData(registryRow))))
        using (var reader = EbxReader.CreateReader(new MemoryStream(cas.Read()), App.FileSystem))
            editedRegistry = reader.ReadAsset<EbxAsset>();
        var stockImports = ((IEnumerable<PointerRef>)((dynamic)stockRegistry.RootObject).Objects).ToArray();
        var currentImports = ((IEnumerable<PointerRef>)((dynamic)editedRegistry.RootObject).Objects).ToArray();
        Need(currentImports.Length == stockImports.Length + 2 * AddedPerTeam && stockImports.Zip(currentImports, (before, after) => before.Type == after.Type && before.Type == PointerRefType.External && before.External.FileGuid == after.External.FileGuid && before.External.ClassGuid == after.External.ClassGuid).All(match => match), "Preexisting registry imports changed or appended import count is incorrect.");
        Console.WriteLine("REGISTRY {0} stock={1} exported={2} sha1={3}", NetworkRegistry, stockImports.Length, currentImports.Length, registryRow.Sha1);
        for (int team = 0; team < TeamLayers.Length; team++)
        {
            string name = TeamLayers[team];
            var row = resources.Single(asset => name.Equals(asset.Name, StringComparison.OrdinalIgnoreCase));
            using (var cas = new CasReader(new MemoryStream(map.GetResourceData(row))))
            using (var reader = EbxReader.CreateReader(new MemoryStream(cas.Read()), App.FileSystem))
            {
                var exported = reader.ReadAsset<EbxAsset>();
                var stock = manager.GetEbx(manager.GetEbxEntry(name), false);
                var stockObjects = stock.Objects.ToArray();
                var current = exported.Objects.ToArray();
                Need(current.Length == stockObjects.Length + AddedPerTeam, "Object count mismatch in " + name);
                var originalPoints = TankPoints(stock, tanker);
                var newPoints = TankPoints(exported, tanker);
                Need(originalPoints.Count == 4 && newPoints.Count == TanksPerTeam + 2, "Tank count mismatch in " + name);
                Guid layerGuid = manager.GetEbxEntry(name).Guid;
                foreach (dynamic point in newPoints)
                {
                    Guid id = ((AssetClassGuid)point.GetInstanceGuid()).ExportedGuid;
                    int[] slots = Enumerable.Range(0, currentImports.Length).Where(index => currentImports[index].Type == PointerRefType.External && currentImports[index].External.FileGuid == layerGuid && currentImports[index].External.ClassGuid == id).ToArray();
                    Need(slots.Length == 1, "Expected one network registration for " + id);
                    Console.WriteLine("TANK team={0} placement={1} slot_index={2} added={3} layer_sha1={4}", team + 1, id, slots[0], PointIds(team).Contains(id), row.Sha1);
                }

                foreach (dynamic oldPoint in originalPoints)
                {
                    AssetClassGuid oid = oldPoint.GetInstanceGuid();
                    object kept = exported.GetObject(oid.ExportedGuid);
                    Need(kept != null && StringComparer.Ordinal.Equals(ObjectSignature((object)oldPoint), ObjectSignature(kept)), "Original point changed in " + name + "\nOLD " + ObjectSignature((object)oldPoint) + "\nNEW " + (kept == null ? "missing" : ObjectSignature(kept)));
                }

                var stockPrefab = originalPoints.OrderBy(p => (team == 0 ? 1 : -1) * (float)p.BlueprintTransform.trans.x).Last();
                var prefabReferences = ((IEnumerable<PointerRef>)((dynamic)exported.RootObject).Objects).Select(pointer => pointer.Internal).Where(obj => obj != null && obj.GetType().Name == "SpatialPrefabReferenceObjectData").Select(obj => ((uint)((dynamic)obj).Flags) & 0x00ffffffu).ToArray();
                foreach (Guid id in PointIds(team))
                {
                    object added = exported.GetObject(id);
                    Need(added != null && newPoints.Any(point => ReferenceEquals(point, added)), "Added point is missing: " + id);
                    uint flags = (uint)((dynamic)added).Flags;
                    uint low = BitConverter.ToUInt32(id.ToByteArray(), 0) & 0x00ffffffu;
                    Need((flags & 0x00ffffffu) == low && (flags & 0xff000000u) == ((uint)((dynamic)stock.GetObject(Array.IndexOf(PointIds(team).ToArray(), id) < 5 ? DonorPointIds[team] : new Guid(team == 0 ? "f3429f2f-4754-48d5-853f-e0a4b581b6a0" : "e464f3fe-0832-458d-abca-3935528928d7"))).Flags & 0xff000000u) && prefabReferences.Count(value => value == low) == 1, "Added point has inconsistent or duplicate placement ID: " + id);
                    dynamic position = ((dynamic)added).BlueprintTransform.trans;
                    Console.WriteLine("PLACEMENT team={0} guid={1} position=({2:F2}, {3:F2}, {4:F2})", team + 1, id, (float)position.x, (float)position.y, (float)position.z);
                }

                for (int i = 0; i < newPoints.Count; i++)
                    for (int j = i + 1; j < newPoints.Count; j++)
                    {
                        dynamic p1 = newPoints[i].BlueprintTransform.trans;
                        dynamic p2 = newPoints[j].BlueprintTransform.trans;
                        double dx = (float)p1.x - (float)p2.x;
                        double dz = (float)p1.z - (float)p2.z;
                        Need(dx * dx + dz * dz >= 36.0, "Expected at least six metres between tank placements in " + name);
                    }

                var originalRoot = (IEnumerable<PointerRef>)((dynamic)stock.RootObject).Objects;
                var resultRoot = (IEnumerable<PointerRef>)((dynamic)exported.RootObject).Objects;
                Need(resultRoot.Count() == originalRoot.Count() + AddedPerTeam && originalRoot.Zip(resultRoot, (before, after) => ObjectSignature(before.Internal) == ObjectSignature(after.Internal)).All(match => match), "A preexisting top-level object changed in " + name);
                Console.WriteLine("Re-read: {0}, stock objects preserved, {1} tank placements", name, newPoints.Count);
            }
        }
    }

    private static readonly Guid[] DonorPointIds =
    {
        new Guid("d2054ded-a2fc-41d5-8983-2dc882eccddd"),
        new Guid("7159f28a-87ab-41fc-84b7-c6a2f3685696")
    };
    private static bool Targets(PointerRef target, Guid layer, Guid point)
    {
        return target.Type == PointerRefType.External && target.External.FileGuid == layer && target.External.ClassGuid == point;
    }

    private static void ExportConquestConnections(AssetManager manager)
    {
        var entry = manager.GetEbxEntry(ConquestLogic);
        var level = manager.GetEbx(entry);
        dynamic root = level.RootObject;
        for (int team = 0; team < TeamLayers.Length; team++)
        {
            Guid layer = manager.GetEbxEntry(TeamLayers[team]).Guid;
            Guid donor = DonorPointIds[team];
            var props = ((System.Collections.IEnumerable)root.PropertyConnections).Cast<dynamic>().Where(connection => Targets((PointerRef)connection.Target, layer, donor) && ((PointerRef)connection.Source).Type == PointerRefType.Internal).ToArray();
            var links = ((System.Collections.IEnumerable)root.LinkConnections).Cast<dynamic>().Where(connection => Targets((PointerRef)connection.Target, layer, donor)).ToArray();
            Need(props.Length == 2 && links.Length == 1, "Unexpected donor connection count.");
            foreach (Guid pointId in PointIds(team))
            {
                var target = new PointerRef(new EbxImportReference { FileGuid = layer, ClassGuid = pointId });
                foreach (dynamic connection in props)
                {
                    dynamic copy = CloneData((object)connection);
                    copy.Target = target;
                    root.PropertyConnections.Add(copy);
                }

                foreach (dynamic connection in links)
                {
                    dynamic copy = CloneData((object)connection);
                    copy.Target = target;
                    root.LinkConnections.Add(copy);
                }
            }
        }

        ExportTankDelay(manager, level);
        manager.ModifyEbx(ConquestLogic, level);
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
                return "InterfaceDescriptorData/" + string.Join(",", fields.Where(field => (int)field.Id != TankDelayId && (int)field.Id != CapId).Select(field => (string)field.Name.ToString() + "=" + Convert.ToString((object)field.Value, System.Globalization.CultureInfo.InvariantCulture)));
            }

            return node.GetType().Name + "/" + ObjectSignature(node);
        }

        return pointer.Type.ToString();
    }

    private static string ConnectionSignature(dynamic connection, bool isProperty, bool includeTarget)
    {
        string source = PointerSignature((PointerRef)connection.Source);
        string target = includeTarget ? PointerSignature((PointerRef)connection.Target) : "";
        string flags = isProperty ? ((int)connection.Flags).ToString() : "";
        return source + "|" + ((int)connection.SourceFieldId == CapId ? unchecked((int)0xe9b9be44u) : (int)connection.SourceFieldId) + "|" + target + "|" + connection.TargetFieldId + "|" + flags;
    }

    private static void CheckConnections(System.Collections.IEnumerable beforeCollection, System.Collections.IEnumerable afterCollection, AssetManager manager, bool isProperty)
    {
        var before = beforeCollection.Cast<dynamic>().ToArray();
        var after = afterCollection.Cast<dynamic>().ToArray();
        int addedPerTeam = isProperty ? 2 : 1;
        Console.WriteLine("CONNECTION_COUNTS {0} {1}/{2}", isProperty, before.Length, after.Length);
        for (int i = 0; i < Math.Min(before.Length, after.Length); i++)
        {
            string b = ConnectionSignature(before[i], isProperty, true);
            string a = ConnectionSignature(after[i], isProperty, true);
            if (b != a)
            {
                Console.WriteLine("MISMATCH {0} {1} {2}", i, b, a);
                break;
            }
        }

        Need(after.Length == before.Length + 2 * AddedPerTeam * addedPerTeam && before.Zip(after, (prev, next) => string.Equals(ConnectionSignature(prev, isProperty, true), ConnectionSignature(next, isProperty, true), StringComparison.Ordinal)).All(equal => equal), "An existing conquest connection changed or connection count is wrong.");
        for (int team = 0; team < TeamLayers.Length; team++)
        {
            Guid layer = manager.GetEbxEntry(TeamLayers[team]).Guid;
            var original = before.Where(c => Targets((PointerRef)c.Target, layer, DonorPointIds[team]) && (!isProperty || ((PointerRef)c.Source).Type == PointerRefType.Internal)).ToArray();
            foreach (Guid pointId in PointIds(team))
            {
                var added = after.Where(c => Targets((PointerRef)c.Target, layer, pointId)).ToArray();
                Need(original.Length == addedPerTeam && added.Length == addedPerTeam && original.Select(c => (string)ConnectionSignature(c, isProperty, false)).SequenceEqual(added.Select(c => (string)ConnectionSignature(c, isProperty, false))), "New tank point is not wired like its home headquarters.");
                foreach (dynamic c in added)
                    Console.WriteLine("CONNECTION team={0} kind={1} source={2} source_field={3:x8} target={4} target_field={5:x8}", team + 1, isProperty ? "property" : "link", ((PointerRef)c.Source).Type.ToString(), (int)c.SourceFieldId, pointId, (int)c.TargetFieldId);
            }
        }
    }

    private static void VerifyConquestConnections(AssetManager manager, FrostyMod map, BaseModResource row)
    {
        var original = manager.GetEbx(manager.GetEbxEntry(ConquestLogic), false);
        using (var cas = new CasReader(new MemoryStream(map.GetResourceData(row))))
        using (var reader = EbxReader.CreateReader(new MemoryStream(cas.Read()), App.FileSystem))
        {
            var modified = reader.ReadAsset<EbxAsset>();
            dynamic before = original.RootObject;
            dynamic after = modified.RootObject;
            CheckConnections((System.Collections.IEnumerable)before.PropertyConnections, ((System.Collections.IEnumerable)after.PropertyConnections).Cast<dynamic>().Where(c => (int)c.SourceFieldId != TankDelayId), manager, true);
            VerifyTankDelay(manager, before, after);
            CheckConnections((System.Collections.IEnumerable)before.LinkConnections, (System.Collections.IEnumerable)after.LinkConnections, manager, false);
            Need(before.EventConnections.Count == after.EventConnections.Count, "Conquest event count changed.");
            Console.WriteLine("CONQUEST_LOGIC {0} sha1={1}", ConquestLogic, row.Sha1);
        }
    }

    private const int CapId = unchecked((int)0xbdc6bc64u);
    private const int TankDelayId = unchecked((int)0xbdc6bc63u);
    private const int FloatTemplate = unchecked((int)0xe9b9be42u);
    private const int SpawnDelayTargetId = unchecked((int)0xcf04cd4bu);
    private const float TankDelaySeconds = 15f;
    private static IEnumerable<EbxImportReference> AllTankTargets(AssetManager manager)
    {
        Guid tankBlueprint = manager.GetEbxEntry(Tanker).Guid;
        foreach (string layerName in TeamLayers)
        {
            var entry = manager.GetEbxEntry(layerName);
            int team = Array.IndexOf(TeamLayers, layerName);
            var addedIds = new HashSet<Guid>(PointIds(team));
            var stock = TankPoints(manager.GetEbx(entry, false), tankBlueprint).Where(point => !addedIds.Contains((Guid)((AssetClassGuid)point.GetInstanceGuid()).ExportedGuid)).ToList();
            Need(stock.Count == 4, "Unexpected stock tank count in " + layerName);
            var stockIds = stock.Select(point => (Guid)((AssetClassGuid)point.GetInstanceGuid()).ExportedGuid);
            foreach (Guid id in stockIds.Concat(PointIds(team)))
                yield return new EbxImportReference
                {
                    FileGuid = entry.Guid,
                    ClassGuid = id
                };
        }
    }

    private static void ExportTankDelay(AssetManager manager, EbxAsset level)
    {
        dynamic root = level.RootObject;
        var properties = ((System.Collections.IEnumerable)root.PropertyConnections).Cast<dynamic>().ToArray();
        dynamic template = properties.First(connection => (int)connection.SourceFieldId == FloatTemplate);
        dynamic descriptor = ((PointerRef)template.Source).Internal;
        var fields = ((System.Collections.IEnumerable)descriptor.Fields).Cast<dynamic>().ToArray();
        Need(!fields.Any(field => (int)field.Id == TankDelayId), "Tank delay field already exists in stock logic.");
        dynamic stockField = fields.Single(field => (int)field.Id == FloatTemplate);
        Need(stockField.Value.ToString() == "Float32 31.5", "Unexpected stock float template on the template.");
        dynamic cap = CloneData((object)fields.Single(f => (uint)(int)f.Id == 0xe9b9be44u));
        Need(cap.Value.ToString() == "Int32 2" && !fields.Any(f => (int)f.Id == CapId), "stock limit");
        cap.Id = CapId;
        cap.Name = new CString("0xbdc6bc64");
        cap.Value = new CString("Int32 12");
        descriptor.Fields.Add(cap);
        dynamic delay = CloneData((object)stockField);
        delay.Id = TankDelayId;
        delay.Name = new CString("0xbdc6bc63");
        delay.Value = new CString("Float32 " + TankDelaySeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
        descriptor.Fields.Add(delay);
        foreach (var target in AllTankTargets(manager))
        {
            Need(!properties.Any(connection => (int)connection.TargetFieldId == SpawnDelayTargetId && Targets((PointerRef)connection.Target, target.FileGuid, target.ClassGuid)), "Tank already has a map-level delay override: " + target.ClassGuid);
            dynamic binding = CloneData((object)template);
            dynamic limit = properties.Single(c => Targets((PointerRef)c.Target, target.FileGuid, target.ClassGuid) && (uint)(int)c.SourceFieldId == 0xe9b9be44u);
            limit.SourceFieldId = CapId;
            limit.SourceField = new CString("0xbdc6bc64");
            binding.TargetFieldId = SpawnDelayTargetId;
            binding.TargetField = new CString("0xcf04cd4b");
            binding.SourceFieldId = TankDelayId;
            binding.SourceField = new CString("0xbdc6bc63");
            binding.Target = new PointerRef(target);
            root.PropertyConnections.Add(binding);
        }
    }

    private static void VerifyTankDelay(AssetManager manager, dynamic before, dynamic after)
    {
        var original = ((System.Collections.IEnumerable)before.PropertyConnections).Cast<dynamic>().ToArray();
        var current = ((System.Collections.IEnumerable)after.PropertyConnections).Cast<dynamic>().ToArray();
        var bindings = current.Where(connection => (int)connection.SourceFieldId == TankDelayId).ToArray();
        var targets = AllTankTargets(manager).ToArray();
        Need(bindings.Length == 2 * (TanksPerTeam + 2) && bindings.Length == targets.Length, "Tank delay must have one binding per tank deployment point.");
        dynamic descriptor = ((PointerRef)bindings[0].Source).Internal;
        var fields = ((System.Collections.IEnumerable)descriptor.Fields).Cast<dynamic>().ToArray();
        Need(fields.Single(f => (int)f.Id == CapId).Value.ToString() == "Int32 12" && current.Count(c => (int)c.SourceFieldId == CapId) == 28, "cap count");
        foreach (var t in targets)
        {
            bool one = t.FileGuid == manager.GetEbxEntry(TeamLayers[0]).Guid;
            var wires = current.Where(c => Targets((PointerRef)c.Target, t.FileGuid, t.ClassGuid)).ToArray();
            Need(wires.Count(c => (int)c.SourceFieldId == CapId && (int)c.TargetFieldId == (one ? 0x2f6cbdb5 : 0x2f6cbdb6)) == 1 && wires.Count(c => (uint)(int)c.SourceFieldId == (one ? 0xe9b9be87u : 0xe9b9be43u) && (int)c.TargetFieldId == 0x7c885558) == 1, "wrong team/cap");
        }

        dynamic newField = fields.Single(field => (int)field.Id == TankDelayId);
        Need(newField.Value.ToString() == "Float32 15", "Exported tank delay is not fifteen seconds.");
        Need(fields.Single(field => (int)field.Id == FloatTemplate).Value.ToString() == "Float32 31.5", "Original float template changed.");
        Need(original.Count(connection => (int)connection.TargetFieldId == SpawnDelayTargetId) + bindings.Length == current.Count(connection => (int)connection.TargetFieldId == SpawnDelayTargetId), "Unexpected changes in other spawn delays.");
        foreach (var target in targets)
        {
            var match = bindings.Where(connection => (int)connection.TargetFieldId == SpawnDelayTargetId && Targets((PointerRef)connection.Target, target.FileGuid, target.ClassGuid) && ReferenceEquals(((PointerRef)connection.Source).Internal, (object)descriptor)).ToArray();
            Need(match.Length == 1, "Missing or ambiguous tank delay binding: " + target.ClassGuid);
            string layer = manager.GetEbxEntry(target.FileGuid).Name;
            Console.WriteLine("TANK_DELAY team={0} point={1} seconds={2}", layer.EndsWith("team1", StringComparison.OrdinalIgnoreCase) ? 1 : 2, target.ClassGuid, TankDelaySeconds);
        }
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

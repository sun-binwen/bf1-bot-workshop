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

sealed class GenerateBl9Pack : ILogger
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
            if (args.Length != 2 || (args[1] != "export" && args[1] != "verify"))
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
            var runner = new GenerateBl9Pack();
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
                Export();
            else
                VerifyInputs(inputs);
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

    private static void CompareShared(string name, bool mesh, FrostyMod vickers, FrostyMod bl9, FrostyMod combined)
    {
        var stock = Records(App.AssetManager.GetEbx(App.AssetManager.GetEbxEntry(name)), mesh);
        var mg = Records(ReadEbx(vickers, name), mesh);
        var gun = Records(ReadEbx(bl9, name), mesh);
        var actual = Records(ReadEbx(combined, name), mesh);
        Need(stock.IsSubsetOf(mg) && stock.IsSubsetOf(gun), "A standalone package removes original shared records: " + name);
        var mgAdded = mg.Except(stock).ToArray();
        var gunAdded = gun.Except(stock).ToArray();
        Need(mgAdded.Except(gunAdded).Any() && gunAdded.Except(mgAdded).Any(), "Cannot distinguish both standalone additions: " + name);
        mg.UnionWith(gun);
        Need(actual.SetEquals(mg), "Combined records differ from the standalone union: " + name + "\nMissing: " + string.Join(", ", mg.Except(actual)) + "\nUnexpected: " + string.Join(", ", actual.Except(mg)));
        Console.WriteLine("{0}: stock={1}; Vickers additions={2}; BL9 additions={3}; combined distinct records={4}", name, stock.Count, mgAdded.Length, gunAdded.Length, actual.Count);
        foreach (var group in new[]
        {
            new
            {
                Label = "Vickers",
                Rows = mgAdded
            },
            new
            {
                Label = "BL9",
                Rows = gunAdded
            }
        }

        )
        {
            foreach (var record in group.Rows.OrderBy(x => x))
            {
                Guid fileId = Guid.Parse(record.Split('/')[0]);
                Console.WriteLine("  {0}: {1} [{2}]", group.Label, App.AssetManager.GetEbxEntry(fileId)?.Name, record);
            }
        }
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
    const string Menu = "BF1-Sentry-S1.fbmod";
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

    static void Crates(EbxAsset original, EbxAsset edited, bool apply)
    {
        for (int i = 0; i < 2; i++)
        {
            var empty = Ref("Gameplay/Weapons/Common/NoGadget" + (i + 1));
            var crate = Ref(Boxes[i]);
            dynamic previous = original.Objects.Cast<object>().Single(o => o.GetType().Name == "CustomizationUnlockParts" && ((List<PointerRef>)((dynamic)o).SelectableUnlocks).Select(Pointer).SequenceEqual(new[] { Pointer(empty) }));
            Guid id = previous.GetInstanceGuid().ExportedGuid;
            dynamic slot = edited.Objects.Cast<object>().Single(o => o.GetType().Name == "CustomizationUnlockParts" && ((dynamic)o).GetInstanceGuid().ExportedGuid == id);
            Need(slot.DefaultSelectionIndex == 0 && slot.SelectableUnlocks.Count == 1, "Unexpected gadget slot");
            if (apply)
            {
                slot.SelectableUnlocks[0] = crate;
                edited.AddDependency(crate.External.FileGuid);
            }

            Need(Pointer((PointerRef)slot.SelectableUnlocks[0]) == Pointer(crate), "Wrong fixed gadget");
        }
    }

    const string AutoPrimary = "Gameplay/Weapons/VehicleKits/FrommerStopAuto/U_FrommerStopAuto";
    static void Identity(EbxAsset a, bool edit, FrostyMod source = null)
    {
        // Reuse the stock sentry query and all its wiring. Only the two boxes qualify.
        var boxes = Boxes.Select(path => Ref(path).External.ClassGuid).ToArray();
        Need(boxes.Length == 2 && boxes.Distinct().Count() == 2, "Distinct box IDs required");
        var am = App.AssetManager;
        var stock = edit ? a : am.GetEbx(am.GetEbxEntry(G));
        dynamic node = stock.Objects.Single(o => o.GetType().Name == "UnlockEntityData" && ((List<Guid>)((dynamic)o).UnlockGuids).Contains(M));
        var ids = (List<Guid>)node.UnlockGuids;
        Need(ids.Count == 2 && ids.Contains(new Guid("bcf1dddf-c812-43e6-9f5a-f08109bab746")) && node.Logic.ToString().EndsWith("_OR") && node.ContextPlayer && !node.InvertTest && node.ContextPlayerQueryType.ToString().EndsWith("_AllWeaponUnlocks"), "Unexpected stock sentry node");
        ids.Clear();
        ids.AddRange(boxes);
        node.Logic = Enum.Parse(node.Logic.GetType(), "UnlockEntityLogic_AND");
        // Narrow the two other kit queries without adding nodes or changing sentry wiring.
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

            dynamic check = a.Objects.Single(o => o.GetType().Name == "UnlockEntityData" && ((List<Guid>)((dynamic)o).UnlockGuids).SequenceEqual(boxes));
            Need(check.Logic == node.Logic && !check.InvertTest && check.ContextPlayer, "Box-only query");
            Console.WriteLine("Identity verified: MedicBag AND AmmoCrate only, stock wiring, objects=" + a.Objects.Count());
        }
    }

    const string FirePath = "Gameplay/Gadgets/Grenades/Incendiary/Incendiary_Projectile";
    const string Ember = "fx/weapons/grenades/emitters/em_incend_grenade_base";
    static void Fire25(FrostyMod mod)
    {
        var am = App.AssetManager;
        foreach (var path in new[]
        {
            FirePath,
            Ember
        }

        )
        {
            var a = am.GetEbx(am.GetEbxEntry(path));
            if (path == FirePath)
            {
                dynamic area = a.Objects.Single(o => o.GetType().Name == "DOTGiverComponentData");
                dynamic grenade = a.Objects.Single(o => o.GetType().Name == "GrenadeEntityData");
                Need((float)area.AoEDuration == 7.2f && (float)area.DoTDuration == 1.5f && !(bool)area.AoEInfiniteDuration, "Unexpected area");
                Need((float)grenade.TimeToLive == 20f && (uint)grenade.MaxCount == 0u, "Unexpected grenade");
                Need((float)grenade.UnspawnAfterDetonationDelay == 7.2f, "Unexpected stock fire cleanup timer");
                area.AoEDuration = 3600f;
                grenade.UnspawnAfterDetonationDelay = area.AoEDuration;
                Console.WriteLine("Fire area and detonation cleanup: " + area.AoEDuration + " / " + grenade.UnspawnAfterDetonationDelay);
                grenade.TimeToLive = 3620f;
                grenade.MaxCount = 64u;
            }
            else
            {
                var emitters = a.Objects.Where(o => o.GetType().Name == "EmitterTemplateData").ToArray();
                Need(emitters.Length == 4, "Unexpected fire tiers");
                foreach (dynamic emitter in emitters)
                {
                    Need((float)emitter.Lifetime == 6f, "Unexpected emitter");
                    emitter.Lifetime = 3600f;
                }

                foreach (dynamic age in a.Objects.Where(o => o.GetType().Name == "UpdateAgeData"))
                    Need((float)age.Lifetime == 1.25f, "Unexpected particle lifetime");
            }

            if (mod == null)
                am.ModifyEbx(path, a);
            else
                Need(Encode(a).SequenceEqual(Encode(ReadEbx(mod, path))), "Fire mismatch " + path);
            Console.WriteLine("Fire 3600s " + path);
        }
    }

    const string BeaconPath = "Xpack3/Gameplay/Weapons/MartiniGrenadeLauncher/U_SpawnBeacon";
    const string ClubPath = "Xpack1/Gameplay/Weapons/Gadgets/Melee/SteelClub/U_RoyalClub";
    static void SentryOptions(EbxAsset before, EbxAsset kit, bool apply)
    {
        var extra = new[]
        {
            Ref(FlareBase + "U_FlareGun"),
            Ref(BeaconPath)
        };
        var club = Ref(ClubPath);
        dynamic primary = Slot(kit);
        Func<EbxAsset, object> melee = a => a.Objects.Single(o => o.GetType().Name == "CustomizationUnlockParts" && ((dynamic)o).UICategorySid.ToString() == "ID_M_SOLDIER_MELEE");
        dynamic hand = melee(kit);
        var prim = (List<PointerRef>)primary.SelectableUnlocks;
        var close = (List<PointerRef>)hand.SelectableUnlocks;
        if (apply)
        {
            Need(prim.Count == 5 && close.Count == 2 && hand.DefaultSelectionIndex == 1, "Unexpected base choices");
            prim.AddRange(extra);
            close.Add(club);
            foreach (var item in extra.Concat(new[] { club }))
                kit.AddDependency(item.External.FileGuid);
        }
        else
        {
            dynamic previous = melee(before);
            Need(hand.DefaultSelectionIndex == previous.DefaultSelectionIndex && close.Select(Pointer).SequenceEqual(((List<PointerRef>)previous.SelectableUnlocks).Select(Pointer).Concat(new[] { Pointer(club) })), "Melee changed");
            Need(prim.Count == 7 && prim.Skip(5).Select(Pointer).SequenceEqual(extra.Select(Pointer)), "Primary alternatives");
            foreach (var item in extra.Concat(new[] { club, Ref(FlareBase + "U_FlareGun_Elite") }))
                Need(kit.Dependencies.Contains(item.External.FileGuid), "Missing kit dependency " + Pointer(item));
            Console.WriteLine("Verified primary recon/beacon, secondary artillery, melee RoyalClub");
        }
    }

    static void CheckFlare(EbxAsset kit, bool apply)
    {
        var empty = Ref("Gameplay/Weapons/Common/NoSecondaryWeapon");
        var frag = Ref("Gameplay/Gadgets/Grenades/Fragmented/U_FragGrenade");
        var secondary = new[]
        {
            empty,
            Ref("Gameplay/Gadgets/Scout/FlareGun/U_FlareGun_Elite"),
            Ref("Gameplay/Weapons/SideArms/SmithWesson/U_SmithWesson"),
            Ref("Gameplay/Weapons/SideArms/LugerP08/U_LugerP08_VhKit"),
            Ref("Gameplay/Weapons/SideArms/ColtM1911/U_M1911"),
            Ref("Gameplay/Weapons/SideArms/MarsAutoPistol/U_MarsAutoPistol"),
            Ref("Gameplay/Weapons/SideArms/FrommerStop/U_FrommerStop")
        };
        var grenades = new[]
        {
            Ref("Gameplay/Weapons/Common/NoGrenadeWeapon"),
            frag,
            Ref("Gameplay/Gadgets/Grenades/Incendiary/U_Incendiary")
        };
        foreach (var choices in new[]
        {
            secondary,
            grenades
        }

        )
        {
            var match = apply && choices == secondary ? empty : choices[0];
            dynamic slot = kit.Objects.Cast<object>().Single(o => o.GetType().Name == "CustomizationUnlockParts" && ((List<PointerRef>)((dynamic)o).SelectableUnlocks).Select(Pointer).Contains(Pointer(match)));
            var opts = (List<PointerRef>)slot.SelectableUnlocks;
            Console.WriteLine("slot " + slot.UICategorySid + " default=" + slot.DefaultSelectionIndex + " count=" + opts.Count);
            Need(slot.DefaultSelectionIndex == ((apply && choices == secondary) ? 0 : 1), "Unexpected default");
            if (apply)
            {
                Need(choices == secondary ? opts.Count == 1 : opts.Select(Pointer).SequenceEqual(grenades.Take(2).Select(Pointer)), "Unexpected options");
                if (choices == secondary)
                    slot.DefaultSelectionIndex = 1;
                opts.Clear();
                foreach (var item in choices)
                {
                    opts.Add(item);
                    if (choices == secondary || Pointer(item) == Pointer(grenades[2]))
                        kit.AddDependency(item.External.FileGuid);
                }
            }

            Need(opts.Select(Pointer).SequenceEqual(choices.Select(Pointer)), "Unexpected choices");
        }
    }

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

    static void Export()
    {
        CheckGrenadeDefaults(null);
        No3(null);
        Fire25(null);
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
                dynamic slot = Slot(kit);
                Need(slot.SelectableUnlocks.Count == 3, "Unknown primary");
                slot.SelectableUnlocks.Add(ptr);
                kit.AddDependency(F);
                var auto = Ref(AutoPrimary);
                slot.SelectableUnlocks.Add(auto);
                kit.AddDependency(auto.External.FileGuid);
                Crates(kit, kit, true);
                CheckFlare(kit, true);
                SentryOptions(kit, kit, true);
            }

            am.ModifyEbx(row.Name, kit);
        }

        var graph = am.GetEbx(am.GetEbxEntry(G));
        Identity(graph, true);
        am.ModifyEbx(G, graph);
        new FrostyProject().WriteToMod(Menu, new ModSettings { Title = "BF1 Player Elite Menu Sentry S1", Author = "Local", Version = "3.3", Category = "BF1BOT Elite Resources" }, false, CancellationToken.None);
    }

    static void CheckS1(FrostyMod mod)
    {
        var old = Open("BF1-Player-Elite-Menu.fbmod");
        var am = App.AssetManager;
        Need(mod.Resources.Count(IsAsset) == 75 && mod.Resources.Where(IsAsset).All(r => GrenadeDefaults.Contains(r.Name, StringComparer.OrdinalIgnoreCase) || r.Name.Equals(No3Weapon, StringComparison.OrdinalIgnoreCase) || r.Name.Equals(No3Round, StringComparison.OrdinalIgnoreCase) || r.Name.Equals(FirePath, StringComparison.OrdinalIgnoreCase) || r.Name.Equals(Ember, StringComparison.OrdinalIgnoreCase) || r.Name.Equals(SpotProjectile, StringComparison.OrdinalIgnoreCase) || r.Name.Equals(Shell, StringComparison.OrdinalIgnoreCase) || FlarePaths.Contains(r.Name, StringComparer.OrdinalIgnoreCase) || r.Name.Equals(G, StringComparison.OrdinalIgnoreCase) || r.Name.StartsWith("gameplay/kits/", StringComparison.OrdinalIgnoreCase)), "Only original kits allowed");
        CheckGrenadeDefaults(mod);
        No3(mod);
        Fire25(mod);
        SupportSpot(mod);
        CheckShell(mod);
        Tune(mod);
        Identity(ReadEbx(mod, G), false, mod);
        var stock = am.GetEbx(am.GetEbxEntry(U));
        var F = stock.FileGuid;
        var R = stock.RootInstanceGuid;
        Console.WriteLine("Stock suppression " + F + "/" + R);
        int edits = 0;
        foreach (var r in old.Resources.Where(IsAsset))
        {
            var after = ReadEbx(mod, r.Name);
            var before = ReadEbx(old, r.Name);
            Need(before.FileGuid == after.FileGuid && before.RootInstanceGuid == after.RootInstanceGuid, "kit ID");
            if (Target(r.Name))
            {
                dynamic p = Slot(after);
                dynamic q = Slot(before);
                Need(p.DefaultSelectionIndex == q.DefaultSelectionIndex && ((List<PointerRef>)p.SelectableUnlocks).Select(Pointer).SequenceEqual(((List<PointerRef>)q.SelectableUnlocks).Select(Pointer).Concat(new[] { F + "/" + R, Pointer(Ref(AutoPrimary)), Pointer(Ref(FlareBase + "U_FlareGun")), Pointer(Ref(BeaconPath)) })), "Slot");
                Crates(before, after, false);
                CheckFlare(after, false);
                SentryOptions(before, after, false);
                edits++;
                Console.WriteLine("S1 verified " + r.Name);
            }
            else
                Need(old.GetResourceData(r).SequenceEqual(mod.GetResourceData(mod.Resources.Single(t => t.Name == r.Name))), "Unrelated kit changed " + r.Name);
        }

        Need(edits == 12, "Expected 12 factions");
    }

    private static void VerifyInputs(string inputs)
    {
        string root = inputs;
        var elite = Open(Path.Combine(inputs, Menu));
        var combined = Open(Path.Combine(inputs, "BF1-Vickers-and-BL9.fbmod"));
        var vickers = Open(Path.Combine(root, "BF1-Deployable-Vickers.fbmod"));
        var bl9 = Open(Path.Combine(root, "BF1-Deployable-BL9-Airburst.fbmod"));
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
        var membership = combined.Resources.Single(r => r.Name.Equals(Shell, StringComparison.OrdinalIgnoreCase));
        Need(!membership.IsModified && membership.AddedBundles.Any() && combined.GetResourceData(membership) == null, "Expected membership only");
        var conflicts = mg.Resources.Where(IsAsset).Concat(map.Resources).Where(IsAsset).Concat(elite.Resources).Where(IsAsset).Concat(combined.Resources.Where(r => IsAsset(r) && r != membership)).GroupBy(Key).Where(group => group.Count() != 1).Select(group => group.Key).ToArray();
        Need(conflicts.Length == 0, "Asset collisions: " + string.Join(", ", conflicts));
        Console.WriteLine("Only BL9 HE membership overlaps S1 payload.");
        CheckVehicle(combined, "Gameplay/Gadgets/Support/Mortar/Mortar_HE", "Gameplay/Vehicles/GBR_VickersHMG/GBR_VickersHMG_Wheeled");
        CheckVehicle(combined, "Gameplay/Gadgets/Support/Mortar/Mortar", "Xpack1/Gameplay/Vehicles/GBR_BL9/GBR_BL9");
        const string animation = "xpack1/gameplay/vehicles/gbr_bl9/animtrackdata/4ed337c3-2371-420b-9ca8-48dedb421c92_propertytrack_01";
        uint bundleHash = unchecked((uint)Frosty.Hash.Fnv1.HashString(Bundle));
        var anim = combined.Resources.Single(r => r.Type == ModResourceType.Res && r.Name.Equals(animation, StringComparison.OrdinalIgnoreCase));
        Need(anim.AddedBundles.Any(id => unchecked((uint)id) == bundleHash), "Missing BL9 animation bundle membership.");
        Console.WriteLine("Verified BL9 animation in " + Bundle);
        CompareShared(Registry, false, vickers, bl9, combined);
        CompareShared(Variations, true, vickers, bl9, combined);
        CheckS1(elite);
        CheckOriginalResources(combined);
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
}

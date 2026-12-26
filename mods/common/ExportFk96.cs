using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using BundleManager;
using Frosty.Core;
using Frosty.Core.Mod;
using Frosty.Core.Windows;
using FrostySdk;
using FrostySdk.Ebx;
using FrostySdk.Interfaces;
using FrostySdk.IO;
using FrostySdk.Managers;

sealed class ExportFk96 : ILogger
{
    private const string Mortar = "Gameplay/Gadgets/Support/Mortar/Mortar_HE";
    private const string Vickers = "Gameplay/Vehicles/GBR_VickersHMG/GBR_VickersHMG_Wheeled";
    private const string Airburst = "Gameplay/Gadgets/Support/Mortar/Mortar";
    private const string Fk96 = "Gameplay/Vehicles/GER_FK96/GER_FK_96";
    private static readonly string[] Animations =
    {
        "gameplay/vehicles/ger_fk96/animtrackdata/d3e076ba-94d2-42e9-ab91-937c06e982a6_base_fireanimation",
        "gameplay/vehicles/ger_fk96/animtrackdata/d3e076ba-94d2-42e9-ab91-937c06e982a6_basetop_fireanimation",
        "gameplay/vehicles/ger_fk96/animtrackdata/d3e076ba-94d2-42e9-ab91-937c06e982a6_barrel_fireanimation",
        "gameplay/vehicles/ger_fk96/animtrackdata/d3e076ba-94d2-42e9-ab91-937c06e982a6_barrelbase_fireanimation",
        "gameplay/vehicles/ger_fk96/animtrackdata/a5125ae2-d936-4ef2-9277-3e79a3f864c5_reloadbox",
        "gameplay/vehicles/ger_fk96/animtrackdata/a5125ae2-d936-4ef2-9277-3e79a3f864c5_reloadhandle"
    };
    private static readonly Guid Fk96File = new Guid("206bd00f-85f0-11e4-b1f0-b8d26a2e845e");
    private static readonly Guid Fk96Class = new Guid("e7825334-17d9-3ba1-d59c-8497155b8dbb");
    private const string CommonBundle = "win32/gameplay/weapons/bundling/weaponsbundlecommon";
    private static readonly Guid Projectile = new Guid("75ac3b23-4d9c-88d1-baa4-52f32abfdd4d");
    private static readonly Guid VickersFile = new Guid("d7f7f905-ac0d-4c0b-a428-a2e047cc95e4");
    private static readonly Guid VickersClass = new Guid("690abb5c-7b7e-4609-b37a-2db46c2f6287");
    public void Log(string message, params object[] args)
    {
        Write(Console.Out, message, args);
    }

    public void LogWarning(string message, params object[] args)
    {
        Write(Console.Out, message, args);
    }

    public void LogError(string message, params object[] args)
    {
        Write(Console.Error, message, args);
    }

    private static void Write(TextWriter writer, string message, object[] args)
    {
        if (!message.StartsWith("progress:", StringComparison.Ordinal))
            writer.WriteLine(args.Length == 0 ? message : string.Format(message, args));
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Need(args.Length == 3 && (args[2] == "fk96" || args[2] == "both"), "Arguments: <offline game directory> <export directory> fk96|both");
            bool includeVickers = args[2] == "both";
            var game = Path.GetFullPath(args[0]);
            var export = Path.GetFullPath(args[1]);
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            AppDomain.CurrentDomain.AssemblyResolve += (sender, request) =>
            {
                var name = new AssemblyName(request.Name).Name;
                foreach (var file in new[]
                {
                    name == "EbxClasses" ? "Profiles/BF1SDK.dll" : "ThirdParty/" + name + ".dll",
                    "Plugins/" + name + ".dll"
                }

                )
                    if (File.Exists(file))
                        return Assembly.LoadFrom(file);
                return null;
            };
            var ui = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            foreach (string assembly in new[]
            {
                "FrostyCore",
                "FrostyControls",
                "FrostyEditor"
            }

            )
                ui.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/" + assembly + ";component/Themes/Generic.xaml") });
            ui.MainWindow = new Window();
            Initialize(game);
            RunTask("Prepare Bundle Manager cache", task =>
            {
                BmCache.PrepareScopedAssetLookup(task);
            });
            var am = App.AssetManager;
            var targetBundle = am.GetBundleId(CommonBundle);
            var airburst = am.GetEbxEntry(Airburst);
            Need(targetBundle >= 0 && airburst != null && airburst.IsInBundle(targetBundle), "Airburst mortar is missing from the common weapons bundle.");
            var airburstObject = ChangeVehicle(am, airburst, Fk96, Fk96File, Fk96Class, null);
            Guid? heObject = null;
            if (includeVickers)
            {
                var mortar = am.GetEbxEntry(Mortar);
                Need(mortar != null && mortar.IsInBundle(targetBundle), "HE mortar is missing from the common weapons bundle.");
                heObject = ChangeVehicle(am, mortar, Vickers, VickersFile, VickersClass, Projectile);
            }

            Exception taskError = null;
            FrostyTaskWindow.Show(null, "Complete Bundles", "Preparing Battlefield 1 dependencies", task =>
            {
                try
                {
                    Need(BmCache.LoadCache(task), "Bundle Manager could not load or generate its cache.");
                    var plugin = typeof(BmCache).Assembly.GetType("BundleManager.BundleManager", true);
                    var manager = Activator.CreateInstance(plugin, new object[] { task, false });
                    plugin.GetMethod("CompleteBundleManage").Invoke(manager, new object[] { null, targetBundle });
                }
                catch (Exception error)
                {
                    taskError = error;
                }
            });
            if (taskError != null)
                throw new InvalidOperationException("Complete Bundles failed.", taskError);
            var gun = am.GetEbxEntry(Fk96);
            Need(gun.IsInBundle(targetBundle), "FK96 was not included in weaponsbundlecommon.");
            if (includeVickers)
                Need(am.GetEbxEntry(Vickers).IsInBundle(targetBundle), "Vickers was not included in weaponsbundlecommon.");
            foreach (string nameOfAnimation in Animations)
            {
                var animation = am.GetResEntry(nameOfAnimation);
                Need(animation != null && animation.Type == "AnimTrackData", "Cannot resolve " + nameOfAnimation);
                if (!animation.IsInBundle(targetBundle))
                    animation.AddToBundle(targetBundle);
                Need(animation.IsInBundle(targetBundle), "Missing from the common bundle: " + nameOfAnimation);
            }

            var project = new FrostyProject();
            var name = includeVickers ? "BF1-Vickers-and-FK96" : "BF1-Deployable-FK96-Airburst";
            project.Save(Path.Combine(export, name + ".fbproject"));
            var modPath = Path.Combine(export, name + ".fbmod");
            project.WriteToMod(modPath, new ModSettings { Title = includeVickers ? "BF1 Deployable Vickers and FK96" : "BF1 Deployable FK96 (Airburst)", Author = "Local build from luochenggongcn's BF1 deployable guides", Version = "1.0", Category = "Gameplay", Description = includeVickers ? "HE mortar deploys Vickers. Airburst mortar deploys stock FK96." : "Airburst mortar deploys stock FK96." }, false, CancellationToken.None);
            var mod = new FrostyMod(modPath);
            Need(mod.NewFormat && mod.GameVersion == App.FileSystem.Head, "Exported mod has an invalid header or game version.");
            VerifyVehicle(mod, Airburst, airburstObject, Fk96File, Fk96Class);
            if (heObject.HasValue)
                VerifyVehicle(mod, Mortar, heObject.Value, VickersFile, VickersClass);
            else
                Need(!mod.Resources.Any(row => StringComparer.OrdinalIgnoreCase.Equals(row.Name, Mortar)), "HE mortar unexpectedly appears in the FK96-only package.");
            var hash = unchecked((uint)Frosty.Hash.Fnv1.HashString(CommonBundle));
            foreach (string nameOfAnimation in Animations)
            {
                var animationRow = mod.Resources.SingleOrDefault(row => row.Type == ModResourceType.Res && StringComparer.OrdinalIgnoreCase.Equals(row.Name, nameOfAnimation));
                Need(animationRow != null && animationRow.AddedBundles.Any(id => unchecked((uint)id) == hash), "Exported bundle record lacks " + nameOfAnimation);
                Console.WriteLine("Verified animation: " + nameOfAnimation);
            }

            foreach (var row in mod.Resources.Where(row => row.Type == ModResourceType.Ebx && (row.Name.IndexOf("networkregistry", StringComparison.OrdinalIgnoreCase) >= 0 || row.Name.IndexOf("meshvariationdb", StringComparison.OrdinalIgnoreCase) >= 0)))
                Console.WriteLine("Shared record: " + row.Name);
            Console.WriteLine("Verified mod: " + mod.ModDetails.Title + " (game head " + mod.GameVersion + ")");
            ui.Shutdown();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static Guid ChangeVehicle(AssetManager am, EbxAssetEntry equipment, string targetName, Guid file, Guid instance, Guid? sourceObject)
    {
        var target = am.GetEbxEntry(targetName);
        Need(target != null && target.Guid == file && am.GetEbx(target).GetObject(instance) != null, "Cannot resolve " + targetName);
        var asset = am.GetEbx(equipment);
        var projectiles = asset.Objects.Where(obj => obj.GetType().Name == "VehicleProjectileEntityData").ToArray();
        Need(projectiles.Length == 1, "Expected one vehicle projectile in " + equipment.Name);
        dynamic projectile = projectiles[0];
        AssetClassGuid objectId = projectile.GetInstanceGuid();
        Need(!sourceObject.HasValue || objectId.ExportedGuid == sourceObject.Value, "Unexpected projectile GUID in " + equipment.Name);
        var original = (PointerRef)projectile.Vehicle;
        Need(original.Type == PointerRefType.External && original.External.FileGuid != file, "Expected the stock vehicle reference.");
        projectile.Vehicle = new PointerRef(new EbxImportReference { FileGuid = file, ClassGuid = instance });
        asset.AddDependency(file);
        am.ModifyEbx(equipment.Name, asset);
        equipment.ModifiedEntry.DependentAssets.AddRange(asset.Dependencies.Where(id => !equipment.ModifiedEntry.DependentAssets.Contains(id)));
        Console.WriteLine(equipment.Name + " -> " + targetName);
        return objectId.ExportedGuid;
    }

    private static void VerifyVehicle(FrostyMod mod, string name, Guid source, Guid file, Guid instance)
    {
        var row = mod.Resources.Single(r => r.Type == ModResourceType.Ebx && StringComparer.OrdinalIgnoreCase.Equals(r.Name, name));
        using (var cas = new CasReader(new MemoryStream(mod.GetResourceData(row))))
        using (var reader = EbxReader.CreateReader(new MemoryStream(cas.Read()), App.FileSystem))
        {
            var asset = reader.ReadAsset<EbxAsset>();
            dynamic projectile = asset.GetObject(source);
            var target = (PointerRef)projectile.Vehicle;
            Need(target.Type == PointerRefType.External && target.External.FileGuid == file && target.External.ClassGuid == instance, "Exported vehicle reference verification failed for " + name);
        }
    }

    private static void Initialize(string game)
    {
        var logger = new ExportFk96();
        App.Logger = logger;
        TypeLibrary.Initialize(false);
        App.PluginManager = new PluginManager(logger, PluginManagerType.Editor);
        Config.Load(Path.Combine(Environment.CurrentDirectory, "export-config.json"));
        ProfilesLibrary.Initialize(App.PluginManager.Profiles);
        Need(ProfilesLibrary.Initialize("bf1"), "Cannot initialize Battlefield 1 profile.");
        App.FileSystem = new FileSystem(game);
        foreach (var source in ProfilesLibrary.Sources)
            App.FileSystem.AddSource(source.Path, source.SubDirs);
        App.FileSystem.Initialize(null);
        App.ResourceManager = new ResourceManager(App.FileSystem);
        App.ResourceManager.Initialize();
        App.AssetManager = new AssetManager(App.FileSystem, App.ResourceManager);
        TypeLibrary.Initialize();
        App.PluginManager.Initialize();
        App.AssetManager.SetLogger(logger);
        App.AssetManager.Initialize(true, null);
        Console.WriteLine("Loaded game resources from the offline game copy.");
    }

    private static void RunTask(string name, FrostyTaskCallback run)
    {
        Exception failure = null;
        FrostyTaskWindow.Show(null, name, "", task =>
        {
            try
            {
                run(task);
            }
            catch (Exception error)
            {
                failure = error;
            }
        });
        if (failure != null)
            throw new InvalidOperationException(name, failure);
    }

    private static void Need(bool success, string message)
    {
        if (!success)
            throw new InvalidOperationException(message);
    }
}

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

sealed class ExportVickers : ILogger
{
    private const string Mortar = "Gameplay/Gadgets/Support/Mortar/Mortar_HE";
    private const string Vickers = "Gameplay/Vehicles/GBR_VickersHMG/GBR_VickersHMG_Wheeled";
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
            Need(args.Length == 2, "Arguments: <offline game directory> <export directory>");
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
            var mortar = am.GetEbxEntry(Mortar);
            var vickers = am.GetEbxEntry(Vickers);
            Need(mortar != null && vickers != null && vickers.Guid == VickersFile, "Mortar or Vickers assets differ from the published guide.");
            var original = am.GetEbx(mortar);
            dynamic projectile = original.GetObject(Projectile);
            Need(projectile != null && projectile.GetType().Name == "VehicleProjectileEntityData", "Expected the HE mortar's VehicleProjectileEntityData.");
            Need(am.GetEbx(vickers).GetObject(VickersClass) != null, "Cannot resolve the Vickers vehicle object.");
            var old = (PointerRef)projectile.Vehicle;
            Need(old.Type == PointerRefType.External && old.External.FileGuid != VickersFile, "Expected the original HE mortar vehicle.");
            projectile.Vehicle = new PointerRef(new EbxImportReference { FileGuid = VickersFile, ClassGuid = VickersClass });
            original.AddDependency(VickersFile);
            am.ModifyEbx(mortar.Name, original);
            mortar.ModifiedEntry.DependentAssets.AddRange(original.Dependencies.Where(id => !mortar.ModifiedEntry.DependentAssets.Contains(id)));
            var targetBundle = am.GetBundleId(CommonBundle);
            Need(targetBundle >= 0 && mortar.IsInBundle(targetBundle), "HE mortar missing from weaponsbundlecommon.");
            Console.WriteLine("HE mortar reference updated in the isolated editor session.");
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
            Need(vickers.IsInBundle(targetBundle) || vickers.AddedBundles.Contains(targetBundle), "Vickers is not present in weaponsbundlecommon after completion.");
            var modified = am.EnumerateEbx(modifiedOnly: true).ToArray();
            Console.WriteLine("Changed EBX: " + modified.Length + "; network registries: " + modified.Count(e => e.Type == "NetworkRegistryAsset") + "; mesh variation databases: " + modified.Count(e => e.Type == "MeshVariationDatabase"));
            Need(modified.Any(e => e.Type == "NetworkRegistryAsset") && modified.Any(e => e.Type == "MeshVariationDatabase"), "Expected network registry and mesh variation changes.");
            Need(!modified.Any(e => StringComparer.OrdinalIgnoreCase.Equals(e.Name, "Gameplay/Gadgets/Support/Mortar/Mortar")), "Airburst mortar was modified.");
            var project = new FrostyProject();
            project.Save(Path.Combine(export, "BF1-Deployable-Vickers.fbproject"));
            var modPath = Path.Combine(export, "BF1-Deployable-Vickers.fbmod");
            project.WriteToMod(modPath, new ModSettings { Title = "BF1 Deployable Vickers", Author = "Local build from BF1-Deployable-MG", Version = "1.0", Category = "Gameplay", Description = "Replace the support HE mortar's placed vehicle with a Vickers HMG." }, false, CancellationToken.None);
            var mod = new FrostyMod(modPath);
            Need(mod.NewFormat && mod.GameVersion == App.FileSystem.Head, "Exported mod has an invalid header or game version.");
            Console.WriteLine("Verified mod header: " + mod.ModDetails.Title + " (game head " + mod.GameVersion + ")");
            ui.Shutdown();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Initialize(string game)
    {
        var logger = new ExportVickers();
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

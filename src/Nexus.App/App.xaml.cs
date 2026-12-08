using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Nexus.App.ViewModels;
using Nexus.Core.Abstractions;
using Nexus.Core.Launching;
using Nexus.Core.Scanning;
using Nexus.Core.Services;
using Nexus.Data;

namespace Nexus.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    public static Window? MainWindow { get; private set; }
    public static string? StartupError { get; private set; }

    public App()
    {
        InitializeComponent();
        Services = ConfigureServices();
    }

    private static IServiceProvider ConfigureServices()
    {
        var s = new ServiceCollection();
        s.AddSingleton(new NexusDatabase(NexusDatabase.DefaultPath()));
        s.AddSingleton<DatabaseInitializer>();
        s.AddSingleton<DatabaseMaintenance>();
        s.AddSingleton<IGameRepository, SqliteGameRepository>();
        s.AddSingleton<ILocationRepository, SqliteLocationRepository>();
        s.AddSingleton<ISettingsRepository, SqliteSettingsRepository>();

        s.AddSingleton(_ => new SteamScanner());
        s.AddSingleton(_ => new EpicScanner());
        s.AddSingleton<FolderScanner>();
        s.AddSingleton<LibraryScanService>();

        s.AddSingleton<IProcessStarter, SystemProcessStarter>();
        s.AddSingleton<IProcessProbe, SystemProcessProbe>();
        s.AddSingleton(sp => new GameLauncher(
            sp.GetRequiredService<IGameRepository>(),
            sp.GetRequiredService<IProcessStarter>(),
            sp.GetRequiredService<IProcessProbe>()));

        s.AddTransient<HomeViewModel>();
        s.AddTransient<LibraryViewModel>();
        s.AddTransient<SettingsViewModel>();
        return s.BuildServiceProvider();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try { await Services.GetRequiredService<DatabaseInitializer>().InitializeAsync(); }
        catch (Exception ex) { StartupError = ex.Message; }

        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}

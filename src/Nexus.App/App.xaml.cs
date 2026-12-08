using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Nexus.App.ViewModels;
using Nexus.Core.Abstractions;
using Nexus.Data;

namespace Nexus.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    public static string? StartupError { get; private set; }
    private Window? _window;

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
        s.AddSingleton<IGameRepository, SqliteGameRepository>();
        s.AddTransient<HomeViewModel>();
        s.AddTransient<LibraryViewModel>();
        s.AddTransient<SettingsViewModel>();
        return s.BuildServiceProvider();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try { await Services.GetRequiredService<DatabaseInitializer>().InitializeAsync(); }
        catch (Exception ex) { StartupError = ex.Message; }

        _window = new MainWindow();
        _window.Activate();
    }
}

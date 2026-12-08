using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Nexus.App.ViewModels;
using Nexus.Core.Models;

namespace Nexus.App.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; } = App.Services.GetRequiredService<SettingsViewModel>();
    public SettingsPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }

    private async void OnAddDirectory(object sender, RoutedEventArgs e)
    {
        var path = await Pickers.PickFolderAsync();
        if (path != null) await ViewModel.AddLocationAsync(path);
    }

    private async void OnScanAll(object sender, RoutedEventArgs e) => await ViewModel.ScanAllAsync();

    private async void OnRescan(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is GameLocation l) await ViewModel.RescanAsync(l);
    }

    private async void OnRemove(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is not GameLocation l) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Remove directory?",
            Content = "Games already imported from it stay in your library, and no files are deleted.",
            PrimaryButtonText = "Remove",
            CloseButtonText = "Cancel"
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) await ViewModel.RemoveLocationAsync(l);
    }

    private async void OnBackup(object sender, RoutedEventArgs e)
    {
        var folder = await Pickers.PickFolderAsync();
        if (folder != null) await ViewModel.BackupAsync(folder);
    }

    private async void OnCheck(object sender, RoutedEventArgs e) => await ViewModel.CheckIntegrityAsync();
}

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nexus.App.ViewModels;
using Nexus.App.Views;

namespace Nexus.App;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Title = "NEXUS";
        if (App.StartupError is { } err) { ErrorBar.Message = err; ErrorBar.IsOpen = true; }
        Nav.SelectedItem = Nav.MenuItems[0];
    }

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
        switch ((string)item.Tag)
        {
            case "home": ContentFrame.Navigate(typeof(HomePage)); break;
            case "library": ContentFrame.Navigate(typeof(LibraryPage), LibraryMode.All); break;
            case "favorites": ContentFrame.Navigate(typeof(LibraryPage), LibraryMode.Favorites); break;
            case "recent": ContentFrame.Navigate(typeof(LibraryPage), LibraryMode.Recent); break;
            case "settings": ContentFrame.Navigate(typeof(SettingsPage)); break;
        }
    }
}

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Navigation;
using Nexus.App.ViewModels;
using Nexus.Core.Models;

namespace Nexus.App.Views;

public sealed partial class LibraryPage : Page
{
    public LibraryViewModel ViewModel { get; } = App.Services.GetRequiredService<LibraryViewModel>();
    public LibraryPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync(e.Parameter is LibraryMode m ? m : LibraryMode.All);
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => ViewModel.SearchText = ((TextBox)sender).Text;
    private void OnPlatformChanged(object sender, SelectionChangedEventArgs e) => ViewModel.PlatformIndex = ((ComboBox)sender).SelectedIndex;
    private void OnSortChanged(object sender, SelectionChangedEventArgs e) => ViewModel.SortIndex = ((ComboBox)sender).SelectedIndex;
    private void OnInstalledToggled(object sender, RoutedEventArgs e) => ViewModel.InstalledOnly = ((CheckBox)sender).IsChecked == true;

    private void OnLayoutToggled(object sender, RoutedEventArgs e)
    {
        var carousel = ((ToggleButton)sender).IsChecked == true;
        CarouselHost.Visibility = carousel ? Visibility.Visible : Visibility.Collapsed;
        GridHost.Visibility = carousel ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnAddGame(object sender, RoutedEventArgs e)
    {
        var path = await Pickers.PickExecutableAsync();
        if (path != null) await ViewModel.ImportExecutableAsync(path);
    }

    private async void OnScan(object sender, RoutedEventArgs e) => await ViewModel.ScanAllAsync();

    private async void OnPlay(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is Game g) await ViewModel.PlayAsync(g);
    }

    private async void OnFavorite(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is Game g) await ViewModel.ToggleFavoriteAsync(g);
    }

    private async void OnEdit(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is not Game g) return;

        var editable = g.Source == GameSourceType.Standalone;
        var title = new TextBox { Header = "Title", Text = g.Title };
        var exe = new TextBox { Header = "Executable path", Text = g.ExecutablePath ?? "", IsEnabled = editable };
        var args = new TextBox { Header = "Launch arguments", Text = g.LaunchArguments ?? "", IsEnabled = editable };
        var wd = new TextBox { Header = "Working directory (blank = executable's folder)", Text = g.WorkingDirectory ?? "", IsEnabled = editable };

        var panel = new StackPanel { Spacing = 8, Width = 480 };
        panel.Children.Add(title);
        panel.Children.Add(exe);
        panel.Children.Add(args);
        panel.Children.Add(wd);
        if (!editable)
            panel.Children.Add(new TextBlock
            {
                Text = "This game starts through its launcher, so only the title can be changed here.",
                TextWrapping = TextWrapping.Wrap
            });

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Edit game",
            Content = panel,
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Remove from library",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            if (!string.IsNullOrWhiteSpace(title.Text)) g.Title = title.Text.Trim();
            if (editable)
            {
                g.ExecutablePath = NullIfBlank(exe.Text);
                g.LaunchArguments = NullIfBlank(args.Text);
                g.WorkingDirectory = NullIfBlank(wd.Text);
            }
            await ViewModel.SaveEditAsync(g);
        }
        else if (result == ContentDialogResult.Secondary)
        {
            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Remove {g.Title}?",
                Content = "This only removes it from the NEXUS library. Game files are not deleted.",
                PrimaryButtonText = "Remove",
                CloseButtonText = "Cancel"
            };
            if (await confirm.ShowAsync() == ContentDialogResult.Primary) await ViewModel.RemoveAsync(g);
        }
    }

    private static string? NullIfBlank(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

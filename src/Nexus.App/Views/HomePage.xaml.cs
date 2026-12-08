using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Nexus.App.ViewModels;

namespace Nexus.App.Views;

public sealed partial class HomePage : Page
{
    public HomeViewModel ViewModel { get; } = App.Services.GetRequiredService<HomeViewModel>();
    public HomePage() => InitializeComponent();
    protected override async void OnNavigatedTo(NavigationEventArgs e) { base.OnNavigatedTo(e); await ViewModel.LoadAsync(); }
}

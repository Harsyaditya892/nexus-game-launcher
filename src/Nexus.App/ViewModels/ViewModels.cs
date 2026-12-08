using System.Collections.ObjectModel;
using Nexus.App.Mvvm;
using Nexus.Core.Abstractions;
using Nexus.Core.Models;
using Nexus.Data;

namespace Nexus.App.ViewModels;

public enum LibraryMode { All, Favorites, Recent }

public sealed class HomeViewModel : ViewModelBase
{
    private readonly IGameRepository _repo;
    private int _gameCount;
    public HomeViewModel(IGameRepository repo) => _repo = repo;
    public int GameCount { get => _gameCount; private set { Set(ref _gameCount, value); Raise(nameof(Summary)); } }
    public string Summary => GameCount == 0
        ? "Your library is empty. Game import arrives in Phase 2."
        : $"{GameCount} games in your library.";
    public async Task LoadAsync() => GameCount = await _repo.CountAsync();
}

public sealed class LibraryViewModel : ViewModelBase
{
    private readonly IGameRepository _repo;
    private string _title = "Game Library";
    private bool _isEmpty = true;
    public LibraryViewModel(IGameRepository repo) => _repo = repo;

    public ObservableCollection<Game> Games { get; } = new();
    public string Title { get => _title; private set => Set(ref _title, value); }
    public bool IsEmpty { get => _isEmpty; private set => Set(ref _isEmpty, value); }

    public async Task LoadAsync(LibraryMode mode)
    {
        var all = await _repo.GetAllAsync();
        IEnumerable<Game> items = mode switch
        {
            LibraryMode.Favorites => all.Where(g => g.IsFavorite),
            LibraryMode.Recent => all.Where(g => g.LastPlayedAt != null).OrderByDescending(g => g.LastPlayedAt),
            _ => all
        };
        Title = mode switch { LibraryMode.Favorites => "Favorites", LibraryMode.Recent => "Recently Played", _ => "Game Library" };
        Games.Clear();
        foreach (var g in items) Games.Add(g);
        IsEmpty = Games.Count == 0;
    }
}

public sealed class SettingsViewModel : ViewModelBase
{
    public SettingsViewModel(NexusDatabase db) => DatabasePath = db.FilePath;
    public string DatabasePath { get; }
}

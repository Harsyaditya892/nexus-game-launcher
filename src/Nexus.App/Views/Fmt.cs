using Microsoft.UI.Xaml;

namespace Nexus.App.Views;

/// <summary>Formatting helpers used by x:Bind function bindings.</summary>
public static class Fmt
{
    public static string Playtime(long seconds) =>
        seconds <= 0 ? "No playtime yet"
        : seconds < 3600 ? $"{Math.Max(1, seconds / 60)} min played"
        : $"{seconds / 3600.0:0.#} h played";

    public static string LastPlayed(DateTimeOffset? d) =>
        d is null ? "Never played" : "Last played " + d.Value.ToLocalTime().ToString("d");

    public static string Star(bool favorite) => favorite ? "★" : "☆";

    public static Visibility NotInstalled(bool installed) => installed ? Visibility.Collapsed : Visibility.Visible;

    public static string Scanned(DateTimeOffset? d) =>
        d is null ? "Never scanned" : "Scanned " + d.Value.ToLocalTime().ToString("g");
}

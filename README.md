# NEXUS — Universal PC Game Launcher
Native Windows launcher (C#, .NET 8, WinUI 3, MVVM, SQLite) that unifies Steam, Epic and standalone games.
**Status:** early development. Library, import (Steam, Epic, folders, single exe), launching and playtime are implemented but unverified; artwork, themes and controller support are not yet implemented. See docs/STATUS.md for the honest per-feature state.

## Build (Windows 10 1809+ / 11)
Prerequisites: .NET 8 SDK, Visual Studio 2022 17.8+ with the ".NET desktop development" workload.
Windows App SDK is restored via NuGet (unpackaged, self-contained; no MSIX needed).

    dotnet build src/Nexus.App/Nexus.App.csproj -c Debug -p:Platform=x64
    src\Nexus.App\bin\x64\Debug\net8.0-windows10.0.19041.0\win-x64\Nexus.exe

Optional solution: `dotnet new sln -n Nexus`, then `dotnet sln add` each project in src/.
See docs/ARCHITECTURE.md. License: MIT.

## Tests

    dotnet test tests/Nexus.Tests/Nexus.Tests.csproj

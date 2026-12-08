# Implementation & verification status

"Verified" below means actually built/run. At the time of writing, NOTHING from the Phase 2 tranche has been
compiled or executed by the author of this code (no Windows/.NET available). Run `dotnet test` and report failures.

| Area | State |
|---|---|
| Phase 1 shell, SQLite schema v1 | Built and run by the project owner (reported working) |
| VDF parser, Steam scanner, Epic scanner, folder scanner, exe heuristics | Implemented + unit tests written. NOT yet run |
| Import service, duplicate prevention, missing-install detection | Implemented + unit tests written. NOT yet run |
| Launch engine (exe, args, working dir, steam:// and Epic URI), playtime tracking | Implemented + unit tests (fakes) written. NOT yet run; never tried with a real game |
| Library UI: grid, carousel, search, sort, platform filter, favorites, edit/remove, add game | Implemented. NOT compiled, NOT run |
| Settings UI: directories, rescan, DB backup, integrity check, version | Implemented. NOT compiled, NOT run |
| GitHub Actions workflow | Written. Not yet executed on GitHub |
| Game details page, recently-played/favorites rows on Home | Not implemented yet |
| Artwork (cache, manual selection, metadata) | Not implemented yet |
| Theme engine + Xbox/Nintendo/PS4 themes + persistence | Not implemented yet (settings repository exists) |
| Controller support (GameInput / SDL3) | Not implemented yet; needs hardware to verify |

## Known limitations of what exists
- Playtime is tracked only while NEXUS is running, by watching for processes under the game's install folder.
  Elevated (admin) games cannot be inspected and will record 0.
- Steam/Epic games launch through their launcher URIs; the executable/arguments fields only apply to standalone games.
- The Epic manifest format is undocumented and may change. Steam tool filtering is a heuristic list.
- Exe selection in scanned folders is heuristic (largest non-installer .exe within 3 levels).
- Removing a game directory does not remove already-imported games.

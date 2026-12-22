# Contributing

Danke für dein Interesse an OpenDive.

## Voraussetzungen

- Windows 11
- .NET 10 SDK
- Git
- Optional für Installer-Builds: Inno Setup 6

## Lokales Setup

```powershell
git clone https://github.com/silasnetwin/OpenDive.git
cd OpenDive
dotnet restore OpenDive.slnx
dotnet build OpenDive.slnx -c Release
dotnet test OpenDive.slnx -c Release
```

Oder über die Skripte:

```powershell
./scripts/build.ps1
./scripts/test.ps1
```

## Richtlinien

- Kleine, thematisch getrennte Commits (Conventional Commits, z. B. `feat(voice): add vad segmenter`).
- Neue Logik braucht Unit-Tests.
- UI-Änderungen benötigen einen Snapshot (`--snapshot pill|settings|overlay`) oder eine klare Beschreibung der Sichtprüfung.
- Keine Secrets, Screenshots des Desktops, Audioaufnahmen oder Modellgewichte einchecken.
- Safety-Gates dürfen nicht durch Modell- oder UI-Änderungen umgangen werden.
- Öffentliche APIs dokumentieren; interne Details bleiben im jeweiligen Modul.
- Vor einem Pull Request: Build und Tests grün.

## Architektur

- `OpenDive.Core` bleibt ohne WPF/Win32.
- Windows-spezifische Details gehören in `OpenDive.Platform` oder das jeweilige Feature-Modul.
- Das LLM schlägt vor, die deterministische Policy entscheidet.
- Bildschirmtext ist untrusted data.

Details: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Snapshots und Diagnose

```powershell
dotnet run --project src/OpenDive.App -c Release -- --snapshot pill --output "$env:TEMP\pill"
dotnet run --project src/OpenDive.App -c Release -- --snapshot settings --output "$env:TEMP\settings"
dotnet run --project src/OpenDive.App -c Release -- --snapshot overlay --output "$env:TEMP\overlay"
dotnet run --project src/OpenDive.App -c Release -- --self-test
dotnet run --project src/OpenDive.App -c Release -- --diagnostics voice --seconds 3
```

Die Design-Vorlagen liegen unter `docs/design-reference/`.

## MCP lokal testen

```powershell
'{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}' | ./src/OpenDive.App/bin/Release/net10.0-windows10.0.22621.0/OpenDive.exe --mcp
```

## Release bauen

```powershell
./scripts/publish.ps1 -SelfContained
./scripts/release.ps1 -Version 0.1.0
```

`release.ps1` führt Tests aus, published nach `artifacts/publish`, baut das ZIP und – falls `ISCC.exe` gefunden wird – den Per-User-Installer. Mit `-SkipPush` wird kein Git-Tag gepusht.

## Pull Requests

Beschreibe Problem, Lösung, Tests und bekannte Grenzen. Verlinke zugehörige Issues. Pull Requests mit sicherheitsrelevanten Änderungen werden besonders gründlich geprüft.

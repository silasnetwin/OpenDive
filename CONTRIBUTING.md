# Contributing

Danke für dein Interesse an OpenDive.

## Voraussetzungen

- Windows 11
- .NET 10 SDK
- Git

## Lokales Setup

```powershell
git clone https://github.com/silasnetwin/OpenDive.git
cd OpenDive
dotnet restore OpenDive.slnx
dotnet build OpenDive.slnx -c Release
dotnet test OpenDive.slnx -c Release
```

## Richtlinien

- Kleine, thematisch getrennte Commits.
- Neue Logik braucht Unit-Tests.
- UI-Änderungen benötigen einen Screenshot oder eine klare Beschreibung der Sichtprüfung.
- Keine Secrets, Screenshots, Audioaufnahmen oder Modellgewichte einchecken.
- Safety-Gates dürfen nicht durch Modell- oder UI-Änderungen umgangen werden.
- Öffentliche APIs dokumentieren; interne Details bleiben im jeweiligen Modul.
- Vor einem Pull Request: Build und Tests grün.

## Commit-Nachrichten

Empfohlen ist Conventional Commits, z. B. `feat(perception): add frame broker` oder `fix(agent): handle denied confirmation`.

## Pull Requests

Beschreibe Problem, Lösung, Tests und bekannte Grenzen. Verlinke zugehörige Issues. Pull Requests mit sicherheitsrelevanten Änderungen werden besonders gründlich geprüft.

# Midnight Manager

A small Windows tray app for people who stay up late at their PC.

- **Quiet hours.** During a night window, the app listens to your microphone. When you stay too loud for a few seconds, it warns you. It measures loudness only and never records audio.
- **Bedtime nagging.** The app nags you to go to bed. Early in the night, the nags are rare and gentle. As the night goes on, they come more often and get harder to ignore.

Status: in development. There is no release yet.

## Install

The app ships as an Inno Setup installer for Windows 10 and 11. It installs per user, needs no admin rights, and adds a Start Menu entry and an uninstaller. It uses .NET Framework 4.8, which Windows already includes.

## Development

The stack is C# WinForms on .NET Framework 4.8. All code is in `src/`. For the code layout and how each feature works, see [docs/info/architecture.md](docs/info/architecture.md).

The dev container (`.devcontainer/`) has the .NET SDK for compile checks and the Core tests:

```sh
dotnet test src/MidnightManager.Tests
dotnet build src/MidnightManager.sln
```

WinForms apps and the Inno Setup compiler run only on Windows, so you run the app and build the installer on Windows. With the .NET SDK and Inno Setup 6 installed, run:

```powershell
powershell -ExecutionPolicy Bypass -File src\build.ps1
```

The installer is written to `src\installer\Output\`.

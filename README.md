# Midnight Manager

A small Windows tray app for people who stay up late at their PC.

- **Quiet hours.** During a night window, the app listens to your microphone. When you stay too loud for a few seconds, it warns you. It measures loudness only and never records audio.
- **Bedtime nagging.** The app nags you to go to bed. Early in the night, the nags are rare and gentle. As the night goes on, they come more often and get harder to ignore.

Status: in development. There is no release yet.

## Install

The app ships as an Inno Setup installer for Windows 10 and 11. It installs per user, needs no admin rights, and adds a Start Menu entry and an uninstaller. It uses .NET Framework 4.8, which Windows already includes.

## Development

The stack is C# WinForms on .NET Framework 4.8.

The dev container (`.devcontainer/`) has the .NET SDK for compile checks only. WinForms apps and the Inno Setup compiler run only on Windows, so you run the app and build the installer on Windows.

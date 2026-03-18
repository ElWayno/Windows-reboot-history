# Windows Reboot History

Portable WinForms utility that reads the Windows System event log and shows a history of boot, shutdown, restart, and unexpected shutdown events.

## Features

- Expandable grouped view of boot, shutdown, restart, and unexpected shutdown history
- Filter by event type
- Filter by date range
- Details pane for the selected group or event
- CSV export

## Stack

- C#
- .NET 8
- WinForms

## Project layout

- `src/WindowsRebootHistory` - application source

## Build

Run:

```powershell
dotnet build .\src\WindowsRebootHistory\WindowsRebootHistory.csproj
```

## Publish a portable executable

To produce a self-contained single-file executable for Windows:

```powershell
dotnet publish .\src\WindowsRebootHistory\WindowsRebootHistory.csproj -c Release -r win-x64 --source https://api.nuget.org/v3/index.json
```

The published executable will be created under:

```text
src\WindowsRebootHistory\bin\Release\net8.0-windows\win-x64\publish
```

## Event sources used

- `Microsoft-Windows-Kernel-General` event `12` - boot
- `Microsoft-Windows-Kernel-General` event `13` - shutdown
- `User32` event `1074` - restart initiated
- `EventLog` event `6005` - event log started
- `EventLog` event `6006` - event log stopped
- `EventLog` event `6008` - unexpected shutdown
- `Microsoft-Windows-Kernel-Power` event `41` - power loss / unclean shutdown
# IFC Monitor

Production-grade Windows desktop application for monitoring multiple `IFC8.exe` instances identified by their XML configuration path. Health is determined exclusively by **ESTABLISHED** TCP connections to configured IP:port endpoints.

## Stack

- C# / .NET 8 LTS
- WPF + MVVM (`CommunityToolkit.Mvvm`)
- Dependency injection (`Microsoft.Extensions.Hosting`)
- Serilog (application log) + per-property daily logs
- Newtonsoft.Json (`config.json`)
- Self-contained single-file publish (no installer)

## Features

- Card-based dashboard with live status colors
- Background monitoring loop with non-overlapping scans
- Automatic start/restart with connection verification (5s interval, 30s timeout, 1 retry)
- Process discovery via `Win32_Process.CommandLine` (XML config path)
- Duplicate instance detection (same XML config)
- Only stops processes matching the property XML config
- Hot reload of `config.json`
- Single-instance enforcement (global mutex)
- Manual restart, refresh, settings editor, and per-property log viewer

## Status Colors

| Status | Color |
|--------|-------|
| Healthy | Green |
| Waiting | Yellow |
| Restarting | Orange |
| Failed | Red |
| Stopped | Gray |

## Configuration

The real `config.json` is **not committed** (it contains environment-specific IPs and paths and is git-ignored). A template is provided as [`IFCMonitor/config.sample.json`](IFCMonitor/config.sample.json).

To configure a deployment, copy the sample next to the executable and edit it:

```powershell
Copy-Item IFCMonitor\config.sample.json IFCMonitor\config.json
```

If `config.json` is missing at startup, the app creates a default one automatically.

```json
{
  "ScanIntervalMinutes": 5,
  "ConnectionCheckIntervalSeconds": 5,
  "ConnectionWaitSeconds": 30,
  "KillWaitSeconds": 5,
  "RetryCount": 1,
  "VerifyProtocolHealth": true,
  "MonitorProtocolWakeAttempts": 3,
  "PropertyScanDelaySeconds": 15,
  "Properties": [
    {
      "Name": "Property One",
      "Ip": "192.0.2.10",
      "Port": 5001,
      "ExpectedConnections": 2,
      "ExecutablePath": "D:\\Fidelio\\IFC8\\Ifc8.exe",
      "XmlConfigPath": "D:\\Fidelio\\IFC8\\P1\\Ifc8Config_XML.xml",
      "HealthCheckPort": 5505,
      "HealthCheckUseLocalHost": true,
      "InterfaceFamily": "PO"
    }
  ]
}
```

> IP addresses above use the RFC 5737 documentation range (`192.0.2.0/24`). Replace with your real endpoints locally — never commit them.

Changes are picked up automatically via file watcher.

## XML Link Health & Wake

Beyond TCP health, the monitor confirms the IFC8 XML link is alive by connecting to each interface's **local XML_POS listener** (loopback, e.g. `127.0.0.1:5505`) and replaying the vendor handshake `LinkStart → LinkDescription → LinkAlive`. If the link is not alive, it attempts to wake the interface (`MonitorProtocolWakeAttempts`) before restarting IFC8. Each property may run on its own local port (e.g. 5505, 5506, …); ports are auto-detected from the process, or set `HealthCheckPort` per property.

## UI Lock

The dashboard starts **locked** to prevent accidental restarts. Enter the PIN to unlock; it re-locks automatically after 2 minutes of inactivity. While locked, only **View Log** is available.

## Logging

- Application log: `Logs\application-YYYY-MM-DD.log`
- Property logs: `Logs\<PropertyName>\YYYY-MM-DD.log`

Each property log includes timestamps, old/new PID, retry count, elapsed connection time, failures, and recoveries.

## Adaptive Timing Engine (V3)

The monitor learns per-property startup behavior and replaces fixed delays with adaptive predictions.

- **Project:** `IFCMonitor.Timing` (reusable class library)
- **Persistence:** `TimingProfiles.json` (auto-saved after each successful restart)
- **Learning:** Rolling history of last 30 successful restarts per property
- **Prediction:** Exponential moving average + adaptive safety margin (1–3s)
- **Outliers:** Median Absolute Deviation filtering
- **Calibration:** First 5 successful restarts → then Adaptive mode

### Restart flow

1. Adaptive cooldown after stop
2. `ApplicationReadyService` — input idle, main window, responsiveness, CPU stabilization
3. Adaptive dialog delay → click Yes
4. Adaptive protocol delay
5. Adaptive TCP connection timeout
6. Record metrics and update predictions

### UI

- **Timing** button on main dashboard — per-property stats, export CSV/JSON, reset learning
- **Test Restart** — uses the same adaptive coordinator with live step reporting

### Timing metrics logged

Predicted startup, actual startup, prediction error, confidence, updated prediction

## Dialog Automation

After each process launch, IFC Monitor watches for known modal dialogs for up to `DialogMonitorTimeoutSeconds` (default 10).

Initial supported dialog:

- **Title:** contains `Error in [IFC8MDI]`
- **Content:** contains `SessionId`
- **Action:** click **Yes** (UI Automation → Win32 `BM_CLICK` → keyboard fallback)

### Test Restart

Each property card includes a **Test Restart** button that:

1. Stops the property process
2. Starts it again
3. Handles the confirmation dialog automatically
4. Verifies TCP connections
5. Shows each step live in a diagnostic window

## Build

```powershell
cd e:\Dev\IFC-Monitor
dotnet restore
dotnet build -c Release
```

## Publish (single EXE)

```powershell
dotnet publish IFCMonitor\IFCMonitor.csproj `
  -c Release `
  -p:PublishProfile=win-x64-singlefile
```

Output: `publish\IFCMonitor.exe`

Copy `config.json` beside the executable on the target server.

## Deployment Notes

- Supported: Windows Server 2019/2022, Windows 10/11
- No installer required — run `IFCMonitor.exe` directly
- Ensure the service account can start `Ifc8.exe` and read XML configs
- WMI access is required for process command-line discovery

## Architecture

```
Models/          Domain models and runtime state
Services/        Process, network, monitor, logging, config
ViewModels/      MVVM presentation logic
Views/           WPF windows
Converters/      Status-to-UI bindings
Helpers/         Single-instance guard
```

Services are interface-based and suitable for unit testing with mocked dependencies.

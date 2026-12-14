<p align="center">
  <h1 align="center">Basalt Tray</h1>
  <p align="center">A tray icon and Windows service for a <a href="https://github.com/jesdga95/basalt">Basalt</a> inference server</p>
</p>

## Features

### Service

- `basalt serve` as a Windows service under its own low-privilege account
- Start with Windows or on request

### Tray

- Server state by icon color
- Server start and stop, model load and unload
- Web UI and server log from the menu
- Service install, removal and start type from the menu

## Command line

```powershell
basalt-tray.exe install --basalt-dir <basalt-folder>   # --auto-start starts the service with Windows
basalt-tray.exe                                        # tray icon
basalt-tray.exe configure --auto-start                 # start the service with Windows
basalt-tray.exe configure                              # start the service on request
basalt-tray.exe uninstall
```

Start `install` from a prompt without administrator rights. The program gives the service account access to the Basalt folder with your rights, then asks for elevation to register the service.

## Signed updates

Updates install only releases whose manifest carries the GPG signature of the ODDBIT STUDIO release key. GPG signing key fingerprint: `2D0B01C4BDAAF32BA376AE1E793239019CE4CF26`. The public key is at <https://oddbit.io/signing-key.asc>.

Each downloaded package is verified against the signed SHA-256 before installation, including packages already cached locally.

## Requirements

- Windows 10 version 1809 or later, x64
- An unpacked [Basalt](https://github.com/jesdga95/basalt) release
- [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet/10.0) (for building)
- Visual Studio "Desktop development with C++" workload (for the Native AOT publish)

## Building

```powershell
dotnet build BasaltTray.slnx
dotnet test
dotnet publish BasaltTray -c Release -o publish
```

## Versioning

Basalt Tray release numbers follow [Semantic Versioning 2.0.0](https://semver.org/).

## License

Licensed under the [GNU General Public License v3.0](COPYING).

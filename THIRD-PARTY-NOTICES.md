# Third-party notices

DOTLINE includes the following third-party packages in its Windows x64 release. Package versions are taken from the resolved application dependency graph. The linked upstream repositories/package metadata identify the corresponding source and license. DOTLINE does not modify these packages.

| Component | Version | License | Source | License file in this repository |
|---|---:|---|---|---|
| LibreHardwareMonitorLib | 0.9.6 | MPL-2.0 | [Source at packaged revision](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/3d331e3370efb858411f19511373eff65a218701) | `licenses/LibreHardwareMonitorLib-0.9.6/LICENSE-MPL-2.0.txt` |
| BlackSharp.Core | 1.0.7 | MPL-2.0 | [Blacktempel/BlackSharp](https://github.com/Blacktempel/BlackSharp) | `licenses/LibreHardwareMonitorLib-0.9.6/LICENSE-MPL-2.0.txt` |
| DiskInfoToolkit | 1.1.2 | MPL-2.0 | [Blacktempel/DiskInfoToolkit](https://github.com/Blacktempel/DiskInfoToolkit) | `licenses/LibreHardwareMonitorLib-0.9.6/LICENSE-MPL-2.0.txt` |
| RAMSPDToolkit-NDD | 1.4.2 | MPL-2.0 | [Blacktempel/RAMSPDToolkit](https://github.com/Blacktempel/RAMSPDToolkit) | `licenses/LibreHardwareMonitorLib-0.9.6/LICENSE-MPL-2.0.txt` |
| HidSharp | 2.6.4 | Apache-2.0 | [HidSharp](https://software.seekye.com/hidsharp) | `licenses/HidSharp-2.6.4-LICENSE.txt` |
| Mono.Posix.NETStandard | 1.0.0 | MIT | [mono/mono.posix](https://github.com/mono/mono.posix) | `licenses/Mono.Posix.NETStandard-1.0.0-MIT.txt` |
| System.Management | 10.0.15 | MIT | [.NET source](https://github.com/dotnet/dotnet) | [MIT license](https://licenses.nuget.org/MIT) |
| System.IO.Ports | 10.0.3 | MIT | [.NET source](https://github.com/dotnet/dotnet) | [MIT license](https://licenses.nuget.org/MIT) |
| .NET runtime and Windows Desktop runtime | 10.0.12 | Windows .NET Library License and Windows SDK License for certain included binaries; MIT for remaining files, plus third-party terms | [.NET Windows license information](https://github.com/dotnet/core/blob/main/license-information-windows.md) | `licenses/dotnet-10.0.12/` |

LibreHardwareMonitor's upstream third-party notices are reproduced in [`licenses/LibreHardwareMonitorLib-0.9.6/THIRD-PARTY-NOTICES.txt`](licenses/LibreHardwareMonitorLib-0.9.6/THIRD-PARTY-NOTICES.txt). They include notices for third-party code and data distributed within that package, including PawnIO.Modules under LGPL-2.1. The source and full terms are available from the exact upstream revision linked above. Preserve this notice and the accompanying license files when redistributing the release.

The runtime and WPF notice files are copied from the .NET 10.0.12 upstream source repositories into `licenses/dotnet-10.0.12/`. The .NET on Windows informational page identifies which runtime files use the Microsoft .NET Library License, Windows SDK License, and MIT license; it links to the applicable terms. The license information page is informational, not itself a license. The pinned SDK 10.0.401 resolved .NET 10.0.12 for this build.

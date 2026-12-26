# UniversalSend-Extended

[![](https://img.shields.io/badge/powered_by-dsh-4D6BFE?style=flat-square&logo=deepseek&logoColor=white)](https://github.com/deepseek-ai/deepseek-harness)

A third-party LocalSend client for UWP and Windows 10 Mobile.

UniversalSend Extended is a fork of [Pigeon-Ming/UniversalSend](https://github.com/Pigeon-Ming/UniversalSend). It implements the LocalSend v2.2 protocol and recreates most features of the official LocalSend app for everyday transfers.

The protocol core lives in a separate repository, [UniversalSend-Protocol](https://github.com/iwinoid/UniversalSend-Protocol). It is a new v2.2 implementation written for this fork.

## Features

- **Local discovery**: find LocalSend peers on the same local network.
- **Send**: send files, folders, and text to another device. Single text messages use the LocalSend inline message format.
- **Receive**: accept or decline incoming requests. Messages appear as text in the request and in history. Select the folder for saved files.
- **Quick Save and Favorites**: save files from all devices, favorites only, or no device. Pin the TLS fingerprints of favorite devices.
- **Transfer progress**: see per-file progress. Cancel a transfer or retry a failed file.
- **PIN protection**: require a PIN for incoming transfers. Senders must enter the PIN.
- **HTTPS and mutual TLS**: encrypt transfers with self-signed certificates and certificate pinning.
- **Fingerprint verification**: compare a combined fingerprint with the other user. The page uses text, not icons.
- **History and Share Target**: review received files and text. Share files and text from other apps.
- **Share via link**: share queued files through a browser download page. The page shows a QR code and lets you select the network interface. This mode uses plain HTTP and has no PIN.
- **Auto Finish and checksum verification**: close a completed transfer page automatically. Turn SHA-256 verification of incoming files on or off under Settings → Receive.
- **Device identity and languages**: set the device name, type, model, and port. Use Simplified Chinese or English, following the system language.

The project is in development. [Status](#status) lists open work and behavior that is not yet verified on a device.

## Install

Download the ARM package, certificate, and dependency package from [GitHub Releases](https://github.com/iwinoid/UniversalSend-Extended/releases).

1. Download `UniversalSend_1.0.4.0_ARM-signed.appx`, `UniversalSend-release.cer`, and `UniversalSend_1.0.4.0_ARM-dependencies.zip`.
2. Import `UniversalSend-release.cer` into the device's Trusted People certificate store. On the device, open the file and select Trusted People.
3. Install `Microsoft.NET.Native.Framework.1.7.appx` and `Microsoft.NET.Native.Runtime.1.7.appx` from the dependency package.
4. Install `UniversalSend_1.0.4.0_ARM-signed.appx`.
5. Start the app. On the Receive page, select a folder for saved files.

The release package uses a self-signed code-signing certificate for `CN=UniversalSend Extended`. It is not issued by a public certificate authority. Trust the bundled certificate before installation.

You can also build the app from source. Open [src/UniversalSend.sln](src/UniversalSend.sln) in Visual Studio 2019. Select `Release` and `ARM` or `x86`, then build. The unsigned `.appx` package is written under `src\UniversalSend\AppPackages`. Sign it with a certificate whose subject matches `Publisher` in [Package.appxmanifest](src/UniversalSend/Package.appxmanifest).

To run the protocol tests:

```powershell
git clone https://github.com/iwinoid/UniversalSend-Extended.git
cd UniversalSend-Extended
dotnet test tests\UniversalSend.Protocol.Tests\UniversalSend.Protocol.Tests.csproj --nologo
```

### Dependencies

- Visual Studio 2019 16.11 with the UWP workload and .NET Native 1.7
- Windows 10 SDK 10.0.19041.0
- .NET SDK 10 for the protocol tests

## Usage

```text
1. Start UniversalSend Extended on two devices on the same local network.
2. Open Receive on the receiving device.
3. Open Send on the sending device and select files, a folder, or text.
4. Select the receiving device.
5. Confirm the transfer on the receiving device.
```

To send from the official LocalSend app, open Receive in UniversalSend Extended and select this device under Nearby devices. To share content from another app, select Share and then UniversalSend Extended.

To require a PIN for incoming transfers, set one under Settings → Receive → Require PIN. Senders must enter this PIN when prompted.

To compare a fingerprint, select Verify next to a device. For an incoming request, select Verify sender. Compare the combined fingerprint with the other device. The Verify page requires HTTPS.

To share files through a browser, add files to the send queue and select Share via link. Keep that page open. If the device has more than one IPv4 address, select the network under Share on. Other devices can scan the QR code or open the shown URL. Stop sharing or leave the page to restore the normal receiver.

To close a completed transfer automatically, enable Auto Finish under Settings → Receive. The page closes after a three-second countdown when the transfer has no errors. If you disable Verify checksums when receiving files, the app skips SHA-256 verification of incoming files.

The app must run in the foreground to receive files. Windows suspends the app in the background and stops its server. Keep the app open during a transfer or while sharing a link.

## Status

The project is in development. These items are incomplete or not verified:

- The verification page shows a text-only combined fingerprint. It does not show the icon mode of the official app.
- Share via link is a basic download page. It has no PIN, no approval for each request, and no browser upload or receive-via-link flow.
- The official v3/WebRTC transport is not implemented. The app uses the stable v2.2 protocol.
- These paths are implemented but not verified on a device: the Auto Finish countdown, the Verify checksums toggle, the English UI, task-list progress updates, and staged scanning.
- Server request timeouts are not implemented. HTTP keep-alive is not used. The app is intended for trusted local networks. The server accepts up to 64 connections in total and 8 from each peer.
- The WinRT certificate-store and HTTP transport path still needs device testing. Host tests cover its certificate acceptance policy.
- A background receiver is not available. The server stops when Windows suspends the app.

Version 1.0.4 ARM package is built and signed with the self-signed release certificate. Version 1.0.4 was deployed and started on a Lumia 950 XL (Windows 10 Mobile 15254.603), and text messages were confirmed to work. Version 1.0.3 was checked for startup, TLS, discovery, and the default checksum setting. Earlier version 1.0.2.11 checks covered `/v2/info` and Share via link. The page loaded, the QR code scanned correctly, and a 437,803-byte PNG downloaded at the declared size. Device checks also confirmed the Share Target for files and text, favorite fingerprint pinning, quick save, cancel, retry, the PIN challenge, and the Verify page. The last full LocalSend-to-LocalSend file transfer test used version 1.0.2.7.

HTTPS uses self-signed certificates and certificate pinning. Discovery can contact an unknown peer without a pinned fingerprint. File and session requests require a pinned fingerprint.

Share via link uses a temporary plain HTTP server and the LocalSend `prepare-download` and `download` endpoints. It does not use HTTPS because browsers reject the app's self-signed certificate. Host tests cover the QR encoder and the web-share endpoints. An independent QR decoder also verified the QR output.

## Contributing

This is a personal fork of [Pigeon-Ming/UniversalSend](https://github.com/Pigeon-Ming/UniversalSend). Changes stay in this fork and are not sent to the upstream repository. Pull requests are not accepted. For questions or bug reports, contact [@iwinoid](https://github.com/iwinoid) on GitHub.

## License

MIT. See [LICENSE](LICENSE). Copyright (c) 2025 Pigeon-Ming and the authors of this fork.

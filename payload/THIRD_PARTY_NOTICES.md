# PaqetFire third-party notices

PaqetFire distributes the following independently maintained engine payloads as
an aggregate. Each engine remains under its upstream license.

## Paqet v1.0.0-alpha.21-a2

- Project: https://github.com/4H1R/paqet, a fork of https://github.com/hanselime/paqet
- Exact source: https://github.com/4H1R/paqet/tree/v1.0.0-alpha.21-a2
- License: MIT

## ProxiFyre 2.10.1

- Project: https://github.com/wiresock/proxifyre
- Exact source: https://github.com/wiresock/proxifyre/tree/v2.10.1
- License: GNU Affero General Public License v3.0

The corresponding source for the bundled ProxiFyre release is available at the
exact-source link above at no charge. PaqetFire does not remove or restrict any
rights granted by the AGPL-3.0 license.

## Xray-core 26.11.9

- Project: https://github.com/XTLS/Xray-core
- Exact source: https://github.com/XTLS/Xray-core/tree/v26.11.9
- License: Mozilla Public License 2.0

PaqetFire uses Xray only as a local routing-policy engine. The bundled
`geoip.dat` and `geosite.dat` files are the unmodified files from the official
Xray Windows release, built by https://github.com/XTLS/Xray-rules-dat from
IPinfo Lite and v2fly/domain-list-community data; see that project for their
sources and licenses.

## Downloaded routing data

When updated routing data is enabled, the broker downloads `geoip.dat` and
`geosite.dat` from https://github.com/FDeghy/Iran-v2ray-rules on the
user's machine. Those files are not part of the PaqetFire installer. The
project is licensed under GPL-3.0, and its upstream sources keep their own
licenses; see the project page.

## Exit engines

Neither exit engine is part of the PaqetFire installer.

- **Psiphon tunnel core** (console client, binaries commit 5a650eb) is downloaded
  on the user's machine, when they ask for it, from
  https://github.com/Psiphon-Labs/psiphon-tunnel-core-binaries/blob/5a650eb27b17e444ce04be2ad41a1ea2bdad576b/windows/psiphon-tunnel-core-i686.exe
  and accepted only with its pinned SHA-256. It is licensed under GPL-3.0; its
  source is at https://github.com/Psiphon-Labs/psiphon-tunnel-core/tree/f58f61c2c117bb1ae93b23c4330d6a9cb1c2b109.
  The client connects to the Psiphon network operated by Psiphon Inc., whose
  terms apply to that service.
- **OpenVPN** is the user's own OpenVPN Community installation from
  https://openvpn.net/community-downloads/, licensed under GPL-2.0. PaqetFire
  ships no OpenVPN files or drivers.

## Packet drivers

Paqet requires Npcap. The free Npcap installer is not redistributed because its
license does not grant general redistribution rights. PaqetFire detects an
existing Npcap installation and can be built with a separately licensed Npcap
OEM payload.

ProxiFyre requires Windows Packet Filter. Its project and signed installers are
available from https://github.com/wiresock/ndisapi.

# Paqet integration

## Pinned runtime

PaqetFire pins the Windows x64 Paqet payload to `v1.0.0-alpha.26` of the
[4H1R/paqet](https://github.com/4H1R/paqet) fork
(`3f670a96d695a226fb0ece3b469e9b2ff416d284`), which is upstream
`hanselime/paqet` `v1.0.0-alpha.21` plus transport performance work, client
pool and configuration-loading fixes, and a leaner packet path: a hand-written
packet encoder and decoder, payloads handed to KCP straight from the capture
buffer, one goroutine per relayed connection, idle sockets releasing their copy
buffers, allocation-free SOCKS5 UDP, and freed memory returned to the OS when
traffic goes quiet. alpha.23 adds a send window that follows the measured rate of
the route instead of always filling it, cheaper ACK handling, TCP half-close, and
new streams avoiding a connection the server went silent on. alpha.24 keeps that
window from getting stuck at a very low speed after light traffic, or after delay
and loss the connection did not cause. alpha.25 paces what it sends, shares one
ACK packet between packets that arrive together, speeds up AES-GCM on CPUs
without PCLMULQDQ, and raises the default windows to 8192 packets and the
buffers to 8 MiB per stream and 64 MiB per connection. alpha.26 sends requests
and the first 16 KB of every transfer ahead of bulk data, opens streams on the
connection that transfers least, announces the receive window when a stream
opens, and queues UDP bursts instead of dropping them. The release binary
is 14,033,920 bytes with SHA-256:

`068232F677313ADF73143B7E96B6660B2DCE7D722CE8D82FEB5F1C7F795E855B`

Since alpha.22 the fork numbers its releases itself, so its `v1.0.0-alpha.22` and
later are not upstream releases of the same name. The wire protocol is unchanged, so
the fork interoperates with upstream servers and clients in every combination;
the server still needs the same key, KCP mode, MTU, and FEC shards. The send
window only affects the side that sends, so downloads gain from it once the
server is updated too. alpha.22 servers can give each user a key of their own;
that needs `aes-128-gcm` on both ends and nothing else on the client.

The release artifact must be downloaded from the fork's GitHub release, not
copied from an existing machine. Release automation independently verifies the
published archive digest and the extracted executable's size and digest in
`payload/payload-manifest.json`.

Runtime invocation is:

```text
paqet_windows_amd64.exe run -c <broker>\payload\engines\paqet\x64\config.yaml
```

The broker owns that child process, captures bounded stdout/stderr logs, hashes
the executable through a handle that blocks writes and deletes until the process
has started, refuses a SOCKS endpoint that is already occupied, and terminates
the whole process tree on disconnect. Readiness polls the Windows TCP listener
table every 50 ms, then requires a real SOCKS5 greeting on its loopback port
(`127.0.0.1:1080` unless it moved, see
[Local engine ports](architecture.md#local-engine-ports)) within 500 ms per
attempt. Paqet opens that port only after it has opened its packet capture and
its connections to the server. When it is not ready in time, the error says
whether the process was still running, whether the port was listening and who
held it, and what Paqet last printed; Xray's readiness timeout reports the same. Paqet and Xray start at the same time; ProxiFyre
starts only after both are ready. Paqet runs in a kill-on-close
job object, so it also ends if the broker crashes. Startup does not probe
UDP-associate; the on-demand connection verification report does.

## Configuration support

`PaqetProfile`, `PaqetConfigurationValidator`, and `PaqetYamlConfigurationWriter`
cover the client options of Paqet v1.0.0-alpha.26:

- SOCKS5 listen endpoint and optional username/password authentication;
- TCP/UDP port forwards;
- IPv4 and optional IPv6 capture details, TCP flag cycling, and PCAP buffer;
- connection count and IPv4 source port;
- KCP presets and manual controls, MTU/windows, write/ACK delay, all upstream
  encryption choices, SMUX buffers/keepalives, and optional FEC shards.

The Connection page exposes server, key, interface, KCP preset and flags.
Advanced transport settings additionally expose logging, IPv4 source port,
optional IPv6 capture details, PCAP buffering, connection count, and all KCP
tuning fields through `PaqetAdvancedOptions`. These settings survive save,
duplicate, switch, protected storage, and portable exports. Null numeric/boolean
values are deliberately omitted so the bundled engine supplies its defaults.
That includes the KCP windows: before alpha.25 PaqetFire wrote blank
receive/send windows as 1024/512 packets, because Paqet's client defaults of
512/128 capped a 150 ms route at roughly 37/9 Mbit/s. alpha.25 defaults both to
8192 packets (the send window stays 128 in manual mode without `nocongestion: 2`)
and paces what it sends, so the fallback would now cap the route. Windows are
upper bounds: the presets use `nocongestion: 2`, which keeps in flight
only what the route was measured to carry. What a server still on alpha.24 or
older sends is limited by its own send window, 1024 packets by default. Manual mode also accepts 0 (TCP-like)
and 1 (always the full window). `smuxbuf` defaults to 64 MiB and `streambuf` to 8 MiB; a profile that
still sets the old 4 MiB default can let two paused streams stall the others.
Logging defaults to `warn` because `info` records every SOCKS destination.
Existing profiles keep their saved log level. Manual controls are disabled when
a preset would override them. The app offers the documented manual ranges; its
keepalive inputs use positive seconds up to one day. Blank fields select
defaults instead of upstream's zero sentinel. Optional low-level port-forward
rules remain a writer capability, separate from packet tuning. The `transport.tcpbuf` and `transport.udpbuf` fields that appear
in older upstream examples do not exist in the pinned version and are not written.

The fork logs unknown or misplaced configuration keys as a warning instead of
ignoring them silently, and warns when manual KCP controls are set with a
preset mode; the writer emits neither. Its optional `log.stats_interval` and
`network.dscp` (default 46) keys are not written, so the engine defaults apply.
PaqetFire does not parse Paqet's log output, so the fork's per-second
`retrans=`/`lost=` statistics format, and the `capture_drops=` field a2 adds to
it, do not affect it.

a2 adds `network.pcap.backend` (`auto`, `afpacket`, `libpcap`). `auto` selects
AF_PACKET on Linux and Npcap elsewhere, and `afpacket` is rejected on Windows,
so the writer omits the key. a2 also logs a warning when `transport.kcp.mtu`
plus 60 bytes of IPv4/TCP headers (80 with IPv6) exceeds the interface MTU,
because such packets are dropped and the tunnel stalls once data flows. The
app's MTU field still accepts up to 1500 and does not check the interface.

SOCKS listener wiring remains owned by the application. The listener requires
the broker's engine credentials, generated once and stored DPAPI-protected in
`%ProgramData%\PaqetFire\engine-credentials.json`; Xray's Paqet outbound, the
live-statistics probe, and ProxiFyre's link to Xray use the same credentials.
The readiness probe offers both no-auth and username/password so it only checks
that a SOCKS5 server answers.

A server host name is resolved by the broker before Paqet starts, querying all
of the adapter's resolvers in parallel from the broker's own socket (first
answer wins, 1.5 seconds overall), then the Windows resolver, then the last
address that worked. Transport restarts reuse the last resolved address without
a lookup, and that address is kept in the broker's protected state so it
survives a service restart. Paqet resolves a host name once at
startup through Windows, whose lookups ProxiFyre may be capturing into a route
that is not up yet, as during a transport restart or a kill-switch guard.

When updating the pinned release, re-audit the client schema in the fork's
[`internal/conf`](https://github.com/4H1R/paqet/tree/a6af20f7dfa0b86a80029d30b8da0517a3fcd769/internal/conf)
rather than cached web examples, and align the validator's ranges with it.

## Tunnel watchdog

Paqet keeps running and retrying when its server stops answering, so process
state alone would report a dead route as connected. The broker probes right
after every connect and transport restart, then sends a HEAD request on a fresh
SOCKS stream through Paqet every 10 seconds, to `cp.cloudflare.com` and
`connectivitycheck.gstatic.com` in parallel, with a 4-second reachability
timeout. After a failure it re-probes every 3 seconds, so three consecutive
failures, and a stalled tunnel, are detected in about 12 seconds. A successful
live-statistics latency check or growing Xray download counters within the last
5 seconds count as success, so a busy tunnel is not restarted for a slow probe.

On a stall the broker re-detects the network, rewrites the engine
configurations, and restarts Paqet, plus Xray only if its own configuration
changed. ProxiFyre keeps running, so routed traffic fails closed rather than
going direct. Restart backoff doubles from 10 seconds to 60 seconds (5 minutes
while Windows reports no network) and resets on success or a network change.

## Recovery and network changes

The broker, not the desktop app, keeps the route the user asked for:

- If Paqet exits or faults while Xray and ProxiFyre are running, only Paqet is
  restarted, after 1, 2, 5, 10, then every 30 seconds. After five attempts
  without a confirmed healthy tunnel (about 18 seconds), the route is released
  to its configured safe state: the kill-switch guard or a full disconnect. A
  network change or resume re-arms recovery.
- Network address changes are debounced for 1.5 seconds and compared by
  fingerprint (interface, IPv4 address, gateway and its MAC, DNS servers, hotspot
  address). Only engines whose generated configuration changed are restarted;
  ProxiFyre never is. When Xray restarts, the Windows DNS cache is flushed
  because FakeDNS placeholders belong to the Xray process that issued them.
  A wanted route that is down is retried as soon as the change is handled.
- Resume from sleep always restarts Paqet, whose KCP session is stale by then.
- The intent to stay connected and the active profile are kept in
  `%ProgramData%\PaqetFire\broker-state.json` (DPAPI, SYSTEM and
  Administrators only), so a restarted broker reconnects by itself. A user
  disconnect, factory reset, or failed explicit connect clears it.

Automatic adapter selection follows the Windows route to the server
(`GetBestInterfaceEx`), falling back to Ethernet before Wi-Fi. The gateway MAC
comes from the neighbor table first, then up to three ARP requests 500 ms apart.

After a connect, a background request through Paqet to an IPv6 literal checks
whether the server has IPv6 egress. The result is remembered per server; when
it has none, later connects stop handing applications AAAA records, which would
otherwise stall before falling back to IPv4. The running Xray is not restarted
for this.

## Licensing boundary

- Paqet is MIT licensed and can be redistributed when its copyright/license
  notice is included (`payload/licenses/Paqet-MIT.txt`).
- paqctl is AGPL-3.0. PaqetFire does not need to ship or invoke paqctl: the small
  Windows script's network discovery and configuration behavior is implemented
  independently in the broker. Copying paqctl code into PaqetFire would add
  AGPL source-distribution and notice obligations.
- Npcap is not open source and the free installer explicitly forbids
  redistribution. A public all-in-one installer may only bundle Npcap after an
  Npcap OEM redistribution license or written open-source redistribution grant
  is obtained. Without that grant, detect Npcap and direct the user to the
  official interactive download; do not put the free installer in the MSI.

The Npcap restriction applies even when PaqetFire is free and earns no revenue.

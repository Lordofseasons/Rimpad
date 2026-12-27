# Preview 12 verification

The Windows x64 build passed 725 local checks, including session event handling, startup cancellation, live trace bounds, theme changes and button focus. Setup verification and the removal fixture passed. Global shortcut registration was denied in the test environment. Follow the [desktop checklist](INSTALL.md#desktop-acceptance-checklist) on each target machine.

## Preview 12 measurements

Windows 11 build 26300, 28 logical processors, .NET 10.0.16, one touchpad connected. The hidden app with interception paused used 0.125 CPU seconds over 60.057 seconds (0.0074% of total machine CPU). The accelerated run finished 3,600 simulated holds, 219,600 frames and 1,200 expected shape matches in 3.10 seconds. Peak private growth after the first 300 holds was 5.63 MiB. Sampled handle count stayed at 530. Across 240 hidden WPF layout samples, p95 was 48.15 ms and maximum was 60.95 ms. This does not measure end-to-end latency. [Raw benchmark](preview12.txt)

Preview 11 and Preview 12 produced byte-identical settings after loading and saving an isolated copy of the existing profile. A real upgrade still needs verification. The [release checklist](RELEASE-CHECKS.md) covers the remaining desktop tests, five real restarts and overnight observation. No stable release decision has been made.

## Historical benchmarks from 0.7A


25 December 2026 | Phase 7 | Unsigned, framework-dependent x64 build

**Decision — keep in preview.** The packaged executable returned exit code 0 for `--test`. The build runner passed 251 checks. Live hotkey registration was denied in the test session and the read-only brightness probe failed. Both are separate from the automated check count. Verify both in a regular desktop session before relying on this build.

## What changed

A stress test alternating overlay sizes ran out of memory. The last sample showed 751 MB of private memory at 2,700 accelerated cycles. A shorter comparison isolated the growth to the overlay. After 900 cycles the full test used 307 MB, the overlay alone used 312 MB and the core alone used 81 MB.

The transparent WPF host now stays at 300 × 56 device-independent units. Only the visible card changes size. The same 900-cycle comparison used 86 MB after the fix. This reproduces a stress failure with a hidden window. It does not establish how often users would have encountered it in ordinary use.

## Measurements

Windows 11 build 26300, Intel Core i7-14700HX, 28 logical processors, .NET 10.0.16. One Precision Touchpad connected (093A:3807). [Reproduction steps](BUILD.md).

- **Idle CPU — automated pass.** After five seconds of warm-up with the settings window hidden, raw input connected and interception paused, the process used 0.0781 CPU seconds over 60.064 seconds. Dividing by elapsed time and 28 processors gives 0.0046% of total CPU, below the 1% goal. The second run measured 0.0037%.
- **Accelerated replay — automated pass.** 3,600 holds, 219,600 generated frames, 1,200 expected shape matches in 3.01 seconds. From cycle 300 to the end, private memory grew from 84.5 to 90.3 MB. The peak increase was 5.8 MB. Handle count stayed at 510. [Accelerated samples](accelerated.txt).
- **Layout timing — proxy only.** Across 240 generated button events, median latency was 31.43 ms, p95 was 48.14 ms and maximum was 48.92 ms. The stopwatch starts before the gesture engine begins, then stops after hidden WPF layout on a 40 ms dispatcher timer. The 50 ms target covers actual frame receipt to UI update. This test omits raw input delivery, hook processing, worker actions and visible rendering.
- **One-hour replay** — Automated pass in 3,600.05 seconds. All 3,600 releases, 219,600 frames and 1,200 expected shape matches completed. Private memory fell from 95.0 MB at minute five to 85.8 MB at minute 60. Handles fell from 509 to 439. The subsequent 240 layout samples measured 31.47 ms median, 48.04 ms p95 and 62.17 ms maximum. [Paced samples](paced.txt).

Each cycle routes simulated activation, queues 61 generated frames, processes the lift and key release, checks the return to idle and lays out one feedback card. The six cases rotate through volume, brightness, seek, buttons, circle and check mark. The paced test runs one cycle per second with frames in bursts. The harness samples private bytes, live managed bytes after collection and process handles every 300 cycles. Its 64 MiB growth alarm is a regression guard. Inspect the trend separately. Neither run intercepts live input or changes system controls.

## Recognition

Generated examples only. Rows show expected classes and columns show predictions.

| Input | Circle | Check mark | Rejected |
| --- | ---: | ---: | ---: |
| Circle | 20 | 0 | 0 |
| Check mark | 0 | 20 | 0 |
| Negative | 0 | 0 | 100 |

Independent human trials remain open. Use the practice panel without executing actions. Record 20 fresh attempts per shape and 100 unrelated strokes without tuning on them. Require at least 18 correct per shape and fewer than five false accepts.

## Acceptance record

Prior manual confirmations cover earlier previews on one laptop. The tester subsequently confirmed normal operation of 0.7A on the target laptop. This covers the requested smoke check. The full matrix below records the original automated test scope. No independent DPI, latency or accuracy measurements were reported. See [Phase 8](INSTALL.md) for installer testing.

| Area | Evidence | Remaining checks |
| --- | --- | --- |
| Paused and released input | Automated pass for disabled state, release and fresh press | Normal keyboard and pad use on 0.7A |
| Pointer suppression | Verify both activation paths on hardware | External mouse, scrolling and unintended native gestures |
| Windows shortcuts | Right Ctrl and Win+Shift+F23 both activate | Plain Win, Win+D and Win+E outside activation |
| Key combinations | Automated pass for repeats, bypass and 100 simulated cycles | Both Win keys, modifiers and 100 physical cycles |
| Emergency recovery | Automated pass for watchdog and worker stall. Live registration failed with access denied | Esc, Ctrl+Alt+F11, unavailable key and blocked UI |
| Interrupted sessions | Automated pass for reset, missing lift and queue overflow | Lock, resume, removal, missed key-up and quit |
| Contact safety | Automated pass for stale input, contact order, duplicate lift and cancellation | Real multi-finger interruption |
| System actions | Automated pass for seek bounds and missing capability. Earlier manual brightness pass. Current read-only probe failed | Live media, unsupported sessions and display changes |
| Overlay | Automated pass for styles, compact layouts and fade | Click-through, focus and placement at 100%, 125%, 150%, 200% and mixed DPI |
| Latency | Synthetic timing above | Instrument live frame receipt through UI update |
| Recognition | Automated pass on generated samples | Independent trials above |
| Resource use | Idle CPU passed. Replay measurements above | One hour of ordinary mixed use with live hooks and system actions |
| Settings | Automated pass for interrupted save, corrupt recovery and future schema retention | Restart and review saved bindings |
| Local replay | Automated pass for deterministic contact replay and malformed input | Full offline raw HID replay without hardware and privacy audit |
| Installation | Packaged self-test passed | Clean install, standard-user launch, single instance, optional startup and removal |

## First live check

Quit the previous tray instance. Save open work and launch Rimpad as a standard user. Follow the touchpad check before enabling. If registration fails, leave Rimpad paused.

1. Repeat with each input. With the pad untouched, hold the activation key and press Esc. Verify pointer recovery and paused status. Re-enable and repeat with Ctrl+Alt+F11.
2. Re-enable and alternate the volume, brightness, top shortcut and drawing overlays. Check that every card is fully visible and focus stays in the original window.
3. Release the activation key. Confirm immediate normal pointer movement, no Start menu and no stuck modifiers. Quit from the tray and verify that ordinary shortcuts still work.

Historical 0.7A executable SHA-256

`6E70FA3A7C4AB521C2A45D43A43309A869C04575E8FBEE35420FD26467F7C26A`


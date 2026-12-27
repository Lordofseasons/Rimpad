# Preview 12 session recovery

Save the active pad identity in memory at enable. Stop input on suspend or lock. An interactive wake or unlock may request fresh checks on that same pad. A background wake alone never grants activation. Pending sign-in still requires saved startup consent. An in-session manual enable does not grant future sign-in consent. Reject changed devices, missing session monitoring, unresolved faults, held keys, or another interruption.

Diagnostics can opt into a time-limited local report. A run ID changes when the process starts. Session state and resource samples cannot establish that the pointer moved or that a user was present.

# Preview 11 activation

Physical Right Ctrl and Win+Shift+F23 share one activation action. Right Ctrl passes through. Rimpad consumes F23 only for an accepted sequence and waits for all modifiers to lift before dispatching shortcuts. Old profiles load without applying their key preference. Saving drops the obsolete field. Injected input is ignored.

# Preview 7 startup and UI

Opening Settings and late desktop-ready events preserve a pending sign-in. Locking releases input. Unlock can retry an unused automatic start after the device and safety checks pass. The app keeps explicit pauses and emergency stops. The Touchpad map shares zone geometry with the gesture engine. Preview strokes are bounded to 512 samples and cleared after inactivity.

# Preview 4 touch confidence

The field report showed 80 errors with Low confidence as the latest reason. The live parser now rejects the whole affected frame and reports it separately. The hook thread resets the gesture and denies stale actions using a stream counter. Pointer suppression stops until an explicit all-up frame and a fresh activation. No timeout counts as a lift. Structural failures, incomplete frames, overflow and emergency stops retain their shutdown behavior. The test suite exercises an 80-report synthetic burst with the target HID descriptor and cancellation during an active stroke. Live reproduction remains pending.

# Preview 3 startup fix

The old startup-paused marker carries no cause. A successful manual Enable clears it. Ordinary Esc and tray pause apply to the current session. A registered emergency stop or input fault still requires manual recovery. Sign-in waits up to 30 seconds for a stable device, session events and released controls. No startup retries after interception begins. No live startup or shortcut test was possible in the restricted build session. See BUILD.md and INSTALL.md.

# Preview 2 build decisions

- Windows sign-in uses a quoted HKCU Run command with --startup. Manual launch shows Settings. The launcher only forwards known switches. Legacy entries remain removable. Setup preserves the profile and requires the old installation to be removed first.
- The WPF sign-in path uses WindowInteropHelper.EnsureHandle and Application.Run() with the Settings window hidden. A new login request does not restore an existing window. The normal launch still opens it.
- Startup requires an explicit opt-in on a validated pad. Store a fingerprint of its reported capabilities, without recording touch data. Check the device, session and profile before starting the normal Freeze path. Keep the fresh-contact requirement. An unresolved emergency or hook failure pauses automatic activation until manual Enable. The login path does not retry hook failures.
- The same original logo is compiled at 15 Windows icon sizes. The executable, window and notification area use the larger mark. See installer/compile-icon.ps1 for optional regeneration. Windows controls the available icon slot.
- Reproduction follows BUILD.md. 267 checks passed locally, including a hidden WPF session without production interception and a simulated sign-in decision matrix. The temporary setup and removal checks passed. Live session registration and shortcut probes were restricted. The tester confirmed silent, enabled startup and the larger Task Manager icon on the original laptop.
- API references include https://learn.microsoft.com/dotnet/api/system.windows.interop.windowinterophelper.ensurehandle and https://learn.microsoft.com/windows/win32/setupapi/run-and-runonce-registry-keys.

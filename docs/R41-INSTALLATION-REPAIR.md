# R4.1 — Installation repair pilot

Rerunning the same version of Kombos setup detects the registered HKLM64 product/version and enters localized repair mode. Explicit `/REPAIR` rejects missing or mismatched installations; it is not an upgrade or downgrade switch. The existing installer restores owned program files in the original registered directory, skips task changes and per-user migration, and does not launch the application automatically. AppData is not part of this payload. No new installer engine, no untrusted downloaded executable or privileged user-writable cache.

The existing disposable E2E runner supports `-VerifyRepair`: damage the exact candidate executable, remove the shared UI DLL and optional R7 poster, repair with the identical installer, compare SHA-256, private fixture/settings bytes and startup preference, then run normal launch and uninstall. Successful script exit is explicit to avoid stale native exit codes.

This is the first implementation, pending actual Inno compilation and E2E. Windows Apps/Programs Modify/Repair entry, trusted local maintenance cache, application Help/Diagnostics action, signed package admission and failure recovery remain part of the central all-application contract. Do not claim physical playback or interrupted rollback from this fixture.

## GIGA 27
Exact R7 run 50497876100 completed successfully; actual repair restored the corrupted executable, removed UI DLL and missing R7 poster, preserved video, settings, private fixture and autostart, then launch/uninstall passed. Artifact 17313408046. The next fixture adds repeat/idempotence, synthetic registered-version mismatch and absent-install refusal, without altering installed repair implementation. New exact CI required for these additional cases.

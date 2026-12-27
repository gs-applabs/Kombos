# Kombos Linux — R45-LNX-08 (development, not a release)

Owner authorized Linux development on 2026-12-27 while Windows acceptance continues. This branch is isolated from the frozen Windows release lane. Baseline: b9856bc94109a9ccf510afe12fe5f00271614ba5. The portable library compiles the existing canonical .NET source by link; it is not a copy or independent implementation. The Avalonia 12.2.2 native host uses the original Kombos icon, original Light/Dark palette resources, 190-pixel navigation, chat, eight category tabs, original tool cards, prompt library, history and four-language localization. No WPF DLL is loaded.

Implemented first increment: local Ollama discovery and bounded chat using the existing loopback client, local conversation persistence in a private XDG data directory, catalog links and prompts, existing 15 workflow templates with user-selected folder and dry-run only. Real provider calls occur only on explicit Send; no download or automatic cloud fallback. Windows DPAPI data is not imported; no secrets are saved by this host. Unix case-sensitive project paths and symlink rejection are addressed. Existing portable workflow/research tests are reused.

Open acceptance: compare real rendered controls with Windows, complete language coverage and settings persistence, projects/history management, live workflow write approval/checkpoints, evidence notebook UI, remote provider consent, Secret Service/KWallet or encrypted store, gateway host and scopes, Linux-safe plugins, notifications/tray, desktop portal global shortcuts, local speech, R7 video playback and package integration, native accessibility/DPI. No claim of parity. Linux support does not alter other product holds.

Planned matrix: Ubuntu 24.04 and 26.04, Debian 12/13, Linux Mint; Fedora, openSUSE, Arch/Manjaro. Actual X11 and GNOME/KDE Wayland/XWayland, XFCE, scaling and package lifecycle separately; Alpine/musl and ARM64 separate feasibility gates. First CI is Ubuntu x64 Xvfb smoke only, not physical or full distro acceptance. Package formats (.deb, .rpm, AppImage) after native acceptance, with exact SHA256 and no root requirement for normal operation. No Wine, no mandatory cloud, no paid dependency. Avalonia official sources: https://www.nuget.org/packages/Avalonia.Desktop/12.2.2 and https://docs.avaloniaui.net/docs/platform-specific-guides/linux (MIT library, third-party notices to be finalized before distribution).

First actual Ubuntu X11 acceptance: run 52082243420, 22/22 portable tests; build succeeded with three warnings, actual screenshot artifact 17965575022. First visual review identified clipped labels; follow-up corrects layout and persists language/theme. No physical or other-distro acceptance.

Next increment: native project navigation, create/edit, project-filtered history, new conversations in the selected project, project instructions on explicit local Send, and strict atomic project catalog persistence. No silent replacement of corrupt project data. Delete/reassign, full project workspace and migration remain separate tasks; GUI interaction acceptance pending.

Native research workspace: explicitly selected local text scope, BM25 citations, fresh verification, evidence retention, selected deletion, confirmed purge and Markdown export. Hidden/link/special files and generated output excluded; corpus limits retained. No network or provider invocation. Exact new Linux certification pending.

Native workflow window now supports real local execution, dry run, explicit write approval, bounded Ollama calls and resume/new-run state using the existing engine. The file scope is limited to eligible local text; not full Windows backup inventory parity. Checkpoint reuse is tied to definition, inputs, project and local model. Provider interruption and filesystem races are not claimed to be transactional. Exact CI pending.

Native graph editor: existing validated graph draft, true dependency edges, editable steps, typed inputs and versioned custom templates. CI opens the actual editor in a separate X11 smoke session and captures its window. No workflow executes from the editor. Exact new CI pending.

Native Gateway: shared HTTP server, opt-in session-only token, mandatory scoped local route, 127.0.0.1, browser rejection, request bounds and attempt limit. UI displays endpoint and explicitly reveals token; stop revokes it, close app stops listener. No persisted secrets or remote fallback. Real loopback regression uses injected synthetic local reply; installed Ollama and third-party client acceptance still pending.

Gateway session controls now reflect the active port and actual hourly limit when reopened; the revealed session token is cleared from the dialog when it loses activation. Restart remains an explicit stop/start action and creates a new token. This is display privacy, not clipboard revocation.

Local chat continuity: model discovery retains the selected model by exact name; if it disappears the user must select another. New draft text typed while an answer is pending is not cleared by the completed request. Cancelled or closing requests cannot append a late answer.

Conversation recovery: an unreadable primary opens any healthy backup read-only and blocks new sends, preserving both original files. A missing primary can be restored by normal saving when the backup is valid. Repair remains explicit; no automatic deletion or overwrite of corrupt history.

Local model comparison: select one to five discovered Ollama models, enter a common prompt and explicitly approve the calls. Uses the shared evaluation engine with per-call deadlines, cancellation, real latency and token counts reported by the provider, redacted response text and no automatic rating or disk persistence. Actual Ollama and native window acceptance remain pending.

Local comparison now displays completed calls during execution, progress, optional user-only ratings and explicit CSV export through the existing redacted CSV encoder. Export creates a new file and refuses overwrite. No automatic storage or quality score.

Comparison dashboard shows recorded successful calls, elapsed time bars, reported tokens and user ratings. Failed calls have no latency bar or quality rating. A late result after cancellation is discarded.

Local discovery distinguishes a valid empty Ollama catalog from transport or malformed-response failures, deduplicates model IDs and preserves the previous list explicitly as not newly verified on failure. No remote fallback.

If saving a received local reply fails, the reply remains visible in memory, the user receives an explicit unsaved warning and further sends are blocked for that session. Copy the reply before closing; the previous on-disk files are not deliberately replaced during corruption recovery.

Native project reassignment: explicitly move a saved conversation to another local project or no project. Persist the new snapshot before changing the visible project; existing turns remain unchanged. A failed save does not move the conversation. Project instructions apply to future explicit local sends only.

Native project deletion is explicit and limited to empty projects: move saved conversations first, preserve any active draft, then confirm deletion. Project data are saved before changing the visible catalog. No conversation or project files are deleted by this action.

Workflow checkpoint storage failure now stops execution rather than permitting independent steps to continue. Late cancelled replies cannot advance the workflow. The same canonical engine guard is used in the Windows development lane.

Persisted workflow checkpoints now contain their own exact scope hash (definition, project, inputs and model), not just a scope-derived filename. A copied, renamed or legacy unbound checkpoint is refused without modification; explicit Start over is required. The existing window explains storage failure and invalid checkpoint recovery in all four languages. Native acceptance remains pending.

Workflow execution view: dependency cards, localized step states, actual reported-step count, live bounded output and retained completed reports on cancellation or checkpoint failure. Progress measures reported steps, not success; the existing failure summary remains separate. Native render and interaction acceptance pending.

Local evaluation supports one to ten prompts across one to five discovered models, with an explicit count (maximum 50 calls), renewed consent when input changes, unique workload identifiers, prompt-numbered replies and ratings, and separate success/median-latency charts. No automatic persistence or remote providers. Native acceptance pending.

Write checkpoint replay verifies the generated file is still in the output folder with identical UTF-8 bytes. Missing or altered outputs block their dependent steps without re-creating or overwriting anything; explicitly review and start over to run again.

Local reply speech (R45-LNX-08): optional system-installed eSpeak NG (`/usr/bin/espeak-ng`), explicit per-reply Read, one active playback, Stop, cancellation on chat navigation/close, four selectable voice languages, existing Windows Markdown cleanup shared by source. Plain text enters stdin only; no shell, file export, automatic package installation, bundled executable, remote provider or speech recognition. Missing system component disables controls and explains why. Input bound: 16,000 characters. The upstream command contract is documented at https://manpages.ubuntu.com/manpages/noble/man1/espeak-ng.1.html . Native sound output, language voices and cancellation need actual audio-device acceptance; no STT or distro parity claimed.

Native desktop tray (R45-LNX-08): one Avalonia TrayIcon using the canonical application icon, native Open/New Chat/Gateway/Exit menu, localization refresh without registering another icon, restore from minimized state and cleanup on close. New Chat/Exit through tray refuse active requests, unsaved replies or nonempty drafts; normal window close remains exit. No implicit hide-to-tray on desktop environments with unconfirmed tray support. No second notification channel. Source contract: https://docs.avaloniaui.net/controls/navigation/trayicon and https://github.com/AvaloniaUI/Avalonia/blob/main/src/Avalonia.Controls/TrayIcon.cs . Actual X11/Wayland tray registration, desktop-specific menu and interaction acceptance pending.

Native reply notifications: opt-in (default off) persisted in existing appearance settings. A successfully saved local reply while the window is inactive/minimized submits at most one normal-priority desktop notification via optional system `/usr/bin/notify-send` (libnotify, https://manpages.ubuntu.com/manpages/jammy/man1/notify-send.1.html). Generic localized message only; no conversation text, sound, duplicate custom popup, retry or extra tray icon. Uses the system `kombos` icon name if available and respects desktop notification policy. No package is automatically installed. Successful submission does not prove display; native X11/Wayland notification acceptance and packaged icon resolution remain open.

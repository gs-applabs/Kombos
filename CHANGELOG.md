# Changelog

All notable changes to Kombos, summarized here for GitHub. The full changelog - in all 4 supported
languages (Greek, English, French, German) - is always available inside the app itself, via the Help panel's
"Version history" tab.

## v5.0.0 — Unpublished development candidate

- Linux: native local model comparison using the existing evaluation engine with explicit bounded calls.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-LOCAL-EVALUATION-20261227","baseline":"29832d57263e2fd26bdfa5edf8bcc1f25de82308","requirements":["KOM-03","CORE-04","R45-LNX-08"],"existing":"Canonical Evaluation engine already linked in Linux core; native local chat and model discovery present, no native comparison UI.","delta":"Add optional native comparison dialog, explicit approval for one to five distinct discovered local models, common prompt, bounded per-call timeout, cancellation, recorded results and no automatic rating or persistence. Reuse shared evaluation and local-only client. Add synthetic approval/identity regression.","design":"Native Avalonia host and four languages, no cloud, no paid dependency or duplicated evaluation engine.","tests":"Source anchors reviewed, injected regression authored but not executed; native interaction and actual installed models pending.","paths":["linux/Kombos.Linux/MainWindow.cs","linux/Kombos.Core.Tests/LinuxParityTests.cs","linux/README.md","linux/Kombos.Core/LinuxEvaluationSession.cs","linux/Kombos.Linux/LinuxEvaluationWindow.cs"],"preserve":["Windows release","Local-only Ollama","User approval and private data","Existing shared evaluation"],"limitations":"Session-only output, no persistent evaluation dashboard or manual ratings yet; actual provider acceptance pending."} -->

- Linux history: preserve a healthy backup and refuse writes over corrupt conversation data.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-HISTORY-RECOVERY-20261227","baseline":"6c28b7545dc80f6d6228b4a293a8bc8dfe0010d0","requirements":["KOM-01","CORE-04","R45-LNX-08"],"existing":"Linux host used permissive shared Load then WriteAtomic, which could rotate a damaged primary over its last healthy backup.","delta":"Strict Linux admission validates catalog, presents recoverable backup read-only, blocks send while history requires recovery, and checks existing data before shared atomic write. Add regression preserving original and backup.","design":"Existing JSON schema and ConversationStore writer retained; Linux-only admission, no Windows behavior changes.","tests":"Source and anchors checked; new corruption recovery regression authored, not executed.","paths":["linux/Kombos.Linux/MainWindow.cs","linux/Kombos.Core.Tests/LinuxParityTests.cs","linux/README.md","linux/Kombos.Core/LinuxConversationAdmission.cs"],"preserve":["Windows release","Private XDG data","Existing backup and user files","Local-only model"],"limitations":"No repair UI or multi-process write locking; explicit recovery required for corrupt primary; exact Linux CI pending."} -->

- Linux chat: preserve selected model and new draft, discard cancelled late replies.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-CHAT-CONTINUITY-20261227","baseline":"7c770a43b4b361e9c49098ab30446d9227b1eeb6","requirements":["KOM-01","KOM-03","R45-LNX-08","CORE-04"],"existing":"Native local Ollama chat, model discovery and cancellation. Refresh selected first model regardless of previous choice; sending cleared any draft typed during await; late successful results after cancellation/close could reach history.","delta":"Retain exact model identity, require explicit reselection if absent, preserve new unsent draft, check cancellation before UI/history mutation and suppress post-close UI callbacks. Add deterministic model and draft regression.","design":"Reuse existing local client and native UI; small pure Linux continuity helper; no new remote provider or storage schema.","tests":"Static anchors checked; pure regression authored but not executed; native lifecycle and real Ollama acceptance pending.","paths":["linux/Kombos.Linux/MainWindow.cs","linux/Kombos.Core.Tests/LinuxParityTests.cs","linux/README.md","linux/Kombos.Core/LinuxChatContinuity.cs"],"preserve":["Windows release untouched","Loopback only","Explicit local send","Existing history storage"],"limitations":"No new Linux CI or physical acceptance; existing storage recovery and provider parity remain open."} -->

- Linux Gateway: show the actual running quota and hide revealed session tokens on deactivation.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-GATEWAY-SESSION-CONTINUITY-20261227","baseline":"72944c445bdec6e99f79f12c4faa792c8cc2105b","requirements":["KOM-03","R45-LNX-08","CORE-04"],"existing":"Native authenticated local gateway implemented; exact run 52098803772 completed success. Reopened dialog restored port but displayed default quota 60 regardless of actual live quota; token remained exposed on dialog deactivation.","delta":"Expose actual session hourly limit, retain active configuration on failed duplicate start, reset on stop; bind reopened and refreshed controls to live values and hide token on deactivation. Extend real loopback regression to check active quota, duplicate start and new session.","design":"Reuse existing native dialog and server; no new network access or credential persistence.","tests":"Source anchors checked; extended loopback assertions authored, exact updated Linux run not yet verified.","paths":["linux/Kombos.Core/LinuxGatewaySession.cs","linux/Kombos.Linux/LinuxGatewayWindow.cs","linux/Kombos.Core.Tests/LinuxGatewaySessionTests.cs","linux/README.md"],"preserve":["Windows release untouched","Loopback only","Explicit token and local route","Existing quota enforcement"],"limitations":"No new GUI capture, Wayland or real Ollama acceptance; display hiding cannot revoke a copied token."} -->

- Linux: native authenticated local-only Gateway with exact shared HTTP contract, session token, revocation and quota, plus actual loopback regression.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-LOCAL-GATEWAY-20261227","baseline":"a0204292cc6314291d61acebaed1fdfa5dc955a3","requirements":["KOM-03","R45-LNX-08","CORE-04"],"existing":"26/26 Linux tests, graph editor and native X11 smoke passed. Existing shared GatewayServer supports authorization, limits, local route and cancellation.","delta":"Link existing gateway source; add native opt-in local-only host and UI with mandatory scoped token, loopback, cap, counters, reveal/hide, stop and revoke. Real HTTP regression covering authentication, browser denial, remote denial, local response and quota, token rotation.","design":"Reuse gateway HTTP contract and existing Ollama client; no duplicate server, no persisted token, no remote access.","tests":"Exact new Linux certification pending; synthetic local reply only, not real Ollama or external client acceptance.","paths":["linux/Kombos.Core/Kombos.Core.csproj","linux/Kombos.Linux/MainWindow.cs","linux/README.md","linux/Kombos.Core/LinuxGatewaySession.cs","linux/Kombos.Linux/LinuxGatewayWindow.cs","linux/Kombos.Core.Tests/LinuxGatewaySessionTests.cs"],"preserve":["Windows release untouched","No external network exposure or automatic remote fallback","Existing private data and workflow features"],"limitations":"Session-only one scoped client; persistent client management, credential storage, remote route consent, plugins, Wayland and packages pending."} -->

- Linux: native graph editor, real dependency edges, typed input and node editing, validated versioned custom templates, actual X11 editor capture.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-GRAPH-20261227","baseline":"f46e3b8005eb66cde25c544715d565e938587dcf","requirements":["KOM-01","R45-LNX-08","CORE-04"],"existing":"25/25 Linux tests and native X11 smoke passed, shared validated graph editor core and workflow engine available; no native Linux graph editor.","delta":"Add native graphical editor with true dependencies, node and typed input editing, common validator, explicit versioned save, custom template selection, shared regression and actual graph window smoke capture.","design":"Reuse WorkflowGraphDraft, WorkflowStore, layers, native Avalonia controls and four languages, no execution from editor.","tests":"New exact Linux run pending.","paths":["linux/Kombos.Linux/LinuxWorkflowWindow.cs","linux/Kombos.Linux/Program.cs",".github/workflows/linux-kombos.yml","linux/Kombos.Core.Tests/LinuxParityTests.cs","linux/README.md","linux/Kombos.Linux/LinuxWorkflowGraphWindow.cs"],"preserve":["Windows release unchanged","No mandatory network","Existing template versioning and validation"],"limitations":"Graph UI is not full Windows visual parity; remaining native integration and distro package acceptance pending."} -->

- Linux: actual local workflow run/resume with per-step state, explicit write approval, provider consent and bounded calls; shared engine and regression for refusal/approved write/resume.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-REAL-WORKFLOWS-20261227","baseline":"0cd436068a6ee301a3575da6ba1f7e48de6ba060","requirements":["KOM-01","R45-LNX-08","CORE-04"],"existing":"24/24 Linux tests, native local research and 15 dry-run templates; canonical WorkflowEngine and JSON checkpoint store.","delta":"Replace native dry-run-only dialog with local run/resume and start-over, explicit write consent, Ollama model consent/call cap, cancellation, per-step visual states; scope and checkpoint identity validation, special-file rejection and regression for refusal/write/resume.","design":"Reuse existing 15 templates, shared engine, palette variant and four languages, no cloud fallback.","tests":"Added local regression, new exact Linux build and X11 smoke pending.","paths":["Services/Lab/WorkflowEngine.cs","linux/Kombos.Linux/MainWindow.cs","linux/Kombos.Core.Tests/LinuxParityTests.cs","linux/README.md","linux/Kombos.Core/LinuxWorkflowSession.cs","linux/Kombos.Linux/LinuxWorkflowWindow.cs"],"preserve":["Published Windows 5.0.0 untouched","Local-only Ollama endpoint and existing engine","No overwrite or implicit writes"],"limitations":"Text-file scope only; graphical workflow editing, full backup parity, actual provider/device interaction and distro package acceptance pending. Not a transaction-safe crash recovery or filesystem sandbox."} -->

- Linux: native local research and evidence workspace with bounded text scope, citation verification, explicit save, removal, purge and export.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-RESEARCH-20261227","baseline":"15331c54c4460324e9d255c9a5b3719f89a48ca7","requirements":["KOM-02","R45-LNX-08","CORE-04"],"existing":"Portable BM25 retrieval/evidence notebook, native Linux project/navigation host. Prior 23/23, zero warnings/errors and X11 smoke.","delta":"Native research window with explicit local text scope, fresh citations, evidence save/remove/purge and explicit Markdown export, cancellation and bounded enumeration. Add Linux regular-file admission before retrieval and shared-core regression.","design":"Reuse existing retrieval and notebook; four languages, theme variant, native folder/export dialog. No cloud or new source database.","tests":"New offline fixture with hidden/link/output exclusions, verification after file change and notebook purge; exact Linux build/smoke pending.","paths":["Services/Lab/Retrieval.cs","linux/Kombos.Linux/MainWindow.cs","linux/Kombos.Core.Tests/LinuxParityTests.cs","linux/README.md","Services/Lab/LinuxFileType.cs","linux/Kombos.Core/ResearchScope.cs","linux/Kombos.Linux/ResearchWindow.cs"],"preserve":["Stable Windows 5.0.0 untouched","Local privacy and existing data schema","No paid provider"],"limitations":"No filesystem race sandbox, PDF corpus indexing or live workflow parity; other distro and physical acceptance pending."} -->

- Linux: native project navigation and editor, filtered conversation history, project-scoped local instructions, strict atomic persistence with corruption refusal.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-PROJECT-WORKSPACE-20261227","baseline":"9cb4e435cdae649ea7c6198733ebc167664a0b3c","requirements":["R45-LNX-08","KOM-01","CORE-04"],"existing":"Linux 52082587471 passed 22/22, native X11 smoke, zero build warnings/errors. Existing canonical KombosProject model and ProjectsListStore used by Windows and linked Linux core; no project navigation/editor in Linux host.","delta":"Add native project selector and create/edit dialog, filter conversation history by selected project, preserve project IDs in new chats, use project instructions on explicit local Send. Add strict atomic persistence and corruption refusal to existing store, plus regression tests.","design":"Reuse original sidebar/project navigation semantics, shared four-language labels, native controls and same data schema. Keep user-owned instructions local-only.","tests":"New project catalog round-trip, duplicate ID rejection and corrupt catalog preservation fixture; exact Linux build and X11 smoke pending. Manual interaction acceptance distinct.","paths":["Services/ProjectsListStore.cs","linux/Kombos.Linux/MainWindow.cs","linux/Kombos.Core.Tests/LinuxParityTests.cs"],"preserve":["Existing Windows release branch and canonical data schema","No automatic cloud or credential import","Existing portable project and chat stores"],"limitations":"No deletion/reassignment or actual remote provider support yet; full desktop/distro parity pending."} -->

- First Linux build: 22/22 portable tests and actual Ubuntu X11 window. Inspect the captured UI and correct clipped navigation, search alignment, appearance persistence and obsolete Avalonia APIs.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-FIRST-VISUAL-REVIEW-20261227","baseline":"ae80b36d1d93e39fb6d0dd3020cf9709b3a375d7","requirements":["R45-LNX-08","CORE-04"],"existing":"Run 52082243420: 22/22 portable tests, Linux build 0 errors/3 warnings and real Ubuntu/X11 window. Artifact 17965575022 SHA256 315b27d715d713a97650235b6a0ecf8df76585af042ee60af4f7650a09a6242b; actual screenshot SHA256 440e787a878dbd8fce85a00c6a706fca036b1994865cde9c0dd17ccf4c4168b0. Visual review found clipped sidebar labels and stretched search field.","delta":"Wrap sidebar text, shorter localized navigation labels, original brand icon in sidebar, top-align search, use non-obsolete PlaceholderText and persist language/theme separately in private XDG directory. Capture actual native window rather than desktop.","design":"Keep canonical colors, 190px width, native controls, exact icon, chat and catalog layout. No alternate mockup.","tests":"First native smoke PASS on previous commit; rerun exact updated Linux build, shared tests and native window screenshot.","paths":["linux/Kombos.Linux/MainWindow.cs",".github/workflows/linux-kombos.yml"],"preserve":["No Windows build or release changes","No Windows secret import or mandatory network","Private Linux data directory and existing portable code"],"limitations":"UX parity and Linux features remain incomplete; no native Wayland or other distro acceptance. New capture pending."} -->

- Linux development authorized: portable shared-source core and native Avalonia host first increment, with explicit local-only operation and dry-run. Separate branch and Linux smoke, no effect on Windows release gate.

<!-- R5-CONTINUITY {"id":"R5-KOM-LINUX-FOUNDATION-20261227","baseline":"b9856bc94109a9ccf510afe12fe5f00271614ba5","requirements":["R45-LNX-08","KOM-01","KOM-02","KOM-03","CORE-04"],"existing":"Windows WPF host, native UI theme resources, existing portable catalog/models/local client/workflow/retrieval code, four-language catalog and 15 templates. No existing Linux host found in active and Claude R5 branch.","delta":"Add isolated net11 portable linked-source library and native Avalonia 12.2.2 Linux shell, original theme resources and icon, functional local chat/discovery/history/catalog/prompts/dry-run, private XDG data path and case-sensitive Linux project path handling. Add Ubuntu X11 actual GUI smoke and shared core regression runner.","design":"Reuse original 190px sidebar, 1280x880 window, chat panel, category tabs, tool cards, status and light/dark palette. No duplicate core or Windows binary. Native title bar chosen for Linux.","tests":"Existing portable workflow and graph tests plus Linux symlink/case-sensitive and catalog regression; real Xvfb screenshot and root permission check authored. Not run yet.","paths":["Services/AppPaths.cs","Services/Lab/ProjectPaths.cs","Services/Lab/Retrieval.cs","Kombos.csproj",".github/workflows/windows-ci.yml","linux/Kombos.Core/Kombos.Core.csproj","linux/Kombos.Linux/Kombos.Linux.csproj","linux/Kombos.Linux/Program.cs","linux/Kombos.Linux/MainWindow.cs","linux/Kombos.Core.Tests/Kombos.Core.Tests.csproj","linux/Kombos.Core.Tests/LinuxParityTests.cs",".github/workflows/linux-kombos.yml"],"preserve":["Windows branch remains unchanged and independent","No Wine or mandatory cloud, no stored Windows secrets","Same exact catalog, workflows, brand and core rules","Linux only, no effect on other application holds"],"limitations":"First native increment only; full Windows feature and UX parity, secrets, gateway, native integration, R7 and distro package acceptance pending. Xvfb is not physical Wayland or desktop acceptance."} -->

- Windows run 52081292223: 305/305, Gitleaks clean, setup built. Microsoft Defender signature RPC failed before scan. Retry the supported native signature update with strict signed-engine and freshness checks on Windows Server 2022.

<!-- R5-CONTINUITY {"id":"R5-KOM-500-DEFENDER-RPC-20261227","baseline":"251b812ba4407a2d031bafae9192e88a6f4fd842","requirements":["GS2-K01","GS2-K04"],"existing":"Run 52081292223 passed all 305 tests, zero Gitleaks findings and generated the exact setup with SHA256 9974d9d79793632324f4d85652d386b65da729a60528c21b3ac27174d3a411aa. Defender Update-MpSignature failed with RPC error before scan and lifecycle tests.","delta":"Use Windows Server 2022 runner for the existing serial workflow; prefer signed active Defender platform, try official native signature-update fallback if PowerShell update fails, verify active engine and signatures no older than 48 hours; retain status and update diagnostics. No scanner bypass.","design":"Existing Windows installer and app unchanged; preserve all fail-closed release gates.","tests":"Re-run single serial acceptance, exact setup scan and lifecycle; result pending.","paths":[".github/workflows/windows-ci.yml","tools/pre-release-check.ps1"],"preserve":["Stable provider and R7 media pins","All source/dependency/installer checks","No automatic publication or overlapping Windows queue"],"limitations":"If the hosted Defender engine is unavailable or RPC also blocks status, acceptance still fails; physical review separate."} -->

- Verified the single Gitleaks report against immutable historical source: synthetic private-key redaction fixture, not a credential. Only its exact historical fingerprint is ignored; the complete history is still scanned and the regression still constructs the same synthetic input. Previous 305/305 tests, seven clean NuGet reports and sixteen R7 renders verified from run 52077643992; new full certification required.

<!-- R5-CONTINUITY {"id":"R5-KOM-500-SECRET-FIXTURE-20261227","baseline":"771bd70ffcb5163285a3ba046aa7135961efde36","requirements":["GS2-K01","GS2-K04"],"existing":"Windows run 52077643992 passed build and all 305 tests; seven NuGet reports contain no vulnerability entries. Artifact 17962992668 SHA256 f5c92021c0b48845da515f3e456f46fa787f4ab617462f7043fedcaddb99bd50 contains 16 R7 renders and one Gitleaks finding. Exact historical source c2eb6c996e42a30efbaf29f6b2e90e56228b9d8a line 75 is a fabricated PEM block with AAAA payload inside RedactorMasksKnownSecretShapesAndLeavesTextAlone; no real key.","delta":"Document only the exact immutable historical false-positive fingerprint; construct identical synthetic input at runtime to avoid new scanner matches. Full history scanner remains enabled and any other finding still fails.","design":"Reuse existing redactor tests and security gate; no changes to user-facing features or media.","tests":"Re-run full serial gate; existing redaction assertions unchanged, actual Gitleaks and installer/security results pending.","paths":["Kombos.Tests/LabProviderTests.cs",".gitleaksignore"],"preserve":["All scanner rules and full-history scope","No credential disclosure, no broad allowlist or history rewrite","Exact 5.0.0 installer and stable UI pins"],"limitations":"Prior 305/305 applies only to previous commit. No final Defender, installer or physical acceptance yet."} -->

- Fix R7 preparation on hosted Windows after the legacy child PowerShell could not resolve Get-FileHash; retain the exact SHA-256 admission with a streaming .NET implementation. First full release attempt stopped before tests; new run required.

<!-- R5-CONTINUITY {"id":"R5-KOM-500-R7-HASH-HOST-20261227","baseline":"e4029443f33c95fc59a197e10799b545bc319432","requirements":["GS2-K04","R41-INSTALL-REPAIR"],"existing":"Windows CI 52063705579 failed at PrepareExactR7Intro with Get-FileHash unavailable in Windows PowerShell child; continuity 52063705823 passed. No tests or installer ran.","delta":"Use CI PowerShell 7 and a module-independent streaming SHA256 implementation in the existing R7 preparation, with Windows PowerShell fallback for local builds. Run the existing serial installer checks from the same PowerShell 7 host.","design":"No change to R7 bytes, player, branding, version, canonical provider or installer UI.","tests":"Re-run exact existing serial Windows build, tests, security and installer gate; no new result yet.","paths":["Kombos.csproj","tools/prepare-r7-intro.ps1","tools/pre-release-check.ps1"],"preserve":["Exact central video and poster SHA256","Fail closed on missing/corrupt media","One Windows release gate, no automatic publication"],"limitations":"Fix not yet executed on Windows; prior failure was build infrastructure, not an application test outcome."} -->

- Explicit serial security/installer acceptance in the existing Windows CI; source, runtime and setup checks retained as artifacts. Publication remains separate.

<!-- R5-CONTINUITY {"id":"R5-KOM-500-SERIAL-SECURITY-GATE-20261227","baseline":"66ad38769ce5c2667af83ba8403b1142b23fc571","requirements":["GS2-K01","GS2-K04","R41-INSTALL-REPAIR"],"existing":"Windows CI and installer E2E scripts, existing security scan, committed 5.0.0 R7 and security fixes.","delta":"Add explicit serial pre-release acceptance mode to existing Windows workflow with all-project NuGet audit, redacted secrets scan, exact setup/intro/WPF hashes, Defender scan and four sequential lifecycle scenarios on one hosted runner.","design":"Reuse the existing installer, native R7 player and lifecycle/security owners; no parallel Windows matrix or automatic release.","tests":"TRX, sixteen render-only intro captures, security reports, exact artifact receipts and real installed playback progress/lifecycle logs. Execution pending.","paths":[".github/workflows/windows-ci.yml","tools/pre-release-check.ps1"],"preserve":["Stable provider pin","No production branch or release changes","Physical acceptance separate","No silent or duplicate installer engine"],"limitations":"Only automated checks when runner completes; unavailable scanner or fallback must block acceptance. Physical device review remains independent."} -->

- Distinguish real decoder progress from decoder open and poster-only fallback; preserve explicit process outcome for installer E2E.

<!-- R5-CONTINUITY {"id":"R5-KOM-500-INTRO-SECURITY-20261227","baseline":"32e2114c771716797d79496d6c25fe48bdcb076a","requirements":["KOM-01","GS2-K01","GS2-K04","R41-INSTALL-REPAIR","CORE-04"],"existing":"Canonical WPF stable binary, R7 asset and native adapter, installer and workflow/plugin security owners.","delta":"Integrate R7 into the normal build/installer; harden plugin and workflow validation; require progressing video instead of decoder-open as playback proof.","design":"Reuse the canonical WPF controls and verified poster; no duplicate media player or installer.","tests":"Add malformed workflow, Windows reserved plugin paths and playback progress regression cases; actual installer playback check authored; exact CI pending.","paths":["App.xaml.cs","IntroWindow.cs","Kombos.Tests/KombosIntroVisualTests.cs","tools/e2e-installer.ps1","Services/Lab/WorkflowStore.cs","Services/PluginLoader.cs","Services/PluginTrust.cs","Kombos.Tests/PluginMarketplaceTests.cs","Kombos.Tests/WorkflowGraphDraftTests.cs","Services/Lab/ProjectPaths.cs","Kombos.csproj","installer/Kombos.iss","Services/SettingsStore.cs","MainWindow.xaml.cs","SettingsWindow.xaml","SettingsWindow.xaml.cs","Kombos.Tests/SettingsStoreTests.cs","Localization/L.cs","tools/release.ps1",".github/workflows/installer-e2e.yml","tools/prepare-r7-intro.ps1","Assets/intro/poster-clean.png"],"preserve":["Stable WPF hash and ABI","Existing settings and data","Exact R7 and existing setup owners","No publication without evidence"],"limitations":"Source only, no current installer/runtime/security certification. Plugin checks do not sandbox trusted code or eliminate all filesystem races. Software playback progress does not prove physical display."} -->

- Security preflight: reject malformed workflow identifiers, null dependencies and unknown input types; reject Windows reserved plugin names, linked plugin paths and changed plugin content after approval. Project root validation now checks ancestors. Added regression fixtures; exact CI still required.

- Restore the existing canonical R7 installer and application intro: optional setup playback, localized Never/Once/Always preferences, preview, skip, reduced motion and hash-verified fallback. The build obtains the exact video from its immutable central source; the installer must carry both verified assets offline. Exact current Windows/installer and native playback acceptance pending.

- New “Lab” window (Ctrl+K or `/lab`):
  - Workflows: 15 templates with typed inputs, dry run, checkpoint resume, provider call cap, approval before every write and no overwriting; templates can be edited as JSON and are saved as new versions.
  - Research: local passage search over the active project with file:line citations that can be re-verified, an evidence notebook with export and purge, and deletion of the project index.
  - Providers: routing rules per task (the “general” rule also orders the gateway and fallback), local model discovery without downloads, and evaluation with your own prompts; only real calls, ratings only by you.
  - Gateway clients: per-application tokens limited to the local model and/or remote providers, revocable; memory export/import.
- Known key and password shapes are masked in workflow prompts and in chat, evidence, evaluation and memory exports (not in the JSON backup). This is pattern matching, not a guarantee.
- Fixed: `/readfile` accepted a path into a sibling folder whose name starts like the project folder.
- Plugins: only the approved .dll files of a plugin's own folder can be loaded (a .deps.json could point the loader at a file the approval never covered); a plugin whose library sorts first, or that ships a copy of Kombos.dll, now loads; the “New plugin” project references Kombos.dll instead of the .exe, so it builds, and a quote in the name no longer breaks its code. Libraries or language resources in subfolders of a plugin are no longer loaded.
- Local gateway: a client that declares a request body and stops sending it is now answered with 504 at the request deadline (90 s) and releases its slot; before, 8 such connections could keep the gateway answering 503. No provider is called.
- Windows shutdown or sign-out with Kombos in the tray now runs the normal exit, and exit also waits for a conversation save already running in the background. Not tried with a real sign-out yet.
- The local gateway answers only when the Host header is `127.0.0.1` or `localhost` (defence against DNS rebinding); token admission and provider fallback are tested from a separate client process.
- Synchronize application, assembly, installer and in-app history versions for a genuine upgrade from published v4.9.9.
- Public Unified OPSIS.UI WPF integration remains pinned to the existing verified hash and ABI. No release or tag is created; Windows build and installer E2E evidence for this exact source is required.

## v4.9.9 — Migration to .NET 11

**Runtime**: Kombos (and the bundled plugin projects) now target `net11.0-windows` and require the **.NET 11 Desktop Runtime** (framework-dependent installer). Build SDK pinned via `global.json` (11.0.100); CI uses `dotnet-version: 11.0.x`; `System.Speech` 11.0.0; the plugin scaffolder now generates `net11.0-windows` projects. No functional changes.

**Security (review before release)**: links opened from tool/plugin data are limited to http/https (no file:, ms-msdt:, search-ms: or other protocol handlers); the plugin marketplace now rejects zips that would expand beyond 500 MB or 20000 entries (zip bomb) before extracting. Suite: Opsis is detected by Opsis.exe only. Unit tests added (155 total).

**Docs**: the in-app "Version history" now has a v4.9.9 entry in all 4 languages (it states that the .NET 11 Desktop Runtime is required); README version badge corrected (v4.9.2 -> v4.9.9) and the Desktop Runtime download link now points to .NET 11.

## v4.9.8 — Security hardening and account rename

**Gateway ("Kombos Gateway")**: requests carrying an `Origin` header (i.e. coming from a web page) are rejected with 403, a `Content-Type` other than `application/json` gets 415 (closes the CORS "simple request" hole), malformed JSON returns 400 instead of 500. New `GatewayServer.CheckRequestSafety`; the existing body limit (413) and concurrency limit (503) are kept. No bearer token was added (open decision).

**Nexus Marketplace / plugins**: only `https://github.com/owner/repo` (or `www.github.com`) is accepted, owner/repo must match `^[A-Za-z0-9._-]{1,100}$`, 2-minute timeout, 100 MB download limit (`DownloadLimitedAsync`), extraction into a sub-folder with guaranteed cleanup. New `PluginLoader.ResolveUnder` blocks path traversal on install/uninstall of plugin folders.

**CI**: `windows-ci.yml` now runs with `permissions: contents: read`.

**Rename**: the GitHub account `giorstergiopoulos-design` is now `gs-applabs` (update/catalogue URLs, RepositoryUrl, Company/Publisher/Copyright, README, installer, LICENSE). Trusted-owner checks accept both names. Earlier history below is unchanged.

**Tests**: `GatewaySafetyTests`, `PluginMarketplaceTests`, legacy-owner catalogue test.

## v4.9.7 — In-app update that installs, performance, dark installer, catalogue-only family

**Update really installs (found: the update was only announced, never installed)**: the toast / Settings → Updates now has **Install now**. It picks exactly `KombosSetup-<new version>.exe` from the latest release, requires a SHA-256 (the `.sha256` asset or GitHub's digest; no hash → no download), downloads with a 60 s no-data timeout and verification, starts the normal installer (UAC, same AppId → upgrade in Program Files, log in `%AppData%\Kombos\logs`) and then closes the app. If UAC is declined the app stays open. It never installs an older, equal or pre-release version. The installer is started by the app and is never killed by process tree (lesson from GearWin 6.9.9: a `/T` kill would take the setup down with the app); the old running copy is closed by Inno's Restart Manager (`CloseApplications`).
**CI (installer-e2e `from-latest`)**: now starts the previous published program, keeps it running while the new setup upgrades it, and asserts a real version increase, that the old process was closed, and the `KombosSetup-<x.y.z>.exe` naming the updater depends on. Runs on the runners after the push.

**Performance (§8 of the master plan)**
- Conversations are saved **atomically** (temp file + replace, previous copy kept as `.bak`, load falls back to it), **compact** JSON, in the **background**, **debounced** (700 ms) and one write at a time; flushed on exit, on folder change and before an update. Fixes the data-loss risk of a crash in the middle of a write.
- Long conversations render only the last 120 turns, **Show earlier messages** loads 120 more (cheap virtualization).
- Project import/indexing runs in the **background** (UI no longer freezes), streaming hash (files are not read into memory), files over 64 MB are not hashed, progress + cancellation.
- Local gateway: **413** for bodies over 1 MB (not read into memory) and at most 8 concurrent requests (**503** beyond).

**Installer**: follows the Windows light/dark theme (`WizardStyle=modern dynamic`), with dark tall pictures and transparent small PNGs (generated by `tools/make-wizard-art.py`).

**The Opsis family window keeps its downloads** (same as every app of the family): **Download / Update / Cancel** with confirmation (file, size, source), SHA-256 check, stall timeout, `.part` cleanup and no silent run. (A first draft of this version removed them by mistake; restored.)

**Hotkeys**: Ctrl+Alt+K and Ctrl+Alt+Space do not conflict with Windows defaults; if another application already holds one, the user now gets a tray notice and a tooltip instead of a silent failure (4 languages).

**Tests**: 108 (19 new): update planning (exact asset, newer only, hash required, API failure), installer start info (normal UAC installer, never silent, only a real `KombosSetup-x.y.z.exe`), atomic saves / backup fallback / concurrent writes, gateway 413 and limits, background indexing + cancellation, family downloads present, dark installer assets.

**Not verified**: the update was exercised by tests with a fake release API; a real download + UAC + upgrade on a runner happens only after the push (installer-e2e), and the dark wizard has not been seen on screen (the installer was compiled, never run here); the "Show earlier" button was not clicked in the live UI.

## v4.9.6 — Release hygiene

**Traces**: every project now builds deterministically (`Directory.Build.props`: `ContinuousIntegrationBuild`, `Deterministic`, `DeterministicSourcePaths`, `PathMap`), without PDB files in Release. A test (`HygieneTests`) scans our binaries (app, bundled plugins, `_ref`) and every tracked text file for build paths, machine/user names and the personal e-mail address (the debug path built into Microsoft's own apphost template is excluded, it is not ours). The five bundled plugin DLLs and `plugins-src/_ref/Kombos.dll` were rebuilt clean. New commits use the GitHub noreply identity.

**Release information**: Company / Product / Description / Copyright / Authors / RepositoryUrl and File/Assembly/Product version on every exe and dll we build; the installer has the same publisher (`giorstergiopoulos-design`), publisher / support / updates URLs and full version-info resource. A test reads the VersionInfo.

**Inno Setup 7**: `Kombos.iss` refuses to compile with anything older (`#if Ver < EncodeVer(7,0,0) #error`), `tools/release.ps1` looks for Inno Setup 7; CI installs Inno Setup 7.1.1 from the project's official GitHub release after checking its pinned SHA-256 and its Authenticode signature (Pyrsys B.V.).

**No hidden PowerShell**: the installer ended the old per-user program with `powershell -ExecutionPolicy Bypass` (hidden); it now uses WMI (`Win32_Process`) from inside setup, matching the exact old folder. (The app itself never ran PowerShell; a test keeps it that way.)

**Security scan**: the `security-scan` workflow's last run on the published release was green (Defender no detection, trace scan clean, gitleaks no leaks, no vulnerable NuGet packages); `dotnet list package --vulnerable` is clean for the current code.

**Not verified**: the CI path of the new Inno 7 install and the WMI process termination run on the CI runners only after the push (installer-e2e `from-per-user` runs the old program while upgrading); the security scan of this very version runs when the release is published.

## v4.9.5 — MIT license

- Kombos is now released under the **MIT License**: added `LICENSE` (standard text, recognised by GitHub, "Copyright (c) 2026 giorstergiopoulos-design"), a License section in the README (Greek/English), `PackageLicenseExpression` + `Copyright` in the project file, and the license page in the installer (`LicenseFile`; silent installs are unaffected).

## v4.9.4 — Install in Program Files, upgrade migration, installer CI, plugin trust

**Changed**
- The installer now installs **for all users in `%ProgramFiles%\Kombos`** (administrator, 64-bit). Settings and conversations stay in `%AppData%\Kombos`; the executable is no longer writable by a standard user.
- **Migration from the per-user install** (`%LocalAppData%\Programs\Kombos`): setup ends the old running program (exact path only), runs its uninstaller silently, checks that the uninstall entry and folder are gone (cleans what is left of its own old copy, stops with a message in all four languages otherwise), removes the old `HKCU Run` value and Startup shortcut, and carries the "start with Windows" wish over (pre-selected task; applied explicitly in a silent upgrade). One uninstall entry, one set of shortcuts, one `Kombos.exe`.
- "Start with Windows" is now the same per-user `Run` value the app writes itself (removed on uninstall); a silent uninstall never deletes your settings, an interactive one asks.
- Pascal uninstall key written with a single brace in code (`{`), `{{` only in `[Setup]` (the bug found in Opsis News Crawler).

**Added**
- **Free installer end-to-end CI** (`.github/workflows/installer-e2e.yml`, standard `windows-2022`/`2025` runners, a timeout on every step, a hanging setup/uninstaller fails the step): fresh install, upgrade from the old per-user release, upgrade from the latest release, smoke start (isolated data folder), uninstall and leftovers check. `tools/release.ps1` builds the setup the same way locally and on CI; PowerShell scripts were checked with the PowerShell parser. `windows-ci.yml` builds and runs the unit tests on every push.
- **Plugin trust model**: a plugin folder under `%AppData%\Kombos\plugins` (writable by the user) is only loaded when its SHA-256 (of **all** `.dll` in the folder, so a planted dependency changes it) equals the bundled plugin of the install folder, or the user approved that exact hash (prompt in 4 languages, "No" is the default; a *changed* plugin asks again). Installing from the gallery / Nexus approves it implicitly (explicit user action). 7 tests.

**Not verified**: the installer was compiled and parsed but NOT run on this PC (by rule); the end-to-end scenarios run on the CI runners only. UAC and per-monitor DPI cannot be tested there.

## v4.9.3 — Download robustness, safe launching

**Fixed**
- Showcase download could hang forever on a stalled connection (no timeout) — now a 60 s no-data timeout (renewed with every chunk) throws `TimeoutException`; the download also takes a `CancellationToken` and the card shows a **Cancel** button while downloading.
- A failed, timed-out or cancelled download left a half-written `.part` file in Downloads — it is now always deleted. The "already downloading" guard is released in every case (success, failure, cancel), so pressing Download again works.
- `explorer.exe` is started by its full path (`%WINDIR%\explorer.exe`) in the showcase and in the plugin scaffolder.
- "Open" in the showcase only starts an existing, fully-qualified local `.exe` (otherwise a message, in all four languages).

**Tests added**: stalled connection → TimeoutException and no `.part`; cancellation → OperationCanceledException and no `.part`; failed request leaves no `.part`; Cancel/AppNotFound strings in 4 languages (existing localisation test).

**Not verified**: a real >1 GB or flaky-network download; the Cancel button was not clicked in the live UI (logic covered by tests).

## v4.9.2 — Real icons in the Opsis family, bug audit, installer branding, repo presentation

**Added**
- The Opsis family window now shows the REAL icon of all 7 apps (embedded multi-size `.ico` resources, picked per DPI; a letter tile only as a fallback for an unknown future app). Test: every catalogue app resolves to an embedded icon, and a 200 % DPI request picks a larger frame.
- Installer: Kombos icon on the setup window and on the wizard pages (large/small images at 100/150/200 % DPI).
- Release now ships a `.sha256` file; the README explains how to verify it. README has the app icon, new screenshots of the real UI (dark and light) in `docs/img`, and a 1280x640 social-preview image.
- Localisation-coverage test: every guide/showcase/update string exists in all four languages (no empty strings, no untranslated copies, placeholders preserved), and every catalogue app has el/en/fr/de text.

**Bug audit (real app run, dark + light, 8 windows + installer) — found / fixed**
1. Showcase downloads used a client with a 30 s total timeout, which would cut every large installer (GearWin 74 MB, Media Player Pro 100 MB) — fixed with a no-timeout download client (test added).
2. Double-clicking Download started the same download twice — guarded.
3. Download progress re-rendered all cards on every chunk — throttled to whole-percent changes.
4. Command palette: item name and the "Tool" label were glued together ("ChatGPTΕργαλείο") — spacing fixed.
5. Accounts and Analytics window title icons were invisible in dark theme (default dark foreground on dark header) — fixed.
6. The tool search box had no visible hint — placeholder added (tooltip/automation name existed only as a tooltip).
7. Welcome guide and showcase let Tab move focus to controls behind the overlay — focus now cycles inside the overlay; the guide focuses its Next button.
8. Language change while the showcase/guide/toast was open left old-language text — refreshed.
9. Showcase buttons had no accessible names ("Download" for which app?) — names include the app.

**Still open / not verified**: 150 %/200 % display scaling was not run on a real scaled display (icon frame selection is unit-tested; layout is DPI-independent WPF); RTL not applicable (no RTL language); the tray balloon was not observed live (toast was); real installer download from the showcase is covered by unit tests only.

**Repo hygiene**: removed the outdated `screenshots/` folder (replaced by `docs/img/`); `release/` is git-ignored. Kept: `PluginsBundled/*.dll` (shipped with the app), `plugins-src/_ref/Kombos.dll` (reference for building plugins), HANDOFF.md, CLAUDE.md.

## v4.9.1 — Opsis family: French/German descriptions, wrapped setting label

- The Opsis family showcase now has French and German descriptions for every app (previously they fell back to English).
- The "Notify about new versions" setting label wraps instead of clipping in longer languages.
- Test-only environment switches `KOMBOS_TEST_OPEN` and `KOMBOS_TEST_CURRENT_VERSION` (no effect unless set) used for automated screenshots; verified the update toast, the showcase and the Settings window in the real app.

## v4.9.0 — Welcome guide, Opsis family, update notice

- Welcome guide shown on each new major/minor version (remembered per version, "Don't show again", Esc/arrow keys). It closes by shrinking into the app's animated icon, like the startup curtain.
- "The Opsis family" showcase (Settings → Help, tray menu, Classic Help menu; offered once after the guide): one card per suite app with install state, Open / Download / Details. Catalogue embedded as fallback, refreshed at most once a day from GitHub (https + GitHub hosts only, 256 KB cap, validated). Downloads need confirmation and a matching SHA-256; the installer is never run automatically.
- New-version notice: tray balloon + in-window toast, one GitHub request after ~30 s then every 24 h (ETag), once per version, switch in Settings → Updates. The manual "Check for update" now defaults to the Kombos repo and uses proper semver comparison.
- Four languages (EL/EN/FR/DE) for all new strings; the catalogue's app descriptions exist in Greek and English (other languages fall back to English).
- `KOMBOS_DATA_DIR` environment variable relocates all app data (used for isolated tests).

## v4.8.2 — Splash landing + layout polish

The startup curtain's icon now flies to the exact position and size of the animated icon inside the app (next to the "Κόμβος" title), measured from the real layout. Larger main window (1280x880, min 1040x660) and larger secondary windows (Settings, Agent settings, Accounts, Analytics, Appearance, Conversation viewer, Command palette). Status bar no longer overlaps (shorter task label/progress bar), category tabs wrap instead of showing a clipped scrollbar, dark progress bar.

## v4.8.1 — Upgrade to .NET 10

The app, the test project and all five plugins now target `net10.0-windows` (requires the .NET 10 Desktop Runtime). The internal `ThemeMode` enum was renamed `AppThemeMode` (it collides with WPF's new `System.Windows.ThemeMode`); the saved settings format is unchanged. Bundled plugins were rebuilt against the new host.

## v4.8.0 — Sidebar collapse, MotionDeskTop-style

the "expanded" state (default) now shows an icon+label on every button (Theme/Language/Appearance/Artifacts/Projects/Settings) instead of bare icons - the "collapsed" state stays the familiar narrow icon-only rail. The collapse button now lives inside that same column (below the icons) and automatically follows the sidebar whether it's on the left or right, no more manual cross-column position math.

## v4.7.0 — Visual & usability pass

**vector icons** instead of emoji in window chrome, the main toolbar, and the sidebar (clean line-icon style) · **dark mode in neutral charcoal #171717** (instead of the previous warm brownish-black) · **sidebar collapse** with a toggle button below the icons, centered with them · **📋 Paste** buttons on the API key/username/password fields (a safe alternative to reading saved browser passwords, which was explicitly declined for security reasons) · the auto-continue-with-another-agent feature (v4.6.0) got more correct: a Yes/No pop-up the FIRST time, then it remembers the choice and continues automatically without asking again · Agent settings were reorganized into collapsible sections (less clutter). Live-tested on a real running instance (UI Automation, no keys): the Gateway endpoint was confirmed working end-to-end; found that Ctrl+Alt+Space (Kombos Anywhere) can silently conflict with another app on some machines (known issue, open for a fix).

## v4.6.0 — Kombos Gateway + automatic agent continuation

Kombos Gateway (an explicit request after the "final" v4.5.0 - an exception, not scope creep): a new local HTTP gateway, inspired by the open-source OmniRoute (github.com/diegosouzapw/OmniRoute, MIT) - an OpenAI-compatible endpoint (`http://127.0.0.1:PORT/v1/chat/completions`) other tools (VS Code, Cursor, Claude Code, etc.) can point at instead of talking to a provider directly. Routes automatically to Kombos's central agent, with automatic **fallback** to the next configured agent if the first fails (rate limit/quota/network) - the same spirit as OmniRoute's "automatic fallback across 359 providers," but configured entirely through Kombos's already-friendly GUI (Settings → Behavior: one checkbox + one port), not .env files/a CLI/Docker/a separate dashboard - this is the "friendlier OmniRoute" that was asked for. Secure by design: listens ONLY on 127.0.0.1, never on the network. No code was copied from OmniRoute (different language/architecture - Node.js there, C#/.NET here) - only the idea of a single local gateway with automatic fallback was built from scratch, using the keys you've already entered into Kombos. Alongside it, new **automatic continuation when Claude nears/hits its limit** - explicit user request: the FIRST time, a pop-up proposes the first already-configured agent (Yes/No), and your choice is remembered from then on - Kombos automatically draws on that same agent next time, without asking again, so the conversation/project keeps going uninterrupted. Settings → Behavior has the enable checkbox plus a "Reset" button to pick a different agent later. The reply bubble always shows which agent actually answered - no silent/hidden switching.

## v4.5.0 — FINAL VERSION

Kombos is now complete as a multi-tool - no version is planned after this one. A large final wave: **🔄 Check for updates** (Settings → About, manual only, never a silent download/install) · **Import from ChatGPT/Claude.ai** (their conversations.json export files) · **Kombos Anywhere** (Ctrl+Alt+Space opens a mini quick-capture bar from anywhere, with an option to add the answer to the main conversation) · **Multi-window** (detach any conversation into its own window, with "Copy all as Markdown") · **/image** (real image generation inside the conversation via the OpenAI Images API, using the already-saved ChatGPT key) · **Real-time collaboration** (two computers pointed at the same sync folder see each other's changes automatically, via file watching) · **Local analytics dashboard** (tokens-per-session chart plus a per-tool breakdown, no telemetry) · **Plugin SDK v2** (a "New Plugin" wizard scaffolds a ready-to-build project) · **Nexus Marketplace** (install a plugin from a folder or Git URL) · **Artifact live preview** (real HTML/SVG/Markdown rendering in its own window, not just a code list) · an accessibility pass (AutomationProperties.Name on key icons/window controls). On "response speed/cost": the standing cache-friendly system prompt (since v2.8.0) already applies to every agent; real automatic routing to a cheaper tool or batching were evaluated and deliberately NOT built (it would mean Kombos silently overriding the user's own agent choice, or doesn't fit real-time chat) - an honest choice, not an oversight.

## v4.3.0 — Local project search + message actions (second wave toward the final v4.5.0)

new `/search <keywords>` command - searches the active project's full content (not just the file tree like /readfile), locally, with term-frequency scoring, zero token cost (a "local RAG-lite" without embeddings/vector DB). Right-click on any message now offers "Copy as Markdown", "Copy as plain text", and "Quote in new message".

## v4.2.0 — Voice + Presets + Focus mode (first wave toward the final v4.5.0)

new 🔊 "Read aloud" button on every agent reply (local, free text-to-speech via System.Speech, no cloud/API key), and a new 🎤 voice-input button next to the message field (push-to-talk: press, speak once, press again - not continuous listening). New "Presets" section in Agent settings: save the current agent + instructions combo under a name, apply it again later with one click instead of retyping the same instructions. New "Focus mode" (F11, or the View menu on Windows Classic): hides sidebar/menu bar/header/tool catalog/status bar, leaving only the conversation - Esc exits it. v4.5.0 has been set as Kombos's FINAL version - everything from here builds toward that point; see the full roadmap for what's left.

## v4.1.0 — Real Light/Dark fix + conversation forking + Prompt Library

dark mode visibly "didn't work" on the Windows Classic skin - the real cause was found (Classic's palette completely ignored dark mode) and a real dark variant was added. New "Theme" option in Appearance with 3 states: Light / Dark / System (automatically and live follows the Windows theme). Also fixed the language/Artifacts popup position on Windows Classic (correctly anchored but with the wrong Placement, landing outside the window) and the too-narrow title field in "+ New Project". Research into similar open-source apps (LibreChat, NextChat, Cherry Studio) produced two new, original implementations: "🔀 Fork" a conversation from any message (a new independent conversation with the history up to that point, without altering the original), and a "📚 Prompt Library" (10 original starter prompts across 5 categories - zero token cost until you send one). Search across ALL conversations (title + content) was already implemented earlier.

## v4.0.0 — Milestone: skin/window fixes, Accounts, catalog pagination

skin/window fixes + Accounts + catalog pagination. The Windows Classic skin had forgotten popups (language, Artifacts, Projects/history) that stayed rounded and appeared at the sidebar's now-hidden position - fully fixed, along with a deeper cause: a MenuItem in the classic menu bar isn't a safe anchor once its menu closes, so popups were silently failing to open. The Nexus skin in dark mode now uses a neutral charcoal/graphite palette (Adobe Acrobat Pro dark-mode style) instead of the previous very dark one. Maximizing now respects the exact screen boundaries (taskbar/multi-monitor setups) instead of overflowing. The tool catalog now pages through tiles with side arrows instead of a scrollbar. New "Accounts" window (from the tray icon) showing which tools have saved details and opening the tool's real login/signup page in your browser - Kombos never logs in or signs up on your behalf.

## v3.9.0 — Projects (Claude Desktop style) + fixes

new "PROJECTS" section above the conversation list with a "+ New Project" button - group conversations under a name, new chats started inside a Project are auto-assigned to it. The attach button now accepts ANY file type (not just images) - .md/.txt/.json/code get added as text context to the chat. New optional username/password fields per agent in settings (DPAPI-encrypted, for your own reference only - never auto-fills any website login). New catalog tool "OmniRoute" (a third-party local AI gateway, community project - you need to start it yourself). GitHub's MCP connector is pre-filled as an example in the MCP servers list (needs OAuth that isn't automated yet). Fixes: the "Orbit" animated background now shows the orbit path line, and the leftmost gear in "Gears" no longer overlaps the animated title icon.

## v3.8.0 — Command Palette + Business Toolkit + Shared Projects

new Ctrl+K quick-command window searching across tools/commands/settings. New Business Toolkit (local plugins, zero token cost): /vat, /loan, /percent, /workdays (business days aware of Greek public holidays), /iban, /invoice-number. New "Shared Projects": publish a Project Memory project as a ZIP inside the sync folder - every computer with the same folder sees the list with a status (Pending/In progress/Completed) and can download the ZIP (there's no public API for claude.ai's Projects, so this is the real alternative). Fixes: the Windows Classic skin now has the correct gray background/navy titlebar everywhere, and the Nexus skin's vertical tab labels no longer get cut off.

## v3.7.0 — Visual upgrade + Creative Toolkit

two new skins (Windows Classic — square corners everywhere, raised 3D-bevel tiles, navy titlebar, and a CLASSIC MENU BAR — File/Edit/View/Tools/Help — replacing the icon sidebar entirely; Nexus — original orange branding, vertical tab rail in Settings). Every skin now has an authentic period accent color (Aero blue, Metro blue, Fluent blue, Classic navy). New Creative Toolkit (local plugins, zero token cost): /gradient, /aspect-ratio, /palette, /contrast (WCAG contrast checker), /favicon-checklist.

## v3.6.0 — Big "multi-tool" update

a new "Download & Install" gallery in Settings → Extensions for one-click install/uninstall of official plugins (Dev Toolkit with /json /base64 /hash /uuid /color /timestamp /regex /git /http /cron, Office Toolkit with /wordcount /lorem /password /diff /case, a Weather plugin) - all local, zero token cost. New "Hive Memory": whatever one agent learns (/remember, /hive) every agent now knows. New Handoff pipeline (🔗 button next to the message box): a draft reply from one agent, refined by a second. New "Project Memory": import a project as a lightweight index (file tree) instead of full content, pull in a specific file on demand with /readfile, and run a local compatibility check with /verify (runs the project's own build/lint, no AI call). A prompt-cache hit-rate indicator in the status bar, the catalog JSON is now built once instead of on every message, and older messages are automatically trimmed in very long conversations to save tokens.

## v3.0.0 — First complete, "shipped" release

an installer (KombosSetup.exe), no admin rights needed, with an optional desktop shortcut and start-with-Windows during setup. Full plugin system, prompt caching + MCP servers for Claude, safe message delete/conversation duplicate, an Artifacts panel, a conversations sync folder across computers, a first-run guide, automated tests, and major memory/CPU fixes - everything built since v2.7.0, bundled into one stable, tested release.

## v2.9.9 — Reduced memory/CPU usage

tool logos are now cached instead of being re-downloaded from the web on every theme/language/search change, the tool search box no longer rebuilds the whole catalog on every keystroke, and animated backgrounds now fully stop while Kombos is running hidden in the system tray instead of continuing indefinitely in the background.

## v2.9.5 — Clear split of settings entry points

the gear opens general app settings (Behavior), the "C" avatar opens the central agent's own personalized settings and collaboration with other agents (MCP) - still the same two, and only two, entry points into settings; a new "Conversations" sidebar icon for quick access to current and older chats.

## v2.9.0

A first-run onboarding guide with tutorial pages, safe deletion of a single message, duplicate a conversation, an "Artifacts" panel in the sidebar listing every code block from every conversation (copy/save), a conversations sync folder (OneDrive/Dropbox/network) for sharing across computers, and a fix for a bug where "Regenerate" on an error bubble could erase real history.

## v2.8.0

Prompt caching for Claude (cheaper turns whenever the system prompt/catalog doesn't change), remote MCP server support in Settings → Agent (Claude only), and a minimum-token-cost rule applied to every agent without exception (documented in code per provider).

## v2.7.0 — Plugin system

a new "Plugins" tab in Settings, an %AppData%\Kombos\plugins\ folder for third-party extensions, "/something" chat commands registered by plugins (sample included: /weather <city>).

## v2.6.0

A tool search box next to the category tabs - searches across all categories at once.

## v2.5.0

Pin favorite tools (⭐ on every tile and in the details panel - pinned ones show first within their category), a new "Behavior" tab in Settings (always on top, start with Windows, start minimized, notification sound), export/import a full JSON backup of your conversations, keyboard shortcuts (Ctrl+N new chat, Ctrl+, settings, Esc to close), and a "jump to bottom" button when you scroll up to older messages.

## v2.4.0

A system-tray notification when a reply arrives while the window isn't in the foreground, searching saved conversations now also matches their content (not just the title), an unsent draft is kept when you switch conversations, adjustable chat text size (Small/Normal/Large, in Appearance) for accessibility, and a "delete all saved conversations" button (with confirmation) in Settings.

## v2.3.0

API keys are now encrypted with Windows DPAPI (tied to your Windows account) before being written to disk, instead of plain text.

## v2.2.0

Markdown rendering in replies (bold/italic/inline code, code blocks with their own copy button), edit your own message before resending it (✏ on every user bubble), search within saved conversations, and several stability fixes: "Regenerate" now correctly replaces the old reply instead of adding a second one below it and no longer erases real history on failure; API keys now persist across restarts; fixed a possible conversation mix-up if a delayed reply arrived after switching to another conversation.

## v2.1.0

Rename saved conversations (✏ in the history list), custom instructions for the central agent (Settings → Agent), bigger and more distinguishable buttons next to the message box, Help and Version history fully split into separate, bold-headed sections.

## v2.0.0

Regenerate a reply, compare answers from multiple agents at once (⚖ next to the message box), multiple saved conversations with their own history (🕘) instead of one continuous chat, a system tray icon so Kombos keeps running in the background when the window is closed, and a global hotkey (Ctrl+Alt+K) to summon it from anywhere in Windows.

## v1.9.0

Real web search (toggleable, 🌐 next to the message box) via Claude's official server-side web search tool — it decides on its own when it needs to search, and the sources it found show up as clickable links under the reply.

## v1.8.0

Paste an image from the clipboard with Ctrl+V (e.g. a screenshot) straight into the chat, drag & drop an image/file/folder onto the chat panel (auto-detects whether it's an image attachment or context to import), boosted contrast on every animated background so they read clearly in any theme/skin.

## v1.7.0

10 selectable animated header backgrounds (Gears/Orbit/Waves/Grid Pulse inspired by Windows Optimizer, plus Node Network/Bokeh/Aurora/Starfield), a "New chat" button, a copy button on every reply, the ability to stop a reply in progress, a multi-line input box (Shift+Enter now actually inserts a newline), a fixed palette icon in the Appearance window.

## v1.6.0

Image attachments in chat (Claude actually "sees" them via the vision API), a toggleable visible extended-thinking panel above replies, a new dedicated gear button for general app settings (Agent/Project/Info) while the palette button now opens its own smaller window just for Appearance/Themes/Skins.

## v1.5.0

Appearance Settings is now a separate tabbed window (Agent/Appearance/Project/Info) instead of a popup menu that closed itself whenever another window got focus; fixed a bug where tool logos would show a plain letter instead of the real icon after switching the Windows theme.

## v1.4.0

Selectable visual "themes" inspired by Windows Vista/7/8/10-11 (corners, shadows, glossy buttons, Windows 8 Metro tiles) in the Appearance menu.

## v1.3.0

Real window-level transparency (no longer on panels/buttons) with a custom title bar, a startup splash that shrinks into the title's position, custom vector icons on category tabs (instead of emoji), a central AI agent picker (beyond Claude) with real chat for ChatGPT/Mistral/DeepSeek/Grok/Perplexity/Gemini, adjustable transparency levels & animated background options, full catalog translations in French/German.

## v1.2.0

Grouped settings menu (Agent, Appearance, Project, Info), a globe icon for language selection (more universal than a flag), a corrected UK flag, a white backing plate behind every logo for contrast in dark mode, an Aero visual style (transparency/shadow/animated background), whole-folder project import, chat export to file, real usage tracking for ElevenLabs, settings persisted across restarts.

## v1.1.0

Multilingual UI in 4 languages (Greek/English/French/German) with a flag picker, per-tool logos (with a fix for Microsoft Copilot), this help/version panel, project import from file, sidebar position setting, animated title icon & title font, general contrast/rendering fixes.

## v1.0.0 — First complete release

confirmed build/run on Windows, app icon, category tabs with real content switching, agent/login menu on "C" with per-tool key storage.

<!-- R5-CONTINUITY {"id":"R5-GOV-CONTINUITY-V2-DEV","baseline":"320e7868619f73d6212acf6811366b5d19a2c712","requirements":["R45-GOV-01","R45-GOV-04"],"existing":"V1 reusable check 9ea53a9ea823db4dfe0fdef574ff30402bc99c8e; validated V2 c29935ac59491fa303cf9ad36843440a22bdcaed, central run 50835892359 (30 regression cases, both jobs PASS).","delta":"Change only the existing reusable workflow pin to V2; record this exact governance delta in the existing journal.","paths":[".github/workflows/r5-continuity.yml"],"preserve":["Existing application source and branch history","All prior approved requirements, assets and local journals","Native CI, editorial, design and release gates"],"design":"Nonvisual governance-only change; no application or artwork modifications.","tests":"Central V2 30/30 PASS; exact repository invocation pending.","limitations":"Structural validation only; no branch protection or application certification."} -->

<!-- R5-CONTINUITY {"id":"R5-KOM-GATEWAY-STALLED-BODY","baseline":"63ddef42675095b2776d33ef587ca3276a8b7d82","requirements":["GS2-K02","KOM-03"],"existing":"GatewayServer request deadline, 8-slot concurrency limit and 1 MB body limit; installer guard of claude/r4-kombos 7e901c2 already covered by a7f4ab9 on this line, not re-applied.","delta":"Await each request body read with the deadline token so a stalled upload cannot hold a concurrency slot.","paths":["Services/GatewayServer.cs","Kombos.Tests/GatewayStalledBodyTests.cs"],"preserve":["Loopback-only binding, Host/browser/token admission","No provider call before a complete valid request","Body and concurrency limits"],"design":"Nonvisual; no new dependency or setting.","tests":"Regression failed before the fix (no response after 10 s at a 1 s deadline); full local Release suite 245/245 PASS on Windows.","limitations":"Only the request-body stall is covered; no soak, installed-app or third-party client acceptance; CI skipped for this push."} -->
<!-- R5-CONTINUITY {"id":"R5-KOM-PLUGIN-LOADING","baseline":"29f224eae88d5bb3f08bb16c24dda88a90948b1e","requirements":["R45-GOV-01","KOM-01"],"existing":"PluginTrust folder hash and approval prompt, per-plugin AssemblyLoadContext, bundled gallery, marketplace and scaffolder.","delta":"Restrict dependency resolution to hashed top-level files, never load a second host copy, search every dll for the plugin type, reference Kombos.dll in scaffolds and escape the name.","paths":["Services/PluginLoader.cs","Services/PluginScaffolder.cs","Kombos.Tests/PluginLoadingTests.cs"],"preserve":["Plugin contract IKombosPlugin/IKombosHost","Existing folder hashes and approvals","Bundled plugins and gallery install"],"design":"Nonvisual; no change to approval hashing or UI.","tests":"Full local Release suite 248/248 PASS; scaffold reference failure reproduced with dotnet build (CS0246 with .exe, 0 errors with .dll).","limitations":"Subfolder assemblies of manually copied plugins are no longer loaded; no installed-app, third-party plugin or real marketplace download acceptance; uninstalling a loaded plugin still needs it disabled and a restart; CI skipped."} -->
<!-- R5-CONTINUITY {"id":"R5-KOM-LAB","baseline":"773dc8d280c2edd7a852c03d30118cbbab21fcba","requirements":["KOM-01","KOM-02","KOM-03","R45-KOM-01","R45-KOM-02","R45-KOM-03","R45-KOM-04","K02.3","GS3-K05.2"],"existing":"Incremental project index, single gateway token, provider fallback, shared memory store, DPAPI settings, command palette.","delta":"Workflow engine, 15 templates and versioned JSON editing; in-memory BM25 passage retrieval with verifiable citations and evidence notebook; per-task routing and real-call evaluation; per-client gateway grants; memory export/import; secret masking; sibling-folder path fix.","paths":["Services/Lab/ProjectPaths.cs","Services/Lab/Retrieval.cs","Services/Lab/WorkflowEngine.cs","Services/Lab/WorkflowTemplates.cs","Services/Lab/WorkflowStore.cs","Services/Lab/Providers.cs","Services/Lab/Redactor.cs","Services/GatewayClient.cs","Services/GatewayServer.cs","Services/SettingsStore.cs","Services/HiveMemoryStore.cs","Services/ProjectMemoryStore.cs","LabWindow.cs","MainWindow.Lab.cs","MainWindow.xaml.cs","SettingsWindow.xaml.cs","CommandPaletteWindow.xaml.cs","Localization/L.cs","Kombos.Tests/LabWorkflowTests.cs","Kombos.Tests/LabProviderTests.cs","README.md"],"preserve":["Existing single gateway token and token-free legacy mode when no client exists","Existing settings and data files","No new dependency, no paid call without confirmation"],"design":"One Lab window in existing theme brushes and four languages; logic in Services/Lab.","tests":"Full local Release suite 264/264 PASS on Windows; all five Lab tabs rendered with isolated KOMBOS_DATA_DIR and a workflow dry run shown.","limitations":"No graphical DAG canvas (JSON step editor); no real provider or Ollama call; no real third-party gateway client; no manual clicking in the installed app; 100-200% DPI, dark theme and native-speaker review NOT VERIFIED; CI skipped."} -->

## R5 — Exclusive release notification channel

Exclusive persistent Windows/inline channel setting with Windows default for background availability; inline waits until visible active host, no fallback, bounded retry after refusal, post-await lifetime check, normalized monotonic version history, shared WPF candidate router; existing tray submission returns acceptance and bounds text.

<!-- R5-CONTINUITY {"id":"R5-KOMBOS-RELEASE-CHANNEL-20261227","baseline":"c2eb6c996e42a30efbaf29f6b2e90e56228b9d8a","requirements":["CORE-04","CORE-05"],"existing":"Automatic version watcher submitted an inline toast and a Windows balloon for the same event, marked before presentation and did not recheck lifecycle after network await.","delta":"Exclusive persistent Windows/inline channel setting with Windows default for background availability; inline waits until visible active host, no fallback, bounded retry after refusal, post-await lifetime check, normalized monotonic version history, shared WPF candidate router; existing tray submission returns acceptance and bounds text.","paths":["Services/TrayIconService.cs","Services/UpdateNotifier.cs","Services/SettingsStore.cs","MainWindow.Suite.cs","MainWindow.xaml.cs","SettingsWindow.xaml","SettingsWindow.xaml.cs","Localization/SuiteStrings.cs","Kombos.csproj","Kombos.Tests/SuiteTests.cs","CHANGELOG.md"],"preserve":["Existing manual check/installer consent, localization in four languages, one NotifyIcon, disabled setting and certified WPF pin","No new timer or extra popup"],"tests":"Two authored regression cases for exclusive routing, refusal/retry and version equivalence; not executed.","limitations":"Native WPF/Windows acceptance and candidate integration build pending; general reply and hotkey notifications retain existing channel."} -->

## R5 — Durable exclusive release notifications

Prevent stale checks from erasing notification acceptance; atomically replace the optional state cache and preserve the accepted version in memory when writing fails. Reuse the existing exclusive presentation path and shared WPF candidate router; no provider pin or release change.

<!-- R5-CONTINUITY {"id":"R5-KOM-UPDATE-NOTICE-ATOMIC-20261227","baseline":"db7f32808155fd20a2f6dc8985ba938198f5b398","requirements":["CORE-04","CORE-05"],"existing":"R5 exclusive channel routing with optional shared WPF router; persisted version watermark and ETag cache; latest Claude branch is five commits ahead of designated development lane.","delta":"Serialize check/presentation state transactions, preserve monotonic accepted version across stale network responses, atomically replace flushed JSON, reject in-process duplicate/reentrant presentation and retain watermark when disk write fails.","paths":["Services/UpdateNotifier.cs","Kombos.Tests/SuiteTests.cs"],"preserve":["One tray icon, selected channel only, no automatic fallback","Existing shared candidate router and production WPF pin","Manual update and installer consent, all four localizations","Existing Lab, gateway and plugin improvements"],"design":"Nonvisual state durability and routing hardening; no new window, dependencies or settings.","tests":"Four authored xUnit regressions (stale snapshot, in-flight check, two notifiers, write failure); Windows execution deferred to existing serial acceptance plan; no new PASS credit.","limitations":"Same-process coordination only, no interprocess or disk-failure persistence across restart; no Windows build, installer or visual acceptance in this session."} -->

<!-- R5-CONTINUITY {"id":"R5-KOM-UPDATE-NOTICE-OPTIONAL-CACHE-20261227","baseline":"01cf33b181895fc56b05c9245f3a1ec9990c1ac9","requirements":["CORE-04","CORE-05"],"existing":"Atomic state merge and exclusive presentation from previous commit.","delta":"Return merged in-memory check state even if optional cache cannot be written; avoid losing a successful release check.","paths":["Services/UpdateNotifier.cs","Kombos.Tests/SuiteTests.cs"],"preserve":["Existing atomic state replacement","Monotonic accepted version and exclusive routing"],"design":"Nonvisual behavior; preserve optional-cache semantics.","tests":"One additional xUnit regression for unwritable cache and successful release response; not executed.","limitations":"No new Windows CI or physical acceptance."} -->

### R5 Kombos — bounded project access and cancellable indexing

Reused the existing Lab path admission in legacy search/indexing; no second resolver. Added bounded reads, scan count and cancellation in all four languages. Retain all provider pins; native certification pending.

<!-- R5-CONTINUITY {"id":"R5-KOM-PROJECT-SCOPE-PROGRESS-01","baseline":"44279796b4b7a829c4efe1c05ae7a169a85bdc05","requirements":["KOM-02","Kombos-UI-ADOPTION"],"paths":["Services/Lab/ProjectPaths.cs","Services/ProjectMemoryStore.cs","MainWindow.xaml.cs","SettingsWindow.xaml","SettingsWindow.xaml.cs","Localization/L.cs","Kombos.Tests/Release497Tests.cs"],"existing":"Latest Lab branch already provides ProjectPaths.Resolve, citations and local retrieval; legacy /readfile uses the resolver. Legacy /search still bypasses it and reads unbounded files; index scan has no visible progress/cancel in Settings.","delta":"Extend existing path resolver for absolute paths, traversal, NTFS streams and root links; reuse it in legacy search and indexing. Bound legacy reads, disclose partial coverage, cancel hashing, atomically save index, avoid late context insertion after conversation change. Add localized progress and cancel in existing Settings Project panel.","design":"Reuse existing dynamic brushes and native WPF controls. Real scanned-file count, indeterminate progress rather than invented percent; live-region status. No duplicate retrieval engine, new window or skin.","tests":"Two xUnit regression methods authored, old suite retained. Exact source patch anchors checked; no Windows execution or visual capture yet.","limitations":"No filesystem sandbox against concurrent replacement. Native tests, installer and physical review pending. No new CI queue started.","preserve":["Existing Lab workflows, citation verification and retrieval","Existing theme and localization system","WPF ABI and published pins","Exclusive notifications and parallel branch changes"]} -->

<!-- R5-CONTINUITY {"id":"R5-KOM-PROJECT-SCOPE-ROOT-02","baseline":"a8b32461b6384fa093455ea6f56e2f924daeb3fd","requirements":["KOM-02"],"paths":["Services/Lab/ProjectPaths.cs","Kombos.Tests/Release497Tests.cs"],"existing":"Shared resolver checks path components before access; its prior loop may pass beyond a drive root and Exists can hide a dangling link.","delta":"Terminate at the exact root; inspect attributes directly and allow only specifically missing paths for approved output creation.","design":"Nonvisual correction of the existing resolver, no alternative implementation.","tests":"One authored xUnit regression for drive-root and missing-output resolution; not run on Windows.","limitations":"Concurrent filesystem mutation is not a sandbox; physical and native acceptance pending.","preserve":["Existing project and Lab workflow paths","Explicit approval for writes","No production pin or release change"]} -->

### R5 Kombos — workflow execution and visual steps

Exclusive background execution, cancellation, actual step status and dependency cards. Dry runs no longer change checkpoints; reset requires confirmation. Native verification pending.

<!-- R5-CONTINUITY {"id":"R5-KOM-WORKFLOW-EXECUTION-VISUAL-01","baseline":"14194da7fdf9c46fdb0c2575fd4b873f29ae2d92","requirements":["KOM-01","CORE-04"],"paths":["LabWindow.cs","Services/Lab/WorkflowEngine.cs","Kombos.Tests/LabWorkflowTests.cs"],"existing":"Existing validated DAG engine and Lab JSON editor, templates, provider cap and checkpoint. Two buttons could run simultaneously; local synchronous work on dispatcher; no step status, reset could erase a live checkpoint.","delta":"Exclusive workflow gate, cancellable background engine, dispatcher-only provider/approval interactions, immutable provider/model selection, real step progress and dependency cards, confirm checkpoint reset, fresh read-only dry run, cancellation recheck before writes.","design":"Reuse Lab window and existing brushes, localized status labels and actual graph dependencies. No new dependencies or duplicated engine; JSON editor retained.","tests":"Added two xUnit regressions for read-only preview/progress and cancel during write approval. Not executed on Windows; code reviewed against existing engine.","limitations":"Not a draggable DAG canvas. No real provider call, native rendering or installer acceptance yet. No additional CI queue.","preserve":["Existing 15 templates, typed inputs and explicit write approval","Provider call cap and no silent fallback","Existing theme/4 languages and production WPF pin","Prior cumulative evidence"]} -->

### R5 Kombos — bounded local retrieval and visible coverage

Existing BM25 now limits its corpus and retained passages, discloses incomplete coverage, supports cancellation and validates citation bounds. Native tests pending.

<!-- R5-CONTINUITY {"id":"R5-KOM-RETRIEVAL-BOUNDED-COVERAGE-01","baseline":"6c999111c831fcb6c8eb33d6aed3e764bfc642c1","requirements":["KOM-02","CORE-04"],"paths":["Services/Lab/Retrieval.cs","LabWindow.cs","Kombos.Tests/LabWorkflowTests.cs"],"existing":"Existing local BM25 retrieval, citation hashing and notebook; prior implementation retained all chunk text and dictionaries across up to 5000 files, silently excluded files and had no search cancellation or coverage display.","delta":"Bound per-file reading, corpus chars/chunks and query terms; retain only matching passage metadata, preserve BM25 frequency/length statistics, deduplicate paths, report coverage and protect citation bounds. Add actual local search busy status, cancellation, scanned-file counts and stale-project guard.","design":"Reuse Lab research tab, theme brushes and four languages, no cloud or new engine. Explicit partial coverage rather than false completeness.","tests":"Three authored regressions for skipped/duplicate paths, resource limit and citation validity, cancellation and overflow bounds. Not executed on Windows.","limitations":"Corpus caps deliberately allow partial coverage; preview excerpts remain limited to 1200 characters. Native visual and end-to-end acceptance pending; no parallel CI.","preserve":["Existing BM25 algorithm, citation verification and notebook export/purge","Local-only processing and production dependency pins","Existing Lab UI and translations"]} -->

### R5 Kombos — durable provider evaluation

Record each completed call before proceeding, cancel the remaining work, expose real progress and compare only the latest workload. No automatic quality rating. Native tests pending.

<!-- R5-CONTINUITY {"id":"R5-KOM-EVAL-DURABLE-PROGRESS-01","baseline":"2022afc349942fdceac615a7c959bc2d524a64bd","requirements":["KOM-03","CORE-04"],"paths":["Services/Lab/Providers.cs","LabWindow.cs","Kombos.Tests/LabProviderTests.cs"],"existing":"Existing provider comparison records real calls, but persists only after a full batch; cancellation loses completed results. Summary mixes unrelated workloads.","delta":"Persist each completed result before next call, stop on storage failure, bound prompt length and stored replies, redact known secret shapes, add exclusive cancellable evaluation and actual call progress/success bars for latest workload. Keep human-only rating.","design":"Reuse provider Lab panel and dynamic brushes; report actual success count, not estimated quality. Four-language labels and cancellation.","tests":"Two authored regressions for cancellation and persistence failure, previous provider tests retained. No actual provider calls or native tests executed.","limitations":"A cancelled in-flight provider may still charge; no fabricated result for that request. Latest-workload summary only, historical results still listed. Native UI/installer certification pending; no parallel CI.","preserve":["Existing explicit cost approval and cap","Local/remote routing and no silent fallback","Provider keys, existing WPF pin and no automatic publication"]} -->

### R5 Kombos — editable workflow graph

Connected nodes, dependencies, typed inputs and arguments use the existing validated template and versioned save. Native acceptance pending.

<!-- R5-CONTINUITY {"id":"R5-KOM-GRAPH-EDITOR-VISUAL-20261227","baseline":"1d04dfeb1bc52fd9f60b127dca9602292c6e62fd","requirements":["KOM-01","CORE-04"],"existing":"Existing validated DAG engine, JSON version store, 15 templates, execution status cards. No editable connected graph.","delta":"Add graphical layered node/edge editor with node kind and argument editing, dependency checkboxes, typed input add/edit/remove, validation against the existing parser and cycle checks, and save through the same versioned store. No separate execution or persistence owner.","paths":["Services/Lab/WorkflowStore.cs","Services/Lab/WorkflowGraphDraft.cs","WorkflowGraphEditor.cs","LabWindow.cs","Kombos.Tests/WorkflowGraphDraftTests.cs"],"preserve":["Existing templates, checkpoint semantics, explicit provider/write approval and cap","Current WPF skin resources and four languages","JSON advanced editor and existing pinned DLL"],"design":"Real WPF controls and canvas lines, keyboard-selectable nodes, scrollable inspector and automatic DAG layout; no static mockup or custom image. Native visual review still required.","tests":"Four authored xUnit regressions for layers, immutable edits, cycles/dangling links, typed inputs. Not yet executed.","limitations":"Auto layout, not arbitrary drag positioning; native visual and exact candidate build pending. No new standalone Windows queue."} -->

## OPSIS.UI 0.7.0 stable adoption — 2026-12-27

Adopt the exact stable WPF library in normal builds; the new pin and bytes match the published release. The shared notification router is now enabled in normal builds. Previous exact binary acceptance is 285/285 tests in run 52057591603. New normal-build and installer acceptance pending.

<!-- R5-CONTINUITY {"id":"R5-KOMBOS-UI070-STABLE-ADOPTION-20261227","baseline":"fb74fb7b31f8360286e3f311b454d015e1e198c8","requirements":["UI-PRODUCER","CORE-04"],"existing":"Prior normal-build WPF pin 0.6.1. Exact stable binary accepted in central run.","delta":"Adopt released WPF bytes and normal hash guard; preserve ABI and manifest-based publishing. Enable existing shared NotificationRouter in normal builds; no duplicate notification fallback.","paths":["Kombos.csproj","libs/Opsis.UI.Wpf.manifest.json","libs/Opsis.UI.Wpf.dll","Services/UpdateNotifier.cs"],"tests":"285/285 earlier tests in run 52057591603 with exact stable binary; new normal-build certification pending.","preserve":["Existing product UI and data","Stable ABI 0.6.1.0, fail-closed hash checks","Candidate publish guards and rollback"],"limitations":"No new application release or installer/physical certification."} -->

## R5 — Stable shared notification admission in normal builds

<!-- R5-CONTINUITY {"id":"R5-KOM-UI070-STABLE-NOTIFICATION-20261227","baseline":"30e13c342675bc62b86de9b8949d641a2bf1effd","requirements":["CORE-04"],"existing":"Stable DLL and normal pin already committed by concurrent source lane; notification router was compiled only in explicit certification mode.","delta":"Activate the already certified WPF shared API in normal builds; preserve source and tests, no parallel notification path.","paths":["Kombos.csproj"],"tests":"Prior 285/285 exact provider/candidate-mode tests; new normal build pending.","limitations":"No new installer or physical acceptance."} -->

# Changelog

All notable changes to Kombos, summarized here for GitHub. The full changelog - in all 4 supported
languages (Greek, English, French, German) - is always available inside the app itself, via the Help panel's
"Version history" tab.

## v5.1.0 — Windows development (next final release target)

- Evaluation: confirm and record the requested model, separate model-specific historical results and CSV evidence, refuse a changed model before sending. Legacy records retain unknown model identity.

<!-- R5-CONTINUITY {"id":"R5-KOM-03-REQUESTED-MODEL-EVALUATION-20261227","baseline":"f1f4ef84dc2c8208db3d9e55070f687beb52f580","requirements":["KOM-03","R45-KOM-03"],"existing":["Existing evaluation has workload, provider, prompt ordinal, real latency and token counts but no model identifier","MainWindow.CallProviderAsync resolves configured model immediately before real send"],"delta":"Freeze and confirm requested model per selected provider, reject changed model before send, store requested model in existing result schema and CSV, separate old unknown models and model-specific summaries, update four-language help.","paths":["Services/Lab/Providers.cs","MainWindow.Lab.cs","Services/ClaudeClient.cs","LabWindow.cs","Kombos.Tests/LabProviderTests.cs","Localization/L.cs","CHANGELOG.md"],"preserve":["Existing provider call cap, explicit approval, cancellation, redaction and manual ratings","No implicit fallback, no extra provider requests","Legacy records remain readable","No release publication or parallel certification"],"design":"Reuse existing evaluation panel, result store, provider client and measured bars. No second evaluation engine.","tests":"Two regression methods authored, not run; source checks only.","limitations":"Records requested model, not provider-reported resolved model or weights; account/endpoint identity and monetary cost remain separate. Windows build/native acceptance pending."} -->

- Enforce typed indexed project-file inputs before workflow side effects, with native file selection and actual read/backup scope admission. Synchronize Windows executable, installer, release-check and four-language version help at 5.1.0.

<!-- R5-CONTINUITY {"id":"R5-KOM-510-TYPED-PROJECT-FILE-ADMISSION-20261227","baseline":"b0ec0011710225458f07b753f4259638ec5c3c6d","requirements":["KOM-01","R45-KOM-01","R45-KOM-04"],"existing":["All 15 workflow templates and native graph editor already exist","InputType.ProjectFile previously had no preflight admission and used a generic text field","ProjectPaths already provides traversal and symlink protection; existing project index defines admitted file scope","Published 5.0.0 is a separate release"],"delta":"Set Windows next final target 5.1.0 in assembly, localization, installer, pre-release script and four-language help. Make ProjectFile input an editable indexed file picker with preflight enforcement before side effects; enforce index for actual reads and backup sources, including dynamic references.","paths":["Services/Lab/WorkflowEngine.cs","LabWindow.cs","Kombos.Tests/LabWorkflowTests.cs","Kombos.csproj","Localization/L.cs","installer/Kombos.iss","tools/pre-release-check.ps1","README.md","CHANGELOG.md"],"preserve":["Existing 15 templates, versioned graph editor, scope/checkpoint and approval","Stable OPSIS.UI and R7 media pins","Existing published v5.0.0 and Linux lane","No new provider or extra certification queue"],"design":"Reuse existing WPF controls and the canonical ProjectPaths/index; no second file catalog or workflow engine.","tests":"Two regression methods authored covering missing index admission before side effects, valid dry-run and dynamic read blocking. Version anchors checked, native build and tests not executed.","limitations":"Not a published release or full roadmap completion. Existing path TOCTOU and non-file typed outputs need further reconciliation. Full native and installer certification pending."} -->

### Earlier post-5.0.0 development changes (included in the 5.1.0 source)

- Windows: explicitly relocate a selected citation to a unique exact new line range, preserving the original evidence and refusing ambiguity or changed source.

<!-- R5-CONTINUITY {"id":"R5-KOM-02-EXPLICIT-CITATION-RELOCATION-20261227","baseline":"acafd949007d987c5c5a1db4103916b01f1a64fa","requirements":["KOM-02"],"existing":["Retrieval.Verify identifies Moved but returns no new range","EvidenceNotebook supports keeping, export and selected removal only","LabWindow.BuildResearch already owns research UI and current notebook"],"delta":"Add explicit unique exact citation relocation, reject duplicate ranges or changed/missing text, revalidate saved entry and source before write. Native four-language action with old/new line confirmation. Preserve source, note, quote and ID.","paths":["Services/Lab/Retrieval.cs","LabWindow.cs","Kombos.Tests/LabWorkflowTests.cs","CHANGELOG.md"],"preserve":["Existing BM25 and Verify compatibility","Stable OPSIS.UI","Windows release and Linux branch unchanged","No provider calls or extra queue"],"design":"Reuse saved evidence selection and existing notebook controls; no second index or storage.","tests":"Two regression methods authored for successful exact relocation, stale/ambiguous/tampered/missing refusal, cancellation and source preservation. Not executed.","limitations":"Existing hash format retained; no inter-process lock or filesystem transaction. Native build/UI acceptance pending."} -->

- Windows: verify actual generated output before write-checkpoint replay; missing or changed outputs block continuation without repeating the side effect.

<!-- R5-CONTINUITY {"id":"R5-KOM-01-WRITE-CHECKPOINT-OUTPUT-ADMISSION-20261227","baseline":"02576c3fa8f81b3da900b1dec45c636acd34a6e8","requirements":["KOM-01","R45-KOM-04"],"existing":["Shared WorkflowEngine already reuses matching write signatures","Existing output folder and no-overwrite write action"],"delta":"Before replaying a write result, verify safe output path, requested filename family and exact current UTF-8 content; missing or changed files block dependent steps without another write or overwrite. Add deterministic changed/missing regression.","paths":["Services/Lab/WorkflowEngine.cs","Kombos.Tests/LabWorkflowTests.cs","CHANGELOG.md"],"preserve":["Provider call accounting","Explicit approval and no overwrite","Existing signature and scope","No new queues"],"design":"Reuse existing engine and failed step display.","tests":"New regression authored not executed.","limitations":"Does not validate backup checkpoints or eliminate filesystem races; native acceptance pending."} -->

- Windows: synchronize the selected evaluation's metrics, actual replies, rating and selected CSV export; retain separate all-results export. Failed-only groups display no successful-call latency.

<!-- R5-CONTINUITY {"id":"R5-KOM-03-SELECTED-EVALUATION-EVIDENCE-20261227","baseline":"af03d601a1bf8ce2ba9cbcbea68c350a3c02c587","requirements":["KOM-03","CORE-04"],"existing":"Workload selector filtered metrics only; replies and rating still showed all workloads.","delta":"Bind metrics and replies to one workload snapshot, retain selection by object identity, separate selected and all CSV export, suppress missing median for failed-only groups.","paths":["LabWindow.cs","CHANGELOG.md"],"tests":"Source anchors checked; native tests not executed.","limitations":"Native WPF acceptance pending; published release unchanged; no additional queue."} -->

- Windows: show actual workflow output during execution and retain reported results after cancellation or storage failure.

<!-- R5-CONTINUITY {"id":"R5-KOM-WINDOWS-LIVE-WORKFLOW-OUTPUT-20261227","baseline":"b5b0607bb6f501eda08ebccda5205a097000d725","requirements":["KOM-01","R45-KOM-04"],"existing":["LabWindow existing workflow graph, actual step status and progress callbacks","Output was populated only after entire run returned"],"delta":"Render bounded actual step results in dependency order on each report, using existing four-language status mapping; retain completed output after cancellation or checkpoint failure. Replace duplicate final-output formatter.","paths":["LabWindow.cs","CHANGELOG.md"],"preserve":["Existing native WPF cards, progress count and workflow engine","Explicit write approval and provider budget","Published Windows release unchanged","No extra queue"],"design":"Reuse existing output control and graph; no second visualization or renderer.","tests":"Source anchors checked; native rendering and regression not executed.","limitations":"Live native acceptance pending; no claim that unreported output was retained."} -->

- Workflow resume now requires the same definition, project, inputs and selected route/model; explicit reset on mismatch.

<!-- R5-CONTINUITY {"id":"R5-KOM-01-EXACT-RESUME-ADMISSION-20261227","baseline":"fc508f69f678dfa46e0aa27d57edb80c423addcb","requirements":["KOM-01","R45-KOM-01","R45-KOM-04"],"existing":"15 executable templates and dry-run tests already exist. Windows resume accepted different provider/model and silently replaced checkpoints with different scope.","delta":"Bind checkpoint to exact definition hash, template/version, inputs, project, provider/model, refuse scope mismatches without overwriting, show bilingual/multilingual checkpoint failure recovery; add regression for scope mismatches and preservation of attempt count.","tests":"New regression authored not executed. Existing all-15 template fixture retained.","limitations":"Legacy checkpoints without scope must be explicitly reset; exact Windows acceptance still pending; provider identity is selected route/model, not a remote account fingerprint."} -->

- Workflow execution now stops on checkpoint storage failure; late cancelled provider results cannot advance dependent steps.

- Browse previous evaluation workloads and compare measured latency as well as successful calls.

<!-- R5-CONTINUITY {"id":"R5-KOM-WINDOWS-HISTORICAL-EVAL-DASHBOARD-20261227","baseline":"34ea561892dc174d8078d5cd328e6cfa422e179a","requirements":["KOM-03"],"existing":"Dashboard shows latest workload success bars only, despite stored previous workloads and measured latency.","delta":"Add workload selection, comparable measured median latency bars for successful calls, automatic selection of new workload on completed result, and disable ratings for failures.","design":"Reuse existing native controls and shared Evaluation.Summarize; no invented metrics or additional calls.","tests":"Source reviewed; not compiled or visually accepted.","paths":["LabWindow.cs"],"preserve":["Stable OPSIS.UI","Linux branch unchanged","No extra queue"],"limitations":"Native rendering and actual provider acceptance pending; result list remains all stored calls."} -->

- Render saved-evidence list and citation text from the same notebook snapshot.

<!-- R5-CONTINUITY {"id":"R5-KOM-WINDOWS-EVIDENCE-SNAPSHOT-20261227","baseline":"2e0cd80fa4c77ec4fead28ccce46f48303d3ae4a","requirements":["KOM-02","CORE-04"],"existing":"Research panel reads notebook twice for list and text, potentially showing different entries after external edits.","delta":"Render both views from one admitted snapshot; keep explicit export reading the latest stored entries. Extend existing selected removal test.","design":"Reuse notebook formatter and current WPF panel.","tests":"Regression authored not executed.","paths":["Services/Lab/Retrieval.cs","LabWindow.cs","Kombos.Tests/LabWorkflowTests.cs"],"preserve":["Stable OPSIS.UI","Linux branch unchanged","No additional queue"],"limitations":"No multi-process locking; native acceptance pending."} -->

- Prevent a null stored routing map from breaking the provider panel.

<!-- R5-CONTINUITY {"id":"R5-KOM-WINDOWS-ROUTING-PANEL-RECOVERY-20261227","baseline":"bb6dd4ff2446dfc54fa7c5f2896faca833eb98f2","requirements":["KOM-03","CORE-04"],"existing":"Route ordering tolerates null Preferred, but existing Windows provider panel dereferences the stored preference map on startup.","delta":"Normalize a null deserialized preference map and guard panel binding; regression verifies existing LocalFirst choice is preserved.","design":"Reuse existing settings loader; no overwrite during reading or provider calls.","tests":"Source anchors checked; regression not executed.","paths":["Services/Lab/Providers.cs","LabWindow.cs","Kombos.Tests/LabProviderTests.cs"],"preserve":["Stable OPSIS.UI","Linux branch unchanged","No extra queue"],"limitations":"Malformed settings recovery behavior otherwise unchanged; native panel acceptance pending."} -->

- Research: select and remove individual saved evidence entries without touching source files.

<!-- R5-CONTINUITY {"id":"R5-KOM-WINDOWS-SELECTED-EVIDENCE-20261227","baseline":"5ec62e6229b74536514ab91f07ea9cbd450998d9","requirements":["KOM-02","R45-KOM-02"],"existing":"EvidenceNotebook already supports Remove(id), but Windows Research only offers bulk purge and read-only markdown display.","delta":"Add native saved-evidence list with source label/time, explicit selected removal, confirmation, empty selection guard, accessible labels and four languages. Display read failure without destroying existing notebook; regression verifies only selected ID removed and source unchanged.","design":"Reuse existing notebook, source verification and native WPF controls. No extra storage or provider call.","tests":"New regression authored, not run; baseline previous Windows release gate remains separate.","paths":["LabWindow.cs","Kombos.Tests/LabWorkflowTests.cs"],"preserve":["Stable OPSIS.UI","Linux branch unchanged","No source file modifications","No extra queue"],"limitations":"Exact native UI acceptance pending. Notebook storage concurrency not changed."} -->

- Harden provider routing, cancellation and spreadsheet-safe comparison exports.

<!-- R5-CONTINUITY {"id":"R5-KOM-WINDOWS-PROVIDER-EVALUATION-INTEGRITY-20261227","baseline":"f71072649c0f1f958c7b56b7c76c25a1289102b7","requirements":["KOM-03","GS2-K01","GS3-K05"],"existing":"Windows exact 52087582073 passed 305/305 plus security/installer. Existing shared evaluation and route engine; late successful call can persist after cancellation, CSV protection only checks first character, corrupt null preferences can break routing.","delta":"Refuse unavailable local route even if passed in available list; tolerate null preferences and blank/duplicate routes; discard late results on cancellation; ignore ratings of unsuccessful calls; protect CSV leading whitespace/control-character formula cells. Add five deterministic test cases.","design":"Reuse canonical Windows provider engine and CSV encoder; no new dependencies or remote calls, no Linux branch modification.","tests":"Source anchors checked; tests authored, not executed. Exact earlier Windows PASS remains on baseline only.","paths":["Services/Lab/Providers.cs","Kombos.Tests/LabProviderTests.cs"],"preserve":["Stable OPSIS.UI","Exact R7 and installer","Existing provider approval and cost caps","Linux branch unchanged","No release or extra queue"],"limitations":"No new build or physical acceptance; actual live provider comparison still requires approved provider access."} -->

- Reconcile legacy migration with the actual security boundary: verified log shows intentional refusal rather than broken installation. Test refusal plus separate legacy uninstall/reinstall, retained data and explicit startup selection; correct four-language instructions and migration guide.

<!-- R5-CONTINUITY {"id":"R5-KOM-500-SAFE-LEGACY-MIGRATION-20261227","baseline":"39e31045e95364ca64469daf9eba07b13d768aef","requirements":["GS2-K01","GS2-K04","R41-INSTALL-REPAIR"],"existing":"Run 52082790672: 305/305 tests, zero Gitleaks findings, Defender passed, native intro and reduced motion passed, fresh install/repair/uninstall passed. Actual artifact 17965223447 new-setup.log shows KOMBOS_LEGACY_PER_USER_MANUAL_MIGRATION_REQUIRED and Inno exit 7. Existing elevated installer intentionally blocks old user-writable uninstaller; old UPDATE-MIGRATION.md contradicts actual policy.","delta":"Preserve refusal; clarify four localized migration instructions and update public migration guide. Correct E2E to verify safe refusal leaves legacy program, startup, settings and private fixture unchanged, then separately uninstall exact official fixture, install new setup and verify preservation and selected startup. Stop on failed setup rather than hashing absent files.","design":"Reuse existing Inno wizard, normal Windows Settings and startup task. No registry-selected executable invocation or elevated removal in production.","tests":"Exact new run pending; actual legacy refusal evidence and previously passed native playback/repair remain linked. Separate legacy fixture action only on disposable test, not proof of unelevated UAC interaction.","paths":["installer/Kombos.iss","tools/e2e-installer.ps1","UPDATE-MIGRATION.md"],"preserve":["No elevation of user-writable code","Exact stable WPF and R7 media","Existing strict security and lifecycle gates","Separate Windows release lane"],"limitations":"Manual legacy migration remains necessary; no automatic privileged migration or physical UAC certification. Installer release remains pending."} -->

- Installed R7 now returns poster fallback rather than crashing. Add diagnostic reasons and two actual disposable-system motion states, with setting restoration and no accessibility override in production.

<!-- R5-CONTINUITY {"id":"R5-KOM-500-NATIVE-INTRO-MOTION-FIXTURE-20261227","baseline":"f19149200358b76ba238e8047f458562b62dc902","requirements":["GS2-K03","GS2-K04","R41-INSTALL-REPAIR"],"existing":"Run 52082389620: 305/305, clean Gitleaks, Defender and setup admission succeeded; intro no longer crashes after StartupUri fix but returned poster fallback code 3. Exact fallback reason not yet known.","delta":"Add bounded reason codes to the existing intro process stderr; on hosted disposable Windows use Win32 client-area animation read/set/restore to test actual progressing video and independently test intentional reduced-motion poster. Outside hosted runner do not change accessibility settings. Capture crash evidence and keep playback requirement strict.","design":"Preserve all existing native player, poster, reduced-motion and high-contrast protections. No bypass or replacement renderer.","tests":"Actual installed process must exit 0 with motion enabled, 3 with reduced motion; report stderr reason and fail on decoder errors or mismatch. New exact serial run pending.","paths":["IntroWindow.cs","tools/e2e-installer.ps1"],"preserve":["Exact R7 and stable WPF hashes","Defender, NuGet and Gitleaks release gates","No production accessibility changes or auto publication"],"limitations":"If decoder unavailable even with motion enabled, acceptance stays blocked and diagnostic identifies reason; no physical display claim."} -->

- Fix invalid WPF StartupUri=null assignment in installer-only startup after actual installed intro exited with a CLR exception. Keep ordinary startup using the original MainWindow.xaml URI and capture limited crash evidence on failure.

<!-- R5-CONTINUITY {"id":"R5-KOM-500-WPF-STARTUP-URI-20261227","baseline":"b9856bc94109a9ccf510afe12fe5f00271614ba5","requirements":["GS2-K03","GS2-K04","R41-INSTALL-REPAIR"],"existing":"Windows run 52081740108 passed 305 tests, zero Gitleaks findings, Defender gate and actual installation with verified R7 and stable WPF bytes. Installed intro process exited with CLR exception code -532462766; source set StartupUri=null even though WPF explicitly throws ArgumentNullException in that setter.","delta":"Remove declarative StartupUri, choose original MainWindow.xaml only for normal startup and leave URI unset for installer intro; retain exit codes and collect bounded application crash diagnostics on disposable runner.","design":"No change to R7 bytes, main window, player controls, or app UI.","tests":"Re-run exact existing Windows serial acceptance including installed media playback; actual results pending. WPF contract: https://learn.microsoft.com/en-us/dotnet/api/system.windows.application.startupuri?view=windowsdesktop-11.0","paths":["App.xaml","App.xaml.cs","tools/e2e-installer.ps1"],"preserve":["One main window per startup path","Original normal BAML startup","No bypass of Defender, video progress, or repair gates","No release before exact acceptance"],"limitations":"Root-cause candidate verified against WPF API; actual playback still needs the next run. Physical acceptance separate."} -->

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

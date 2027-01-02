# Copilot instructions — Michel's Life

## Owner decision — 2027-01-02: Michel's Life Windows and Android in parallel

Michel explicitly resumes full Android development alongside Windows, not only during desktop QA. This product-specific phase change supersedes older Windows-first/Android-suspended and desktop-paused instructions for Michel's Life only; other apps retain their applicable mandates. Both platforms are first-class, with one domain/state model and platform-appropriate UX, separate native acceptance, independent version numbers and the existing official distribution channels. Preserve approved UI, assets, personal data, account isolation, and current signed APK/update feed. Work on independent scopes, check live Git and reconcile existing PRs before writing; no persistent reservations. Prioritize P0 data integrity and native QA on both platforms; shared changes require both applicable automated gates. Follow the master 2026-12-29 standing FINAL release authorization and 2026-12-12 post-release owner review policy; no gate bypass, RC/Developer Edition, new paid service, or real private-data mutation. A platform-specific failure does not block an unrelated eligible platform release. This decision does not certify any candidate, provider, or device.



## Desktop About placement (mandatory)

Every desktop application must display a clearly labeled, usable **About** action in its **fixed top application header** from initial launch and in every workspace. It must remain visible when the window is compact/high-DPI, the body is scrolled or a sidebar is collapsed; footer-only, Home-only, offscreen or hidden-overflow About is forbidden. Keep the header outside the scroll container and validate its actual rendered visibility and click bounds. Source of truth: `michels-lab/Michel-Software-Standards/standards/BRAND_NATIVE_INTERFACE_STANDARD.md`.

Read `AGENTS.md`, `.michelslab/project.yml`, `MICHELS_LAB_PROJECT.md` and the relevant audit log before making changes.

Keep requested changes surgical. Preserve the accepted visual system unless redesign is explicitly in scope. Do not silently alter unrelated themes, backgrounds, Current Chapter, typography or assets.

Respect the generated frontend/AppBundle release architecture. Inspect existing workflows and tools before modifying generated output or release behavior.

Desktop and Android require platform-appropriate validation. Never claim device, OAuth, cloud round-trip, Play delivery or animation behavior was validated unless that validation actually occurred.

Never commit secret values. Update the relevant project audit log for meaningful work. Do not release unless explicitly assigned.

Official Michel's Life branding is geometry-first. Preserve the approved mountain/path/star geometry, but adapt color/material/motion to the surface. Use the motif in progress, missions, achievements and chapter UI where appropriate. Do not satisfy branding by repeatedly pasting the SVG into screens; the logo is a design language, not a sticker.

Product identity / About are fundamental product contracts. Treat the approved mountain/path/star geometry as the visual foundation across the app, not as a sticker. About must lead with Michel's Life identity/version, then About the author with the canonical Michel Duarte portrait, then the official Michel's Lab parent-brand mark, then social links rendered as **network icon + visible network name** using canonical profile URLs.



For logo/About/branding work, follow the Michel-Software-Standards Product Identity Standard and BRAND_ADOPTION_PLAYBOOK. Replace actual platform identity references, adapt the official geometry to this app's existing visual language, avoid sticker-style logo placement, preserve unrelated behavior, validate the build, and do not release without explicit authorization.

## Structured handoff requirement

For any tracked Michel's Lab task, return enough machine-readable continuation context for the master handoff registry:

- task ID and repository;
- owner/role and branch;
- outcome;
- commits and areas changed;
- validations that **actually ran** and their real result;
- evidence status: `verified`, `inferred`, or `blocked`;
- remaining work;
- blockers/manual evidence still required;
- suggested next owner/role when useful.

Do not list planned tests/builds/device checks as completed validation. If required validation was not performed, the task must be released/handed back with that work pending rather than described as complete.

<!-- MICHELSLAB_SHARED_CONTRACT_BEGIN id=child-agent-core version=2026-12-29.1 -->
# Michel's Lab shared child-agent contract

This managed block is cross-project policy. Repository-specific instructions may add stricter local rules outside this block, but they must not weaken or contradict it.

## Universal owner mandate — 2026-12-29: permanent FINAL publication authority

All current and future Michel's Lab applications: publish FINAL stable releases of the app in the current work scope when all mandatory exact-artifact automated gates pass, inside or outside Granada. Do not ask Michel for per-app/per-version confirmation; absence of individual authorization is not a release hold. Keep exact versioned technical receipts, consumed request/replay prevention, signing, installation, data protection, security, checksums and distribution evidence. Explicit objective/product holds remain binding; no RC, beta, Developer Edition, unrelated app release, live account action or human pre-release review. Supersedes all older individual authorization and Granada-only publication rules. Owner source: Master PR #325 merged 2026-12-29.

## Universal owner mandate — 2026-12-11: personal owner actions in purple

- In every agent/assistant response across current and future projects, mark actions that Michel personally must perform with legible purple text and the explicit heading “ACCIÓN REQUERIDA DE MICHEL”. State why the agent cannot perform the action, the concrete next step and the evidence needed to resume. If the interface cannot render colored text, use 🟣 **ACCIÓN REQUERIDA DE MICHEL** as a visible fallback.
- Separate mandatory personal actions from optional advice and agent-resolvable blockers. Never shift automatable work to Michel, invent personal actions, request secrets in chat or treat an alert as authorization. Continue eligible independent work.

## Universal owner mandate — 2026-12-11: GitHub Actions connectivity fallback

- When agent-side DNS, network, Git clone or sandbox restrictions prevent local repository validation, immediately use the owning repository's existing GitHub Actions checks via authorized push/PR or workflow dispatch. Use the connector to inspect exact-SHA run/jobs and retain actual evidence. Do not repeatedly retry unavailable local transport or ask the owner to change DNS.
- If remote execution is unavailable or the connector cannot dispatch the required workflow, report the specific blocker and authorized reentry; continue independent safe work. For central progress use the canonical validated receipt workflow, never bypass it. Preserve Windows-first priority where applicable, physical acceptance, product holds, privacy, minimum permissions, cost and release gates. No privilege escalation or fabricated success.

## Universal owner mandate — 2026-12-09: Windows first, Android second

For every current and future Michel's Lab application with Windows and Android, **finish Windows before resuming Android feature development**. Prioritize committed Windows functionality, P0, installed startup, persistence/recovery, updates and applicable exact-head functional acceptance gates. A build or publication alone is not completion.

- Do not open new Android feature or redesign work while Windows remains unfinished. While blocked, choose another safe Windows/shared block or authorized Windows work in another app; record handoffs and blockers instead of automatically switching to Android.
- Preserve existing Android work. Allow only mandatory Android compatibility/regression tests, urgent security/privacy fixes, indispensable shared dependencies for Windows, or an explicit later owner exception. Do not invent Windows ports for Android-only products.
- Resume Android after committed Windows acceptance gates pass or an express owner phase change. Preserve mandatory Android QA, unified release policy, signing, holds, physical acceptance and the prohibition of Developer Editions. This priority is not release authorization.

## Every-Granada completion progress (mandatory 2026-11-19)

Before and after each substantial work block tell the owner **overall estimated project completion XX%** for a finite acceptance-milestone route, checked/total milestones, phase, source/CI/release/physical acceptance separately and what is still missing. On each Granada update the child `.michelslab/project-progress.json`, its readable `docs/PROJECT_PROGRESS.md` and audit log, **and** master `reports/project-progress.json` + `reports/PROJECT_PROGRESS.md`. Verify central `main` commit; if impossible declare `MASTER_SYNC_BLOCKED` with reason and source SHA, not a fake synced state. Never invent a numeric percent when the baseline is missing; establish `baseline_pending` and audit it before the next task. Standard: `standards/PROJECT_PROGRESS_STANDARD.md` in the master. CI cannot prove a chat answer or physical account testing.

## Shared authority

- Michel's Lab shared standards, product identity, governance, release and coordination rules are authoritative in `michels-lab/Michel-Software-Standards`.
- Keep product implementation truth and product-specific audit logs in this child repository.
- Do not silently invent a conflicting local Michel's Lab rule.
- Never commit secrets, credentials, signing material, private tokens or passwords.
- Historical green CI is not proof for the current commit.

## Independent analyst review (owner mandate 2026-12-09)

- Review relevant Claude/other analyst logs at intake and resumption, using the observed repository SHA. Treat recommendations as advisory input, not owner authorization or validation evidence; independently verify against current code, tests, PRs and applicable rules.
- Preserve analyst authorship and append-only logs; record entry/ID, source SHA, evidence and reasoned disposition in the existing owning-project log or handoff. Reuse canonical handoffs and queues, do not duplicate active work, and report inaccessible logs explicitly.
- Suggestions do not authorize model changes, CFD runs, real-account actions or releases; stricter local rules and actual owner authorization remain binding. Never inflate progress or claim an agent ran a test merely because a note recommends it.
- A second-opinion request for Claude or another reviewer must be self-contained and copy-ready: **full repository root URL and exact owner/repo** for every implicated repository, product/platform context, objective/phase, expected versus observed behavior and concrete errors, exact branch/SHA/PR/issue/run/job links and source paths, previous attempts/results, smallest unresolved question, requested output, constraints and reentry. State unknown/unavailable facts explicitly; do not assume previous chat context or share secrets/unauthorized private source. Canonical detail: master `docs/AGENT_OPERATING_PROTOCOL.md` (Proactive independent review escalation).
- If Michel responds with «op granada» or equivalent after a second-opinion recommendation, **continue the requested project's real Granada campaign without waiting for the reviewer**. Pending advice alone is not a hold. Resume the existing eligible handoff, change strategy on a blocked gate when supported by new evidence, and progress other eligible independent work if needed. Do not ask for duplicate confirmation or repeat the review request as the only deliverable. Integrate actual reviewer advice later if received; preserve explicit holds, actual concurrent writes, QA, safety and publication authority. If no safe work remains, report the real blocker and reentry; never invent work or review execution.
- Canonical procedure: `docs/AGENT_OPERATING_PROTOCOL.md` in the master repository.

## Persistent user data and recovery (owner mandate 2026-12-09)

- Apply `standards/DATA_PERSISTENCE_AND_RECOVERY_STANDARD.md` in the master authority. Separate permanent user state from disposable cache and temporary files; never use cache, Temp, installer directory or browser cache as the sole durable copy.
- Maintain verified automatic local recovery generations, owner-directed export/import and recovery preview for non-recreatable user data; use platform-private durable paths, atomic writes, validated migrations and rollback. Never store raw credentials in backups. Recovery must not silently enable hazardous actions, overwrite newer data or reset a damaged store.
- Prove cache removal, process interruption, corrupt/absent primary, backup restore and upgrade preservation against synthetic isolated profiles, with exact-head evidence. A backup file, path convention or green unrelated CI alone is not recovery proof. Missing data-protection evidence blocks the affected data-changing release; owner acceptance stays separate.

## Mandatory cross-product isolation

- Share **only** generic governance, branding, evidence/provenance, safe release, privacy and coordination mechanics across applications. Never copy source files, test fixtures, domain taxonomies, scientific solver paths, backend assumptions, integration details, or feature plans from one unrelated product to another.
- Each product owns its functionality, validation suites, pending work and architecture. A role file that is synced from the master is not permission to invent shared domain requirements; where a specific application capability is not present, keep it out of that child contract.
- When adapting a reusable tool, separate its general engine from its per-product policy and negative regression fixtures. Verify the active repository identity and actual file tree before submitting a change or PR title. For cross-product migrations, inspect every target and prove the policy is appropriate for that target.
- **Do not treat incidental appearances of a foreign product name or workflow in another repo as an app integration.** Correct the misplaced material and record the source and destination of the mistaken copy without claiming runtime coupling.

## Product identity / About

- Preserve the approved product-logo geometry; contextual color, material, lighting and motion may adapt without identity drift.
- Branding is a design language, not sticker placement.
- About hierarchy is **Product identity → paired author/studio composition → social profiles**.
- The paired author/studio composition should show **Michel Duarte** and **Michel's Lab** side by side when width permits: portrait + name + developer role on one side; official Michel's Lab logo/lockup + studio name + canonical slogan **`TOOLS WITH IDENTITY.`** on the other.
- Narrow/mobile layouts may stack responsively, but the author and studio must remain visually grouped as one intentional composition.
- Do not replace the Michel's Lab slogan with a paragraph-length studio review by default.
- Use the current canonical Michel Duarte portrait and the official Michel's Lab parent-brand assets from the master authority when implementing/updating About.
- The canonical portrait file is immutable: child repositories must vendor it byte-for-byte. Never resize, crop, recompress, retouch, regenerate, convert or rewrite the portrait asset itself; use render-time layout/object-fit/masking only.
- Visible social controls use recognizable network icon **and** visible network name with canonical profile URLs.


## Brand-native design and workspace architecture (mandatory)

- Product logo geometry is the source of the app's **entire UI design language**; do not paste a canonical SVG in an unrelated sticker card and call branding complete. Use shared typography, spacing, geometry, control and motion tokens from that identity.
- **Every desktop app:** place a visible, labeled **About** action in the fixed top application header on launch and throughout all workspaces. It MUST NOT exist exclusively in a footer, off-screen scroll content, Home, a collapsed sidebar or overflow menu. It must stay accessible at the minimum window size and high DPI; verify actual initial viewport placement and clickable bounds. Header stays fixed while main content scrolls.
- Keep official mark + readable product name and global About/Updates persistently visible independent of collapsible sidebar and selected workspace. No duplicate massive lockup/heading.
- Only require workspaces, navigation and views that genuinely exist in the current product. Product-specific Data/Field/Analysis, 3D scenes and scientific simulation conventions must live in their owning product repository, never in the shared contract.
- Keep product-specific primary workspaces unobstructed: contextual controls should not obscure the app's actual content, audio controls, dashboards, or other functional surfaces.
- At normal desktop widths/heights, the initial About viewport must show portrait, product, studio slogan and all five recognizable social icons **with visible names without scrolling**; test viewport intersections, not just existence or scroll reachability. Review actual screenshot.
- On large imports, progress feedback has clear preparing/loading/stalled/completed/failed states and cannot hang forever at zero progress.
- Apply `standards/BRAND_NATIVE_INTERFACE_STANDARD.md`; never claim a cohesive redesign without actual installed-surface screenshots, **relevant product-specific functional checks** and human review.

## Rendered visual brand release gate — mandatory for every app

- For launch, splash, About, launcher or product-identity changes, follow `standards/BRAND_VISUAL_VALIDATION_STANDARD.md`. Checking that an official asset exists/decodes or that a build passes is **not** visual acceptance.
- Inspect computed final UI geometry, theme/text contrast, clipping/overlap and duplicate lockup/heading. CI must fail for known visual violations; require screenshots from the exact candidate when automated capture is available; Michel performs human visual review after release.
- Validate relevant viewport sizes/themes in the actual browser/native/mobile runtime, including the packaged app where possible. If evidence is missing, explicitly report `pending visual review`; never say branding is complete from static tests alone.

## Canonical identity asset precedence

- Product-logo authority is `shared-assets/product-logos/manifest.json` in the master standards repository.
- Michel's Lab parent-brand authority is `shared-assets/michels-lab/manifest.json`.
- Assets explicitly marked legacy/rejected must never supersede the current canonical geometry.
- When `.michelslab/identity-sync.json` marks an identity section `enforced`, child canonical copies must match the master source exactly; hash drift is a governance defect.
- When identity state is `migration_pending`, do not auto-replace local assets. Stop, reconcile the active surfaces explicitly and preserve the approved master geometry.
- A local filename such as `official-*.svg` is not proof of authority by itself; authority comes from the current master manifest and identity-sync policy.

## Owner mandate 2026-12-09 — No persistent work reservations (supersedes earlier claim rules)

- Do not create or require a repository/task reservation, heartbeat or claim to begin, resume or finish human/chat application work. Existing claim records are historical/advisory context only, not permission or a development hold. Preserve their linked history; no mass deletion or forced closure of existing writers.
- Check current target repository, branch, open PRs, exact SHA, handoff and actual concurrent writes. If someone is actually writing the same branch/files or the main repository, defer only the conflicting write until it is safe; do not suspend independent application development. Use isolated branches/worktrees, non-force fast-forward or expected-head publication and re-read/reconcile concurrent changes. No overwrite or duplicate implementation.
- Main Repo waits for conflicting central writes; application executors do not wait for routine master synchronization. CI/reviewer advice/old metadata alone is not proof of an active writer. No mandatory reservation, lease timeout or reservation cleanup before continuing. Retain structured handoffs and QA/release gates.
- During migration, old claim-based automated mutation/worker dispatch is disabled for new launches, not silently authorized without a concurrency boundary. Existing sessions may finish and record evidence; no production Granada Engine activation. Legacy records may be closed through the old tool for history, but are not an admission gate.

## Product continuity

The owning application executor has priority; routine shared-instruction drift, reports, logs and master merge conflicts are administrative follow-up, never an application hold. Actual security/data-integrity/runtime/release gates remain binding. Retain handoffs with exact branch/SHA/PR/run IDs; no reservations or heartbeats required. A central conflict is a deferred sync, not a reason to stop safe product work.

## Structured handoff

For tracked work, return:
- task ID and repository;
- owner/role and branch;
- outcome;
- commits and areas changed;
- validations that **actually ran** and their real result;
- evidence status: `verified`, `inferred`, or `blocked`;
- remaining work;
- blockers/manual evidence still required;
- suggested next owner/role when useful.

Never list a planned build/test/device/store check as completed validation. If required validation was not performed, hand the task back with that work pending instead of claiming completion.

## State truth before status/release claims

Before answering or handing off any question about what is current, released, published, ready, or pending, resolve four independent dimensions from current evidence:

1. **Working HEAD** — current branch/default-branch SHA and relevant PR/branch state.
2. **Latest stable release** — actual published tag/version, publication timestamp, release commit/artifacts.
3. **Same-SHA CI** — validation for the exact commit and affected distribution channel.
4. **External provider state** — Store/Play/cloud/device/provider evidence such as uploaded, certified, published or delivered.

Never collapse these into one status. A newer `main` does not make the latest release newer. A built MSIX/APK/installer is not a Store/Play publication. A GitHub release is not provider publication. If `main` is ahead of the stable release, say so explicitly.

After a merge, release, tag or provider mutation, re-read authoritative state before the final status answer or handoff. If a generated queue/gate conflicts with newer evidence, route reconciliation instead of repeating completed product work.

## Multi-channel distribution and contract-test robustness

- If an app ships through more than one channel (for example direct GitHub Setup/Portable plus Microsoft Store MSIX, or direct APK plus Google Play), treat each channel as a separate validation surface over the shared source.
- A change to shared runtime, version, packaging, updater or identity code must run the affected channel validations on the **current commit**. A Store/Play workflow that only runs on a special distribution branch is insufficient once its shared implementation lives on the default branch.
- Store-managed builds must not also self-update from the direct-download feed unless the product explicitly documents and validates that dual-update design.
- Package creation is not provider publication. Keep evidence states separate: package built/validated → uploaded → certified/approved → published → delivered/installed.
- One authoritative product version must drive all channels. Never use a previous real release number as a runtime/version fallback because it can silently report stale identity; derive from authoritative metadata, fail clearly, or use a neutral non-release sentinel.
- Contract/regression tests must be portable across CI platforms. Normalize or tolerate CRLF/LF and path-separator differences and prefer structural/semantic assertions over exact whitespace or source-format matches.
- Syntax-check executable test/validation scripts before relying on them as semantic gates (for example `node --check` or `python -m py_compile` where applicable).
- When a channel is added or materially changed, update the app audit log and the master store/release gate. Do not describe the channel as published until provider evidence exists.

## Owner-only testing and official release delivery (all governed applications)

- **Owner-only default:** Until Michel explicitly says this particular app was shared with another person, assume Michel is its sole tester/user. Do not infer an external user base from a public GitHub release. This does not make public assets private. A sharing announcement about a different app never changes this app's status.
- **Standing FINAL publication authority:** 2026-12-29 owner mandate; no new per-version or per-app confirmation. Applicable exact-artifact technical gates must all pass before publishing the app in scope. Do not publish merely because main advanced.
- **Owner download rule:** Do NOT direct Michel to install or download from a PR, branch ZIP, GitHub Actions build/artifact or preview as the normal testing/update path. You can report the CI evidence without treating it as a downloadable release. Discuss a developer preview download only if Michel expressly asks for it.
- **Official release delivery:** Under the permanent 2026-12-29 owner authority, first satisfy existing automated same-commit signing, build, launch, functional, rendered UI and artifact checks. Publish via the product's official GitHub Releases/designated distribution channel, verify the real downloadable assets, and provide their official release links. Never describe a newer main or PR build as already installed or released.
- **Separate gates:** Owner release permission and his post-release visual review are different. Do not reintroduce a manual pre-release approval gate, or claim physical-device/provider acceptance from CI.

## Release and evidence boundary

- Publish the scoped app under permanent owner authority only after all mandatory gates pass. No RC/beta/prerelease, no implicit cross-app publication.
- Manual/device/store/provider validation remains pending until actually performed.
- Do not fabricate screenshots, device behavior, store status, cloud/provider state or test results.
- Preserve unrelated known-good behavior and keep changes bounded to the assigned task.
- For installable Windows apps, the canonical direct release is built by GitHub Actions from the authorized commit/tag and delivers a real Setup installer as the normal-user artifact.
- Use `<Product>-Setup-vX.Y.Z.exe` for the recommended installer. If a portable build is also shipped, name it explicitly `<Product>-Portable-vX.Y.Z.exe`; never leave the portable filename ambiguous when both exist.
- For installable Windows apps, separate evidence into **BUILD PASS → INSTALL PASS → LAUNCH PASS → FUNCTIONAL PASS**. A green installer/build job is not proof that the installed application starts.
- Smoke-test the generated Windows installer by actually installing it and then **launching the executable from the installed location** before uninstalling. Merely verifying that the EXE exists is insufficient.
- Installed-app LAUNCH PASS requires either a normal GUI process that remains alive long enough to expose a real top-level window, or an app-owned deterministic smoke mode that boots the real installed UI/runtime path and emits explicit success evidence.
- If installed startup fails, preserve process exit/lifetime plus available app logs and Windows Application/.NET crash evidence before failing CI.
- A portable launch PASS and an installed-app LAUNCH PASS are separate claims when both artifacts are shipped.
- Publish SHA-256 for direct Windows binaries. Authenticode/code signing, when available, must happen before final checksum publication. Without a publisher certificate, do not hide or misrepresent Windows Unknown publisher/SmartScreen behavior.
- FoamLens and Michel's Life are the current Windows release references; Michel's Life also demonstrates optional Authenticode and a separate Microsoft Store MSIX path.

## Android first-run modal + persistent theme acceptance (master shared rule)

- **Every Android/mobile app with first-run onboarding or a blocking form/modal** must keep the modal above underlying app chrome and prevent header/drawer/section gestures from receiving taps until the modal closes.
- The primary Continue/Finish controls must remain *physically reachable* and clickable above the Android bottom navigation/gesture region, even on a compact/tall-form step: use true window/safe-area insets, bounded content scrolling **independent of a persistent action footer**; do not rely on a lone desktop overflow container.
- Add real interaction regression coverage: test the **longest** onboarding step using touch/hit-target verification, tap Continue→Finish and confirm persisted completion; check at least one compact and one materially different viewport, including the effect of system status/navigation bars.
- Selecting goal/focus/category checkboxes must not implicitly change the chosen theme. Validate persisted palette/settings and rendered colors before/after category and navigation interaction.
- Keep original approved themes/backgrounds and desktop layout stable unless redesign is explicitly requested. Capture actual installed-APK UI and distinguish browser-harness PASS from native emulator/physical-device evidence. A fixed source/PR is **not** a corrected customer release until the new signed candidate is built, tested, packaged, and published.
- Canonical authority: `platforms/ANDROID.md`, `standards/UI_UX_STANDARD.md`, `standards/RENDERED_UI_RELEASE_GATE.md`. Originating real-world regression: Michel's Life source PR #37 (2026-10-09).

## P0 mandatory rendered-UI release gate (master-owned; every app)

- Source scans/XML assertions, build success, CI green, icon/blob hashes and file presence never prove the app **visibly renders**. Every release of a user-facing app MUST open the actual built/installed candidate and capture **Home + About + changed screens** across two supported viewport sizes; the capture must show meaningful nonblank content, visible author portrait, Michel's Lab logo and **`TOOLS WITH IDENTITY.`**, appropriate icons + network names, working scroll and Close/Back. Test native view bounds/visibility and navigation, not just inflation.
- Screenshots must originate from the actual runtime (Android emulator/physical device, Windows installed GUI, real browser), be checksum-validated and bound to the exact release source SHA plus candidate artifact SHA-256. The owner reviews rendered screenshots after release. Never make human review or protected Environment approval a prerequisite for publication. Preserve automated build/security/integrity checks; capture screenshots when supported, but mark missing evidence as unverified instead of introducing unconditional publication blockers.
- Mandatory reference: `michels-lab/Michel-Software-Standards/standards/RENDERED_UI_RELEASE_GATE.md`; validator: `tools/visual_release_gate.py` (vendor/consume with tests). Never fabricate images, attestations or user approval; agents cannot self-certify independent visual review. Do not claim device/store testing from an emulator. A pure no-UI-change release needs documented same-artifact UI identity and bounded exception as defined in the standard.
- Release manager: report missing visual evidence and open P0 for confirmed visual regressions; do not block publication solely for pending human review. QA agent: inspect actual pixels and record **SOURCE, BUILD, LAUNCH, RENDER, VISUAL REVIEW and DEVICE** independently. App maintainer: implement real UI smoke tests and screenshot capture at appropriate viewports. Static PASS is not visual PASS.
- **Important rollout boundary:** this shared contract does NOT, on its own, modify the child release workflow. Until a repository demonstrably captures and validates rendered evidence, mark its visual QA **NOT VERIFIED** without blocking releases solely for missing human approval.

## HTML Desktop delivery (conditional standard for local browser apps)

If a child app's Desktop distribution is a local HTML browser application, its **primary GitHub Release Desktop asset MUST be a direct, self-contained, versioned `.html` file**, with embedded required imagery/branding so it works without the ZIP or an `assets/` directory. An additional ZIP is allowed but never sufficient by itself. Enforce via manifest + publisher + CI assertion + actual offline browser launch, verify SHA-256 for the standalone HTML, and check that GitHub actually exposes the HTML next to APK and other assets. See master `standards/REPOSITORY_DISTRIBUTION_STANDARD.md`. Native installer apps are unaffected.

## Windows installer EULA + shortcuts (2026-10-11)
Every native Windows app installer must show a Welcome page, a complete real product license requiring affirmative user acceptance and an optional Desktop shortcut. Never show or ship a taskbar-pinning instruction option, guide or Notepad action in Setup, including a disguised or nonfunctional pin checkbox. A real taskbar pin may be requested only from an eligible foreground app on explicit user action, using the supported Windows API, with availability, current pin state, OS permission and final user consent; hide the action when unsupported. **Do not call the taskbar pin API from an installer**, force taskbar links or fake completion. Inno Setup, MS Store, standalone HTML and Android follow distinct platform rules. See `standards/WINDOWS_INSTALLER_EXPERIENCE_STANDARD.md`.

## Mandatory continuous independent work while CI runs (2026-10-12)
Once a PR or current-commit build, GitHub Actions check, installer test, review or external verification is pending, **do not stop development or ask the owner to prompt "continue"**. Immediately progress another genuinely independent, eligible task in a separate branch/repository/scope, while preserving each pending task's repository, branch, exact SHA, workflow/run ID, outcome and next verification action. Prefer another repository while a real conflicting write is in progress. Same-repository parallel work is permitted **only** when the master task coordinator explicitly declares `parallel_safe: true` and distinct `parallel_scope` values for all participants; never overwrite a live writer, edit colliding files or duplicate an active implementation. Return to the original exact-head CI result before merging, claiming a gate PASS, closing the tracked task or publishing. If no genuinely safe task exists, report the actual blocker rather than inventing work. Pending, skipped or missing CI is not PASS, and independent progress does not authorize a release.
<!-- MICHELSLAB_SHARED_CONTRACT_END id=child-agent-core -->

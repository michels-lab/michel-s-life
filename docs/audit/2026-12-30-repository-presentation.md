# Repository presentation — 2026-12-30

Status: proposed, documentation-only; no product release or change to approved application UI. Source inspected: `5dd4f2bfcd3e383a8a15d8db4f78124819e3625d`; previous README blob `27a699d33ad8d8acb19959f06d5dca192777b2b0` (36,255 bytes). Master premium proposal: [GitHub Repository Presentation Standard](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/GITHUB_REPOSITORY_PRESENTATION_STANDARD.md). FoamLens pilot remains under review, so this is an isolated proposal, not a merged rollout.

## Findings and decisions

- Old README led with historical owner decisions and contradictory current releases. Preserve all text in [historical archive](../README_HISTORY_2026-12-30.md), rebasing 23 relative Markdown links; all 15 unique original local link targets exist on inspected source. Preserve existing canonical audit, release, privacy and agent contracts. Product progress remains 8/15 (53%); no milestones closed.
- Windows 3.0.247 final published 2026-12-17; Android Direct 0.2.24 remains on the older paired tag. The distribution latest endpoint intentionally points to Android's paired tag; do not direct Windows visitors to that endpoint. Verified real released asset names, digests and final status via GitHub release collection.
- No active Life claim in inspected master task claims. Existing PRs #298/#297/#296/#244/#166 reserved; no application files modified. Current main had a successful tracked-tree audit only; prior release CI does not attest this prospective README change.
- Reviewed current handoff/audit header and product-reviews directory (only general template discovered; no applicable independent proposal). Previous external prototype rejection respected; no product UI redesign.
- Public metadata observed: desktop-only description; GitHub Pages homepage; zero topics. Proposed description: "RPG-inspired personal progress and productivity application for Windows and Android." Proposed homepage: canonical distribution Releases page if owner prefers it over the current website. Proposed topics: productivity, personal-management, gamification, pomodoro, windows, android. Settings unchanged; no permissions/visibility changes.

## Media provenance

- README header uses existing `branding/michels_life_app_icon.svg`; exact Git blob `0837d1062d59795bd22eacd290e09b32320ccccd` matches master official app icon byte-for-byte.
- [Native QA run 49862872976](https://github.com/michels-lab/michel-s-life/actions/runs/49862872976), visual artifact 17031400493, source commit `7bb9611c39abbd6125c93ade8335d6f78ad3e62c`. Manifest reports PASS; Setup SHA-256 `a73178229587fa07358d88251e9e1822871db2c552663a353c2500e94b886636` and native executable `2b1a9efc2422e762971f51d40623342610fa9b2520e0b281ebd34db3acc023d1` match final release asset digests.
- [Dashboard](../assets/presentation/windows-dashboard-v3.0.247.png): original unmodified compact WebView2 capture (1184 × 761), SHA-256 `f37fcaeb6ae590a24bb33676b21d3c0ac070714f2328686698da048199daeba7`. Explicit synthetic scene regression; no real private profile or user account displayed. [Focus](../assets/presentation/windows-focus-v3.0.247.png): original unmodified composited native capture (360 × 218), SHA-256 `50bfff202f7f53e71799bbfff2f4c256639b3f1661acaa00cbe671074930706c`. Both match artifact manifest and were inspected visually, not owner acceptance. No audio copied.
- [Social preview](../assets/presentation/github-social-preview.png): editorial brand graphic 1280 × 640, existing official master mark `17fa9a374ca11592d98e35f2d61ecdce2290569d`, rendered with original geometry and product colors. SHA-256 `cc13c96d9b86bfad95c101f6d7fa1895da71f110153dfa6adf147c986f8541db`. Not an app screenshot. Prepared, not uploaded to repository Settings.

## Scope and handoff

README, historical copy, media and this audit only. No product code, builds, data, assets of installed app, app theme, release feeds, Git settings, existing PRs or project progress changed. Validate exact candidate static paths and hosted checks; rendering on GitHub and approval/merge pending. Master adoption status remains pending review; update only after reviewed integration. No product publication or owner acceptance claimed.

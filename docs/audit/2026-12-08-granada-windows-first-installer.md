# Windows-first candidate installer — 2026-12-08

Owner decision: Windows first, Android paused. Candidate #248 already carries Focus, Settings and account-boundary changes. Previous Windows native visual PR #62 did not expose the expected WebView2 CDP endpoint (six WebView2 children, zero matching CDP flags); no visual pass claimed. Keep that PR/history intact.

This change adds an isolated same-repository PR caller for #248's branch, sets publish=false, checks out the exact PR head SHA, verifies it before packaging, records it with installer/portable launch evidence, and rejects PR publication. Existing paired-release callers retain their default source checkout. The old release and Android feeds are not modified. No version bump. Existing portable and installed Setup launch/minimize/relaunch checks remain mandatory.

Evidence: exact previous candidate b57c95c8b2ba3c41a1721518fdb9719b26d29aeb started CI; this new source needs fresh CI. No Windows runner execution claimed at commit creation. Still pending: real native UI visual capture (#62), independent release discovery/updater routing, owner desktop acceptance, signed/verified new publication.

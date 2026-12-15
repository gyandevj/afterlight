---
description: Execute one Phase 2 stage end to end (for example /stage 3C), then stop at the checkpoint
---
Execute Stage $ARGUMENTS of PHASE2_PROMPT.md (Section 5), using the matching style specs in PHASE2_BIBLE.md.

Process:
1. Read only the PROMPT text for this stage and the BIBLE sections for this stage's styles or surfaces (plus Part I B1-B8 once).
2. Plan in at most 20 lines. Do not ask questions unless truly blocked.
3. Implement. Use `scene-worker` subagents only when the work is independent and nobody builds concurrently. Use `test-runner` and `render-runner` for noisy commands.
4. Run the Visual QA Loop on each style you touched, using the `qa-director` subagent (see /qa). Fix, re-render, re-score. Obey the token discipline in AGENTS.md.
5. Run the automated tests from PHASE2_PROMPT Section 3.5 that apply to this stage, and add the missing ones.
6. Do what /checkpoint does: report, ledger, changelog, STATE.md, commit, push.
7. STOP and wait for the user to say "continue".
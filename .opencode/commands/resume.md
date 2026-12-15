---
description: Resume Phase 2 work in a fresh session (verify state, then continue or wait)
---
You are resuming an in-progress project. The repo is the memory.

1. Read docs/phase2/STATE.md and AGENTS.md. Skim the newest file in docs/phase2/checkpoints/.
2. Run `git status` and `git log --oneline -10` on branch phase2. Report any uncommitted or unexpected changes. Do not discard anything.
3. Use the test-runner subagent to build Release and run all tests. Report the real numbers.
4. Prove you can see images: read one existing contact sheet under docs/phase2/qa/ (downscale it first with scripts/phase2/downscale.ps1 if it is large) and describe it in two sentences. If you cannot see images, say so and stop.
5. Report in at most 15 lines: current stage, status, last commit, test counts, anything odd.
6. If STATE.md says status: AWAITING_USER_CONTINUE, STOP here and wait for the user. If it says IN_PROGRESS, continue from "Next action" without asking.
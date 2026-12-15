---
description: Close a stage - checkpoint report, ledger, changelog, STATE.md, commit, push, stop
---
Close Stage $ARGUMENTS.

1. Use test-runner: full Release build and all tests. Record the real counts.
2. Write docs/phase2/checkpoints/checkpoint-$ARGUMENTS.md using the template in PHASE2_PROMPT.md Appendix C (evidence paths, rubric scores with frame citations, perception-test notes, ledger changes, honest known issues, deviations, next stage, max 3 questions with defaults).
3. Update docs/phase2/PROBLEM_LEDGER.md (mark verified only with evidence), docs/CHANGELOG.md, and THIRD_PARTY_NOTICES.md if assets were added.
4. Update docs/phase2/STATE.md: status AWAITING_USER_CONTINUE, last_commit, completed_stages, exact next action.
5. Commit with a conventional commit message and push to origin/phase2. If the push fails, stop and tell the user.
6. Reply with a summary of at most 15 lines and STOP.
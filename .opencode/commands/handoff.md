---
description: Save everything so a fresh session (or another model) can continue seamlessly
---
I am near my usage limit or switching tools. Do this now, briefly:

1. Finish the current atomic edit. Do not start anything new.
2. If the build is green, commit normally. If not, commit as `wip: <what is half done>` so nothing is lost.
3. Update docs/phase2/STATE.md: status (IN_PROGRESS or AWAITING_USER_CONTINUE), current stage, last commit, what is done in this stage, the exact next action (file names and function names), open bugs, decisions, and any command that must be re-run.
4. Push to origin/phase2.
5. Reply with only the new "Next action" section of STATE.md, then stop.
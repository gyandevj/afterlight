---
description: Run the Visual QA Loop for one style (for example /qa constellation)
---
Run the Visual QA Loop (PHASE2_PROMPT Section 3.2) for style: $ARGUMENTS.

1. Delegate to `render-runner`: render the K1-K12 contact sheet (1920x1080 and 1366x768) and the 30 s K4-K6 clip into docs/phase2/qa/<style>/after/. While iterating you may render only K3, K5, K7, K9 at 1366x768 and view downscaled copies.
2. Delegate to `qa-director`: critique against PHASE2_BIBLE.md (that style's spec + Part I) and references/. It writes docs/phase2/qa/<style>/critique-N.md.
3. Apply the top fixes yourself. Re-render only the affected frames. Repeat until avg >= 9.0 and min >= 8.5, at most 3 iterations unless it is still failing.
4. Keep before/ and after/ contact sheets. Report final scores and the single biggest remaining weakness in 5 lines.
# AGENTS.md - Afterlight (loaded every session; keep it short)

## Project
Afterlight is a Windows desktop lyric + ambient-light app: .NET, WPF Studio (src/Afterlight.Studio), Direct2D/DirectWrite/DXGI/DirectComposition renderer (src/Afterlight.Rendering), WASAPI loopback audio, tests under tests/. Repo: github.com/gyandevj/afterlight. Work branch: `phase2`. Never touch `main` until the user approves a release.

## Where the plan lives (read only what the current task needs)
- docs/phase2/STATE.md       living resume file: current stage, last commit, exact next action. READ FIRST. UPDATE LAST.
- PHASE2_PROMPT.md           process, quality gates, stages (Sections 0, 3, 4, 5 matter most)
- PHASE2_BIBLE.md            art direction (Part I), the 13 style specs (Part II), Studio UI system (Part III)
- docs/phase2/PROBLEM_LEDGER.md, DECISIONS.md, checkpoints/*.md, qa/<style>/*

## Hard rules
1. Stage-gated. After a CHECKPOINT: write the report, commit, push, update STATE.md, then STOP and wait for the user to say "continue". Never start the next stage on your own.
2. Never say something works unless you ran it and looked at the output. "It compiles" is not "it looks right".
3. No stubs: no placeholder visuals, TODO screens, fake data, disabled controls, or silently skipped features. If you cannot finish something, say so with evidence.
4. Bugs: reproduce first, capture evidence, find the real root cause, fix it, add a regression test.
5. Visual QA Loop for every style you touch (PHASE2_PROMPT Section 3.2): render, LOOK at the PNGs next to references/, run the five perception tests, write >= 5 harsh specific criticisms, score the 10-point rubric honestly with frame citations (gate: avg >= 9.0, min >= 8.5), fix, repeat.
6. FROZEN shared contracts (no edits without a Change Request in the checkpoint report): Contracts.cs, SceneFrameState, Motion/MotionMath, CameraRig, WordImportanceScorer, OklchColorEngine, PostChainRenderer, LookProfile, IconDictionary core, QualityGovernor.
7. Engineering law: deterministic seeds (no unseeded Random), no per-frame allocations in render paths, no linear motion (use the Motion module), glow is additive + tone-mapped + dithered, re-layout text instead of scaling a bitmap by more than 8 percent.
8. Originality: no trademarks, logos, Apple emoji images, or GamePigeon names/art. Open licenses only (OFL/MIT/Apache); log every bundled asset in THIRD_PARTY_NOTICES.md. Never bundle copyrighted lyrics.
9. Git: conventional commits on `phase2`; push at every checkpoint; never force-push; never commit bin/obj/dist/zips/secrets; never put tokens in remote URLs. If push auth fails, stop and tell the user.
10. Questions only in the checkpoint report (max 3, each with a recommended default). Do not ask permission for routine work. Do not stop early: finish the task end to end.

## Environment (Windows)
- Shell is PowerShell. dotnet: `& "$env:USERPROFILE\.dotnet\dotnet.exe"` (or `dotnet` if it is on PATH).
- Build: `dotnet build Afterlight.sln -c Release`
- Test:  `dotnet test Afterlight.sln -c Release --no-build`   (subset: `--filter "FullyQualifiedName~Stage3C"`)
- Rendering CLI (confirm exact args with `--help`; do not guess): `--render-frame`, `--render-video`, `--contact-sheet`, `--lab`, `--out`, `--look`.
- Canonical QA timestamps: K1 4s, K2 14s, K3 26s, K4 38s, K5 45.2s (drop), K6 52s, K7 66s, K8 80s, K9 95s, K10 101.2s (drop 2), K11 110s, K12 130s.

## Quota and token discipline (limits are real)
- Do not re-read files you already know. Use grep or ranged reads on big files.
- Push noisy work into subagents so only summaries come back: `render-runner` (renders), `test-runner` (build + tests), `qa-director` (critique), `scene-worker` (one style's implementation).
- While iterating, render only the relevant key frames (usually K3, K5, K7, K9) at 1366x768 and view downscaled copies: `powershell -File scripts/phase2/downscale.ps1 -In a.png -Out a_small.png -Width 1280`. Run the full K1-K12 at both resolutions only for a style's final QA pass.
- QA loop: stop as soon as the gate passes; cap at 3 iterations unless it is still failing.
- Keep chat replies short. Put detail in files (critique, checkpoint, STATE.md).
- If context passes about 60 percent, update STATE.md and run /compact.

## Images
To check a render, read the PNG file. If you cannot actually see images with the current model, say so immediately and stop; the user will attach images by hand. Never invent a description of an image you did not see.

## Parallel work
Never run two builds in the same working tree (obj/bin locks). Parallel agents each need their own git worktree and branch. Workers edit only their own style folders and tests. They do NOT edit STATE.md, CHANGELOG.md, PROBLEM_LEDGER.md or THIRD_PARTY_NOTICES.md; they write docs/phase2/workers/<branch>.md and docs/phase2/notices/<branch>.md instead, and the lead merges those.

## Ending a session or hitting a limit
Run /handoff (or do it by hand): finish the atomic edit, make the build green or commit as `wip:` with a note, update docs/phase2/STATE.md with the exact next action, commit, push.
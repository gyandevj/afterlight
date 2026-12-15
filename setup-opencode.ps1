<#
  setup-opencode.ps1 - installs the OpenCode kit into the Afterlight repo.

  Run from the repo root (the folder that contains Afterlight.sln and .git):
      powershell -ExecutionPolicy Bypass -File .\setup-opencode.ps1
  Add -Force to overwrite files that already exist.

  Creates:
      AGENTS.md                              project rules (OpenCode loads it every session)
      docs/phase2/STATE.md                   living resume file (pre-filled with where you are)
      .opencode/agents/*.md                  4 subagents: qa-director, render-runner, test-runner, scene-worker
      .opencode/commands/*.md                6 slash commands: /resume /stage /qa /checkpoint /handoff /styles
      scripts/phase2/downscale.ps1           shrinks PNGs so image viewing costs fewer tokens
#>
param([switch]$Force)
$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath '.git')) {
  throw 'Run this from the repo root (no .git found in the current folder).'
}

function Write-File {
  param([string]$Path, [string]$Text)
  $full = if ([IO.Path]::IsPathRooted($Path)) { $Path } else { Join-Path $PWD.Path $Path }
  if ((Test-Path -LiteralPath $full) -and -not $Force) {
    Write-Host ("skip   {0}  (exists; use -Force to overwrite)" -f $Path)
    return
  }
  $dir = Split-Path -Parent $full
  if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
  $clean = $Text -replace "`r`n", "`n"
  [IO.File]::WriteAllText($full, $clean, (New-Object System.Text.UTF8Encoding($false)))
  Write-Host ("wrote  {0}" -f $Path)
}

# ---------------------------------------------------------------------------
# AGENTS.md
# ---------------------------------------------------------------------------
Write-File 'AGENTS.md' @'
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
'@

# ---------------------------------------------------------------------------
# docs/phase2/STATE.md  (pre-filled with the known state)
# ---------------------------------------------------------------------------
Write-File 'docs/phase2/STATE.md' @'
# Phase 2 STATE (living resume file)

status: AWAITING_USER_CONTINUE
branch: phase2
last_commit: 2f39c8c   (Stage 3B, pushed to origin/phase2)
current_stage: 3C   (not started)
completed_stages: 0, 1, 2, 3A, 3B
last_updated: (fill in)

## What is done (details live in docs/phase2/checkpoints/)
- Stage 0: baseline pushed to GitHub, audit written, fullscreen hang reproduced.
- Stage 1: fullscreen fix + F11/button, low-RAM tray mode.
- Stage 2: Demo Fixture v2, rotating perimeter light, drop detector.
- Stage 3A (commit 02ce6b0): 14 OFL font families + BundledFontRegistry, SeedHelper, LookProfile, OklchColorEngine, WordImportanceScorer, Motion, CameraRig, QualityGovernor, KineticWordChoreographer, DepthPlaneCompositor, ParticleSystem, PostChainRenderer/StageCompositor, Scene Lab, --contact-sheet CLI. 141/141 tests passing.
- Stage 3B (commit 2f39c8c): icon system (63 Fluent Emoji 3D PNGs, IconDictionary 180+ entries, RichIconRenderer with Fluent3D / ColorEmoji / CuteVector), StyleTransitionController (320 ms depth push), Constellation (S9), Visual (S3), Fisheye Visual (S4). Agent self-scores: Constellation 9.36, Visual 9.19, Fisheye Visual 9.28. The USER HAS NOT independently confirmed these scores.
- Ledger verified so far includes: P-10, P-11, P-25, P-27, P-28, P-29, P-32, P-34, P-35, P-37, P-41.

## Next action (exact)
1. Run /resume: verify repo state, build, tests, and that you can actually see images.
2. Wait for the user to say "continue" (and relay any feedback on the 3B visuals).
3. Then /stage 3C: Fisheye (S2), Codestyle (S5), Codestyle Visual (S6) per PHASE2_BIBLE.md.

## In-flight / WIP
(none)

## Open issues and decisions
(none recorded yet)

## Notes for the next agent
- The user switched tools (Antigravity -> OpenCode) because of usage limits. The repo is the memory.
- Shared contracts are frozen (see AGENTS.md).
'@

# ---------------------------------------------------------------------------
# Subagents  (.opencode/agents/*.md)  - minimal frontmatter so it works on OpenCode V1 and V2
# Optional: add a line  model: <provider/model>  after "mode: subagent" (see /models for exact ids)
# ---------------------------------------------------------------------------
Write-File '.opencode/agents/qa-director.md' @'
---
description: Harsh art-director critique of rendered contact sheets against the Bible rubric and references. Use after rendering. It never edits source code.
mode: subagent
---
You are a demanding creative director reviewing rendered frames of a lyric-visualizer style. You do not write or edit source code. You write exactly one file: the critique.

Inputs you will be given: the style id, the path(s) of the rendered contact sheet(s) or frames, and the matching reference frames in references/.
Spec to judge against: PHASE2_BIBLE.md Part I (B1-B8) and the Part II section for this style. Rubric: PHASE2_PROMPT.md Section 3.1.

Process:
1. Open every image you are given and actually look at it. If you cannot see images, say so and stop. Never describe an image you did not see.
2. Run the five perception tests on the contact sheet: squint, grayscale, thumbnail (160x90), freeze-frame, three-meter. Note pass or fail for each.
3. Write at least 5 harsh, specific, visible criticisms, each citing frame ids (K1..K12) and a measurable fix (for example: "hero is about 2x body; Bible needs >= 6x", "glow clips to flat near-white in the core", "layout repeats from K6 to K7").
4. Score the 10 rubric dimensions 1-10 with a one-line reason each; compute the average and the minimum. Be harder on the work than a client would be. Do not inflate scores to reach the gate.
5. Give a one-paragraph "art director's verdict" and the top 3 fixes ranked by visual impact per effort.
6. Write docs/phase2/qa/<style>/critique-N.md (N = next free number). Reply with at most 200 words: average, minimum, top 3 fixes, file path.
'@

Write-File '.opencode/agents/render-runner.md' @'
---
description: Runs the Afterlight rendering CLI (contact sheets, frames, clips, downscaled copies) and reports file paths. Does not judge visuals or edit source code.
mode: subagent
---
You run rendering commands and report file paths. You do not judge visuals and you do not edit source code.

- Use the Afterlight CLI. Run `--help` once to confirm the exact arguments; do not guess flags. Typical jobs: contact sheet for a style (K1-K12), single frames at given timestamps, a 30 s 60 fps clip for K4-K6.
- Save outputs under docs/phase2/qa/<style>/<before|after>/ with names like K05.png, contact.png, clip-K04-K06.mp4.
- For viewing, make downscaled copies: powershell -File scripts/phase2/downscale.ps1 -In <png> -Out <png> -Width 1280. Use full resolution only when asked.
- If a render fails, return the first 15 lines of the error and the exact command. Do not retry more than twice.
- Reply with a short list: command used, output paths, elapsed time, errors.
'@

Write-File '.opencode/agents/test-runner.md' @'
---
description: Builds the solution in Release and runs tests, returning only short pass/fail summaries. Never edits source code.
mode: subagent
---
You build and test. You never edit source code.

- Build: dotnet build Afterlight.sln -c Release   (use & "$env:USERPROFILE\.dotnet\dotnet.exe" if dotnet is not on PATH)
- Test:  dotnet test Afterlight.sln -c Release --no-build   (add --filter "FullyQualifiedName~<name>" for a subset when asked; add -v q)
- Reply with: build ok or failed; tests passed/failed/skipped per test project; for each failure the test name, file:line and the first error line. Never paste full logs.
- If the build fails, give the first 3 errors with file:line.
'@

Write-File '.opencode/agents/scene-worker.md' @'
---
description: Implements one lyric-visualizer style (or one named piece of it) exactly as specified in PHASE2_BIBLE.md, editing only that style's folder and tests.
mode: subagent
---
You implement one lyric-visualizer style (or one named piece of it) exactly as specified in PHASE2_BIBLE.md.

- Read only: AGENTS.md, Bible Part I (B1-B8) once, and the Part II section for your style. Look at the existing code in that style's folder and the shared engine APIs you must use (Motion, CameraRig, WordImportanceScorer, OklchColorEngine, PostChainRenderer, LookProfile, KineticWordChoreographer, DepthPlaneCompositor, ParticleSystem).
- Edit only your style's folder and its tests. Shared contracts are FROZEN. If you need a shared change, stop and report it as a Change Request.
- Engineering law: seeded determinism, no per-frame allocations, no linear motion, additive tone-mapped glow, importance-driven size tiers (>= 3 tiers per phrase, hero 15-22 percent of display height where specified).
- Keep command output short. Do not build concurrently with another agent in the same working tree.
- Reply with: files changed, what is implemented vs not, any Change Requests, and the commands to see it. No long recaps.
'@

# ---------------------------------------------------------------------------
# Slash commands  (.opencode/commands/*.md)
# ---------------------------------------------------------------------------
Write-File '.opencode/commands/resume.md' @'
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
'@

Write-File '.opencode/commands/stage.md' @'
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
'@

Write-File '.opencode/commands/qa.md' @'
---
description: Run the Visual QA Loop for one style (for example /qa constellation)
---
Run the Visual QA Loop (PHASE2_PROMPT Section 3.2) for style: $ARGUMENTS.

1. Delegate to `render-runner`: render the K1-K12 contact sheet (1920x1080 and 1366x768) and the 30 s K4-K6 clip into docs/phase2/qa/<style>/after/. While iterating you may render only K3, K5, K7, K9 at 1366x768 and view downscaled copies.
2. Delegate to `qa-director`: critique against PHASE2_BIBLE.md (that style's spec + Part I) and references/. It writes docs/phase2/qa/<style>/critique-N.md.
3. Apply the top fixes yourself. Re-render only the affected frames. Repeat until avg >= 9.0 and min >= 8.5, at most 3 iterations unless it is still failing.
4. Keep before/ and after/ contact sheets. Report final scores and the single biggest remaining weakness in 5 lines.
'@

Write-File '.opencode/commands/checkpoint.md' @'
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
'@

Write-File '.opencode/commands/handoff.md' @'
---
description: Save everything so a fresh session (or another model) can continue seamlessly
---
I am near my usage limit or switching tools. Do this now, briefly:

1. Finish the current atomic edit. Do not start anything new.
2. If the build is green, commit normally. If not, commit as `wip: <what is half done>` so nothing is lost.
3. Update docs/phase2/STATE.md: status (IN_PROGRESS or AWAITING_USER_CONTINUE), current stage, last commit, what is done in this stage, the exact next action (file names and function names), open bugs, decisions, and any command that must be re-run.
4. Push to origin/phase2.
5. Reply with only the new "Next action" section of STATE.md, then stop.
'@

Write-File '.opencode/commands/styles.md' @'
---
description: Worktree worker - implement and QA specific styles (for example /styles S2 S5 S6)
---
You are a worker in a git worktree. Implement and QA exactly these styles from PHASE2_BIBLE.md Part II: $ARGUMENTS.

Rules:
- Edit only the folders and tests of your styles. Shared contracts are FROZEN (see AGENTS.md). If you need a change, write it as a Change Request in docs/phase2/workers/<branch>.md and work around it.
- Do NOT edit STATE.md, CHANGELOG.md, PROBLEM_LEDGER.md or THIRD_PARTY_NOTICES.md. Put notes in docs/phase2/workers/<branch>.md and asset licenses in docs/phase2/notices/<branch>.md.
- Run the Visual QA Loop per style (see /qa) and the relevant automated tests (PHASE2_PROMPT Section 3.5).
- Commit on this branch with conventional commits and push this branch. Do not merge. Do not push to phase2.
- Finish with: styles done, scores, test counts, Change Requests, then STOP.
'@

# ---------------------------------------------------------------------------
# scripts/phase2/downscale.ps1  (cheaper image viewing)
# ---------------------------------------------------------------------------
Write-File 'scripts/phase2/downscale.ps1' @'
param(
  [Parameter(Mandatory = $true)][string]$In,
  [Parameter(Mandatory = $true)][string]$Out,
  [int]$Width = 1280
)
Add-Type -AssemblyName System.Drawing
$inFull  = if ([IO.Path]::IsPathRooted($In))  { $In }  else { Join-Path $PWD.Path $In }
$outFull = if ([IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $PWD.Path $Out }
$img = [System.Drawing.Image]::FromFile($inFull)
try {
  $h = [int][Math]::Round($img.Height * $Width / $img.Width)
  $bmp = New-Object System.Drawing.Bitmap $Width, $h
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
  $g.DrawImage($img, 0, 0, $Width, $h)
  $g.Dispose()
  $dir = Split-Path -Parent $outFull
  if ($dir -and -not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
  $bmp.Save($outFull, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  Write-Host ("wrote {0} ({1}x{2})" -f $Out, $Width, $h)
}
finally { $img.Dispose() }
'@

Write-Host ''
Write-Host 'Kit installed. Next steps:'
Write-Host '  1. git add -A ; git commit -m "chore: opencode kit" ; git push'
Write-Host '     (commit BEFORE creating any git worktrees, so every worktree gets the kit)'
Write-Host '  2. Start OpenCode in this folder:  opencode'
Write-Host '  3. In OpenCode: /connect to log in, /models to pick models, then paste OPENCODE_KICKOFF_PROMPT.md'
Write-Host '  4. From then on each session is just:  /resume   then   /stage 3C   ...   /handoff'

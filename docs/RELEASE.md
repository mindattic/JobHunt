---
layer: release
status: living
---
# JobHunt — Release charter

> The one finish line this repo is working toward. Every open ticket in this repo sits under one of the epics
> below, and every epic is part of the milestone. Work that does not fit is out of scope until this milestone is
> reached (owner, 2026-11-27, MAT-T319).

## 1. What this is
A Windows desktop app (WPF + WebView2) that holds an applicant's profile once, hunts LinkedIn at a human pace in
the applicant's own signed-in browser, and ranks every job with an inspectable 0–100 fit score.

## 2. The milestone: JobHunt 1.0, hunt and rank {#milestone}
- **Milestone:** MS-63, "Hunt and rank: a trustworthy LinkedIn hunt with fit-scored Best Fits"
- **Published means:** internal tool on `R:\MindAttic\Apps\JobHunt\{Debug,Release}` via `run.ps1`.
- **The natural stopping point:** PLAN.md milestones 0–3 (foundation, applicants and requirements, profile,
  search engine) are complete and proven against live LinkedIn, the scrape and the salary arithmetic are guarded
  by tests, and the app logs to MindAttic.Log like the rest of the portfolio. That is a whole, useful tool: it
  finds and ranks jobs. LLM reading, documents and applying are the next charter, not this one.

## 3. Done when (acceptance checks)
1. build — `JobHunt.slnx` builds clean on main.
2. exists — `R:\MindAttic\Apps\JobHunt\Release\JobHunt.App.exe`, and `C:\Apps\JobHunt` does not exist.
3. signoff — the owner runs one live, signed-in LinkedIn hunt and Best Fits fills with scored jobs.

## 4. Epics, in priority order
| Priority | Epic (ticket) | What it delivers | Features |
|---|---|---|---|
| 900 | JH-T45 Proven hunt | The live scrape and the score are guarded by tests | JH-T47 LinkedIn search proven (990), JH-T48 Salary maths proven (980) |
| 800 | JH-T46 Runs like every MindAttic app | Logs in MindAttic.Log, one deploy on R:, README true | JH-T49 MindAttic.Log logging (890), JH-T51 Installed like every app (880), JH-T50 Docs describe the app (870) |

## 5. Out of scope (not before this milestone)
- PLAN.md milestones 4–7 and the paste-a-résumé prefill: planned, not dropped. They are the next two milestones
  in [SPEC.md](SPEC.md) §7 (JobHunt 2.0 "understand and tailor", JobHunt 3.0 "apply and track"), approved and
  queued after this one.
- Permanent rejections (more boards beyond LinkedIn and the Indeed pilot, generic sweeps) are on the
  **Never in the product** list in SPEC.md.

## 6. Current verified state
- Foundation, applicants/requirements UI and search engine proven by unit tests, page-script checks and an
  end-to-end hunt against a LinkedIn stand-in (docs/PLAN.md milestones 0–3).
- Shared run menu; Debug and Release exes on R: (b96691c, MAT-T309).
- Preferences and LLM keys live in MindAttic Vault (24f105e, JH-T22).
- Challenge/sign-in detection hardened (fb43a3a JH-T41, 3f758ea JH-T38).

## 7. Decision record
- 2026-11-27 — charter drafted from README/PLAN.md/code/tickets; Legion vote: Approve, unanimous among voters that answered (plurality quorum reached), no dissent (7 of 9 voters answered; deepseek had no key).
- Triage: 16 open (job ticket JH-T44 excluded) → done 1 (JH-T42), duplicate 1 (JH-T8), wont-do 6, container closed 1 (JH-T15), kept 7, new 0.
- 2026-11-30 — MAT-T360 consolidation: 14 open → done 0, superseded 0, wont-do 0, kept 14 (JH-T14 and JH-T50 now
  target docs/overview.md, since README.md is a generated pointer; `C:\Apps\JobHunt` still exists, so JH-T43
  stays); spec: built 9, active 14, next milestones 14 stories (JobHunt 2.0, JobHunt 3.0).
- 2026-11-30 — MAT-T462 source-to-sea pass (MAT-T469): epics and features renamed to outcomes and capabilities; see SPEC.md section 8.

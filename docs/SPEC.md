---
layer: spec
status: living
---
# JobHunt — Product specification

> The complete product, written down before it is built (owner, 2026-11-30, MAT-T360). Every epic, feature and
> story the finished product will have is listed here, built or not. The ticket tree mirrors this file one to one:
> every ID below is a ticket. Nothing gets built unless it is here, and anything taken out of here is closed wont-do
> in the tree. `docs/RELEASE.md` says which part of this the current milestone delivers.

## 1. Product definition
**Place in the ecosystem:** a product (Apps) in the MindAttic ecosystem. It owns no platform concern: browser automation through Auto.WebNav, LLM reading through MindAttic.Legion, documents through MindAttic.Export, the daily hunt through MindAttic.Scheduler.

JobHunt is a Windows desktop app (WPF + WebView2) for one household's job search. An applicant fills in their profile
once; JobHunt hunts LinkedIn at a human pace in the applicant's own signed-in browser, ranks every job with an
inspectable 0–100 fit score, reads each job with an LLM, writes a tailored résumé and cover letter that only use the
applicant's real facts, applies through Easy Apply with a dry run and a daily cap, and tracks every application. The
finished product is JobHunt 3.0, PLAN.md milestones 0–7 complete.

## 2. Scope boundary
### 2.1 In the product
- Applicants, profiles, requirements, per-applicant board sign-in, import/export and backup.
- The hunt (LinkedIn primary, Indeed pilot), Best Fits and the fit score.
- Job understanding, résumé prefill and tailored documents.
- Apply (N) through Easy Apply, tracking, scheduled hunts and CSV export.
- Vault-backed settings and BYOK LLM keys; deploy on `<Release folder>\JobHunt`.

### 2.2 Never in the product
- **A scraper farm or challenge bypass**: one applicant's own browser, human-paced, stopping at any CAPTCHA,
  checkpoint or sign-out (JH-LAW-1).
- **Invented facts** in any document (JH-LAW-3, RESUME_GUIDE).
- **Auto-submit by default**: dry run stays on and stops before Submit until the applicant turns it off.
- **A project reference on Automata** (JH-LAW-6).
- **More job boards** beyond LinkedIn and the Indeed pilot: each board is a lot of fragile scraping for little gain.
- **Generic sweeps** (full test runs, /simplify cleanups, exhaustive bughunts) as product work.

## 3. Users and roles
- **Applicant**: one person in the household with their own profile and board sign-in.
- **The owner**: runs JobHunt for the household and signs off each milestone.

## 4. Requirements
Status is **built** (closed ticket, with evidence) or **MS-n**: the milestone in §7 that delivers it. Every unbuilt
story is approved and prioritised in build order; the planner splits a story into tasks when the queue reaches it.

### E1. Applicants and profile — JH-T54 — built
#### F1.1 Applicant profiles — JH-T55 — built
- **S1.1.1 Several applicants** — JH-T56 — built. Each applicant has their own profile and LinkedIn sign-in
  (PLAN.md 1b).
- **S1.1.2 Profile once** — JH-T57 — built. Every section and screening answer once; JSON import and export.
- **S1.1.3 Backup and restore** — JH-T58 — built.
#### F1.2 Job requirements — JH-T59 — built
- **S1.2.1 Requirements with preview** — JH-T60 — built. Terms, filters and weights with a live preview of the
  searches.

### E2. Hunt and rank — JH-T61 — built
#### F2.1 Hunt runner — JH-T62 — built
- **S2.1.1 Hunt while I work** — JH-T63 — built (HuntRunner, verify-hunt.mjs).
- **S2.1.2 Stop at any challenge** — JH-T64 — built (fb43a3a JH-T41, 3f758ea JH-T38).
- **S2.1.3 Indeed pilot** — JH-T65 — built (JH-T27..T29, JH-T39).
#### F2.2 Fit score — JH-T66 — built
- **S2.2.1 Inspectable fit score** — JH-T67 — built. Given a job, then Best Fits shows which filter or weight
  placed it.

### E3. Platform — JH-T68 — built
#### F3.1 Settings and deploy — JH-T69 — built
- **S3.1.1 Settings in the Vault** — JH-T70 — built (24f105e JH-T22, run menu b96691c).

### E4. Proven hunt — JH-T45 — MS-63 (active)
- **F4.1 LinkedIn search proven** — JH-T47 — task JH-T4. Given a fake browser surface, then every results and
  listing state is covered.
- **F4.2 Salary maths proven** — JH-T48 — task JH-T7.

### E5. Runs like every MindAttic app — JH-T46 — MS-63 (active)
- **F5.1 MindAttic.Log logging** — JH-T49 — tasks JH-T33, JH-T34, JH-T35.
- **F5.2 Installed like every app** — JH-T51 — tasks JH-T43 (delete `C:\Apps\JobHunt`).
- **F5.3 Docs describe the app** — JH-T50 — task JH-T14.
- Milestone sign-off: the owner runs one live, signed-in LinkedIn hunt and Best Fits fills.

### E6. Job understanding — JH-T71 — MS-153
#### F6.1 Read each job — JH-T72 — MS-153
- **S6.1.1 Jobs read into facts** — JH-T73. One LLM call per job: plain description, type, duration, terms, salary
  and requirements matched to profile facts with evidence.
- **S6.1.2 Score on facts** — JH-T74. Filters and the score use the read facts; code does the arithmetic.
#### F6.2 Résumé prefill — JH-T75 — MS-153
- **S6.2.1 Prefill from my résumé** — JH-T76. Paste a résumé, review the prefilled profile before saving.

### E7. Tailored documents — JH-T77 — MS-153
#### F7.1 Documents per job — JH-T78 — MS-153
- **S7.1.1 Tailored résumé and letter** — JH-T79. DOCX per RESUME_GUIDE.
- **S7.1.2 No invented facts** — JH-T80. A validator rejects any fact the profile does not hold.
- **S7.1.3 My edits are kept** — JH-T81. A hand-edited document is detected and never overwritten.
#### F7.2 Polish and release 2.0 — JH-T82 — MS-153
- **S7.2.1 Owner signs off 2.0** — JH-T83.

### E8. Apply — JH-T84 — MS-156
#### F8.1 Easy Apply — JH-T85 — MS-156
- **S8.1.1 Questions first** — JH-T86. A pre-flight scan lists the screening questions that need the applicant.
- **S8.1.2 Apply with a dry run** — JH-T87. Given dry run on, when Apply (N) runs, then it stops before Submit.
- **S8.1.3 Daily cap** — JH-T88. A queue applies at most the daily cap.

### E9. Tracking and scheduling — JH-T89 — MS-156
#### F9.1 Track applications — JH-T90 — MS-156
- **S9.1.1 Status from LinkedIn** — JH-T91. **S9.1.2 Outcomes and export** — JH-T92.
#### F9.2 Scheduled hunts — JH-T93 — MS-156
- **S9.2.1 Daily hunt** — JH-T94.
#### F9.3 Polish and release 3.0 — JH-T95 — MS-156
- **S9.3.1 Owner signs off 3.0** — JH-T96.

## 5. Non-functional requirements
- Windows, .NET, WPF + WebView2, EF Core on SQLite (one local file); NUnit tests with a fake browser surface.
- Human pacing and immediate stop on any challenge; anything touching the live board is checked read-only (AutoWebNav
  Live Observation).
- Keys and passwords in MindAttic Vault, never in the database or an export (JH-LAW-5); data stays local.

## 6. Interfaces and dependencies
- **Platform owners ([docs/ECOSYSTEM.md](../../docs/ECOSYSTEM.md)):** browser automation — Auto.WebNav; LLM calls — MindAttic.Legion; credentials and settings — MindAttic.Vault; documents — MindAttic.Export; scheduled jobs — MindAttic.Scheduler; logging — MindAttic.Log; UI controls — MindAttic.Components; shipping — the shared run menu.
- AutoWebNav packages for browser automation (never Automata); MindAttic.Vault for settings and keys;
  MindAttic.Legion for LLM routing; MindAttic.Log (MS-63).
- LinkedIn (primary) and Indeed (pilot) through the applicant's own browser session.

## 7. Release sequence
1. **MS-63 Hunt and rank** (active): E4 (900), E5 (800).
2. **MS-153 JobHunt 2.0: understand and tailor**: E6 (700), E7 (600), ending with F7.2.
3. **MS-156 JobHunt 3.0: apply and track**: E8 (500), E9 (400), ending with F9.3. The finished product.

## 8. Change log
| Date | Change to scope | Ticket |
|---|---|---|
| 2026-11-30 | Specification written from BIBLE, PLAN, RESUME_GUIDE, the code and the ticket history; PLAN.md milestones 4–7 became MS-153 and MS-156 | MAT-T392 |
| 2026-11-30 | MAT-T462 single-source pass: 6 renamed; "Operations" bucket reframed as the outcome "Runs like every MindAttic app"; job reading re-pointed to Legion, documents to MindAttic.Export, the daily hunt to MindAttic.Scheduler, Easy Apply to Auto.WebNav; MS-153 epics require E4 (JH-T45), MS-156 epics require the 2.0 sign-off (JH-T83) | MAT-T469 |
| 2026-12-07 | Electron app planned (section 9): Electron becomes the UI standard; the WPF app stays installed | MAT-T587 |

## 9. Electron app
**JobHunt Electron app — JH-T104 — band 1000.** Owner, 2026-12-07 (MAT-T587): Electron becomes the standard UI for
every MindAttic app; the old UI stays. JobHunt gets JobHunt.Electron.exe on the shared kit (@mindattic/electron-*) over
a headless .NET `JobHunt.UiHost` built on MindAttic.Components.Electron.Host, following
MindAttic.Components/docs/electron/ARCHITECTURE.md. The logic in JobHunt.App/MainWindow.xaml.cs moves into a UI-neutral
`JobHuntSession` in JobHunt.Core, so WPF and Electron read the same model and nothing that works in C# is rewritten in
TypeScript. The WPF app (sections 1–8) stays as it is and stays installed; Electron becomes the default only after a
recorded parity check. Built in this order:

#### (a) Headless JobHunt session — JH-T105 (1090)
- **Panel logic runs without WPF** — JH-T106: every panel message is a JobHuntSession method; hunt, sign-in, apply and dry run sit behind IBoardViews and IShellActions.
- **UiHost serves the session** — JH-T109: JobHunt.UiHost on the Electron Bridge with a typed contract (jobhunt.contract.ts).
#### (b) JobHunt Electron shell — JH-T112 (1080)
- **Electron window opens** — JH-T113: scaffold on the kit; panel tabs, splitter, board area and command bar; connects to the UiHost.
#### (c) Screens at parity with panel.html and the board pane
- **Applicant setup pages — JH-T116 (1070):** Applicant page — JH-T117 (profile, board sign-ins, profile transfer); Job requirements page — JH-T120 (live search preview).
- **Hunt results pages — JH-T122 (1060):** Best fits page — JH-T123; Applications page — JH-T125.
- **Settings and backup page — JH-T127 (1050):** Settings page — JH-T128 (settings and keys via Vault, dry run, backup and restore, deleted applicants).
- **Board pane — JH-T131 (1040):** Board views in Electron — JH-T145 (one persistent view per board per applicant, tabs, address bar); Board automation over CDP — JH-T147 (hunt, sign-in and apply unchanged in Core; Live Observation and the session recording keep working).
#### (d) Shortcuts and toasts — JH-T132 (1030)
- **Shortcuts at parity** — JH-T133: Alt+H, Alt+A, Escape on toasts, F10/F11 dev tools in dev builds, remembered window state. JobHunt.App has no tray, deep links or single instance, so none are planned.
#### (e) Build and release — JH-T135 (1020)
- **Release beside JobHunt.App** — JH-T136: run.ps1 and /release ship JobHunt.Electron.exe and its UiHost to R:\Apps\JobHunt beside JobHunt.App.exe.
#### (f) Parity and default switch — JH-T138 (1010)
- **Electron app spec** — JH-T139: this section.
- **Recorded parity check** — JH-T141: docs/electron-parity.md, every gap ticketed before the switch.
- **Electron is the default** — JH-T143: launches open JobHunt.Electron.exe; JobHunt.App.exe stays installed.

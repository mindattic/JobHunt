---
codex: 1
project: JobHunt
code: JH
layer: stories
status: living
updated: 2026-10-12
---
<!-- GENERATED from MindAttic.Tickets/data/Tickets.db by `tickets db render`. Do not edit: this file is rewritten from the database; change stories and tickets with the tickets CLI. -->

# JobHunt — User Stories
> ✅ done (shipped & tested) · 🟡 partial · ⬜ planned. Every ✅ cites the test.

## Priority backlog
_Nothing recorded yet._

## Tickets
> Permanent log of every change and fix — this repo's ticket system. Rows are append-only: never
> delete or reword one; only move its Status (open → closed / wont-do) and fill in Ref. Status is
> a word, not a glyph, so tickets don't count toward the story index. Keep this section last.

| ID | Date | Type | Status | Summary | Ref |
|---|---|---|---|---|---|
| JH-T1 | 2026-10-12 | docs | closed | Start the permanent ticket log in USER_STORIES.md | — |
| JH-T2 | 2026-10-13 | chore | closed | Move deploy script to repo-root deploy.ps1 (-Force/-Launch, rebuild only on change) and generate C:\Apps\JobHunt\deploy.bat in place of launch.bat | deploy.ps1 |
| JH-T3 | 2026-10-13 | feature | wont-do | Move to MindAttic.Components.Wpf 5.0.0 and turn on McWindow.DarkTitleBar for its windows | portfolio reset: stale: app is on MindAttic.Components.Wpf 19.0.0 |
| JH-T4 | 2026-10-14 | chore | closed | NUnit tests for LinkedInSearcher browser flow (JobHunt.Core/Boards/LinkedIn/LinkedInSearcher.cs) with a fake IBrowserSurface + NoPacer: OpenResultsAsync maps challenge/signedOut/noResults states, returns Unrecognized after ResultsTimeout, scrolls until AtBottom or MaxScrollSteps, drops blank-id cards and undoubles text; OpenListingAsync clicks the card target else navigates to ViewUrl, ignores a pane showing a different job id, returns null on DetailsTimeout, throws BoardChallengeException/BoardSignedOutException; embedded scripts load - these guard the live LinkedIn scrape | 514d9c9 |
| JH-T5 | 2026-10-14 | chore | wont-do | NUnit tests for IndeedSearcher browser flow (JobHunt.Core/Boards/Indeed/IndeedSearcher.cs) with a fake IBrowserSurface + NoPacer: OpenResultsAsync state mapping (challenge/signedOut/noResults/Unrecognized on timeout), scroll loop bounds, card filtering; OpenListingAsync card-click vs /viewjob?jk= fallback, stale-pane id mismatch, null on DetailsTimeout, BoardChallengeException/BoardSignedOutException; Indeed embedded scripts load - only Map/ParseWorkplace are covered today | portfolio reset: Indeed is a pilot board, out of the milestone |
| JH-T6 | 2026-10-14 | chore | wont-do | NUnit tests for SettingsStore (JobHunt.Core/Settings/SettingsStore.cs) against TestDb: Load creates and persists a default AppSettings row when the table is empty and returns the lowest-Id row otherwise, Current caches (no second DB read), Save inserts when Id==0 and updates otherwise and refreshes the cache - the LLM provider, dry-run and daily apply cap all read through it | portfolio reset: stale: settings moved to MindAttic Vault (JH-T22) |
| JH-T7 | 2026-10-14 | chore | closed | NUnit tests for JobPosting.AnnualizedSalary (JobHunt.Core/Jobs/JobPosting.cs): Hour x2080, Day x260, Week x52, Month x12, Year/unset x1, null Min/Max stay null, one-sided ranges - FitScorer's salary floor compares against this and only the hourly case is exercised indirectly | 2e33590 |
| JH-T8 | 2026-10-14 | chore | wont-do | Move JobHunt.App's Serilog daily file (%LOCALAPPDATA%\MindAttic\JobHunt\Logs) to MindAttic.Log at the Vault path, carrying old logs forward | duplicate of JH-T33 |
| JH-T9 | 2026-10-15 | chore | closed | Remove duplicate command copies (/quickload, /quicksave) now centralized at the user level (~/.claude/commands) | M.FLOW-T14 |
| JH-T10 | 2026-10-16 | chore | closed | install.ps1 adds this repo's 13 .prose/commands stubs for the shared global commands, so any LLM client finds them | mindattic-agent-standard/install.ps1 run 2026-10-16 |
| JH-T11 | 2026-10-16 | chore | closed | Bug hunt: run an exhaustive /bughunt over the whole repo and fix every real bug found (each fix under its own fix ticket), then hunt again; close this only when a full pass finds nothing | fb43a3a0dd6cf34c01823f99e7af490de3d1a823 |
| JH-T12 | 2026-10-16 | chore | wont-do | Run the full unit test suite and fix every failure (each under its own fix ticket) until it passes; put the passing run in --ref. No test project: close this wont-do saying so | portfolio reset: generic test-run sweep |
| JH-T13 | 2026-10-16 | chore | wont-do | Clean up code and docs: remove dead code, stale comments and outdated or duplicated docs, and simplify where behaviour doesn't change (/simplify); tests stay green | portfolio reset: generic cleanup sweep |
| JH-T14 | 2026-10-16 | docs | closed | Bring docs/overview.md up to date with the code and the hunt-and-rank milestone: what it is, setup, usage, current state, and the release sequence in docs/SPEC.md (README.md is now a generated wiki pointer, JH-T53) | db1c4c0 |
| JH-T15 | 2026-10-16 | feature | closed | Log to MindAttic.Log (3.0.0): every app/CLI entry point writes to the standalone MindAttic.Log.db Vault assigns this app (VaultPaths.LoggingDbPath, MindAttic.Vault 6.0.0) through Serilog's WriteToMindAtticLog, tagged with its Component; log startup, user actions that change data, failures and unhandled exceptions (UI thread, AppDomain, unobserved tasks); tests point the log at a temp file. Pattern: MindAttic.Workflow WorkflowLog (M.FLOW-T92), MindAttic.Orchestrator OrchestratorLog | portfolio reset: container; children JH-T33..T35 re-parented under JH-T49 |
| JH-T16 | 2026-10-16 | docs | closed | Update USER_STORIES.md | — |
| JH-T17 | 2026-10-19 | chore | wont-do | Convert tracked source files to LF line endings via .gitattributes, per HOUSE-LAW-13 (low priority) | — |
| JH-T18 | 2026-10-20 | docs | closed | Publish JobHunt docs to GitHub Pages via the shared Agency DocFX pipeline: run adopt-docs-site.ps1 (README.md as home page, docs/*.md as articles, API reference only where the code builds in CI), enable Pages with build_type=workflow, set the repo homepage URL, retire tools/build-readme.ps1 and README.htm, confirm the docs Actions run is green and https://mindattic.github.io/JobHunt/ returns 200. Depends on MAT-T8. | — |
| JH-T19 | 2026-10-20 | chore | closed | Move to MindAttic.Components.Wpf 19.0.0 (Mc->Ma rename): bump the PackageReference and rename every Mc-prefixed style/class reference to Ma in JobHunt.App/MainWindow.xaml and MainWindow.xaml.cs (~11 occurrences) | 11f5ce7 |
| JH-T20 | 2026-10-22 | docs | closed | Update USER_STORIES.md | — |
| JH-T21 | 2026-10-24 | docs | closed | Update USER_STORIES.md | — |
| JH-T22 | 2026-10-31 | feature | closed | LAMP: move JobHunt's app-level settings and keys to MindAttic.Vault.Desktop (manifest, LoadOrSeed, shared named keys, cog opens Vault) | 24f105e LampSettingsTests ByokKeysTests (146/146) |
| JH-T23 | 2026-10-31 | fix | closed | run.ps1 doesn't run the published exe with --write-settings-manifest (LAMP playbook step 7), so after a redeploy MindAttic Vault keeps showing the old settings manifest until the app next runs (found verifying M.VALT-T73) | b6ef574 LampSettingsTests.RunPs1_WritesTheSettingsManifestAfterPublishing |
| JH-T24 | 2026-10-31 | docs | closed | Update USER_STORIES.md | — |
| JH-T25 | 2026-11-02 | docs | closed | Adopt MindAttic.Agency docs-site pipeline, publish README to GitHub Pages (HOUSE-LAW-14) | — |
| JH-T26 | 2026-11-02 | fix | closed | Bughunt sweep, two passes: find and fix real bugs across tracked source (user request 2026-11-02) | — |
| JH-T27 | 2026-11-02 | fix | closed | Fix the open item the 2026-11-02 bughunt left for decision (Indeed page size from the live next-page link offset) | — |
| JH-T28 | 2026-11-03 | fix | closed | Check the Indeed board selectors (next-page link offset, pager end detection, from JH-T27) against a live Indeed search page and correct them | 1cf1504 (live check page 1 only; page 2 + last-page pager behind Cloudflare) |
| JH-T29 | 2026-11-03 | fix | closed | Indeed details.js challenge check reports a challenge on real job pages (same false positive JH-T28 fixed in results.js) and misses Cloudflare block pages | 9be873a |
| JH-T30 | 2026-11-10 | chore | closed | Crash recovery: commit the command-catalog sync (.agent/commands/*.md) and regenerated docs/USER_STORIES.md left uncommitted by the session crash | — |
| JH-T31 | 2026-11-10 | chore | closed | Adopt the shared docs-site pipeline: turn on GitHub Pages | — |
| JH-T32 | 2026-11-17 | docs | closed | Update USER_STORIES.md | — |
| JH-T33 | 2026-11-22 | feature | closed | Add MindAttic.Log 3.0.0 and Serilog WriteToMindAtticLog configured from VaultPaths.LoggingDbPath with Component tag at every app/CLI entry point | a385f20 |
| JH-T34 | 2026-11-22 | feature | closed | Log startup, data-changing user actions, failures, and unhandled exceptions (UI thread, AppDomain, unobserved tasks) | 90fd41a |
| JH-T35 | 2026-11-22 | feature | closed | Make tests point the log at a temp file and cover the logging setup | 760837b |
| JH-T36 | 2026-11-22 | docs | closed | 2026-11-22 morning | — |
| JH-T37 | 2026-11-24 | fix | wont-do | Hunt the whole repo for real bugs with no time limit and fix every confirmed one | portfolio reset: generic bughunt sweep |
| JH-T38 | 2026-11-26 | fix | closed | BoardChallengeHeuristics treats any URL containing verify/blocked/challenge in its query or host as a CAPTCHA, so sign-in hands over to the user wrongly | 3f758ea |
| JH-T39 | 2026-11-26 | fix | closed | Indeed search URL sends jt=<first type> when several employment types are allowed, silently dropping the other types (e.g. contract roles) server-side | 0566331 |
| JH-T40 | 2026-11-26 | fix | closed | SettingsStore.Refresh runs on a Timer thread with no try/catch: a half-written Vault settings file throws and crashes the process | 16c19b9 |
| JH-T41 | 2026-11-26 | fix | closed | LinkedIn scripts match challenge/login words anywhere in the URL, so a job slug like /jobs/view/login-engineer-123 reads as signed out or a challenge | fb43a3a |
| JH-T42 | 2026-11-26 | feature | closed | JobHunt: adopt (or confirm) the shared run menu over deploy-lib.ps1, run Redeploy, and confirm its exe lands and starts at R:\MindAttic\Apps\JobHunt\Debug and \Release; repoint anything in the repo still naming an old deploy path. Outcome: both builds exist under R: and launch | already done: b96691c (MAT-T309) run menu; JobHunt.App.exe in R:\MindAttic\Apps\JobHunt\Debug and \Release |
| JH-T43 | 2026-11-26 | chore | open | Delete the old C:\Apps\JobHunt deploy now that R:\MindAttic\Apps\JobHunt runs from both Debug and Release. Outcome: the folder is gone | — |
| JH-T44 | 2026-11-27 | chore | closed | Portfolio reset (MAT-T324): release charter (docs/RELEASE.md, one milestone), bible, and triage of every open ticket into epic>feature>task for: JobHunt, JoyceFit, ProcessLogger, Unstuck, RusNet | JobHunt 1f08e4e, JoyceFit 4eac5bc, ProcessLogger 838c8f0, Unstuck 9ea09e5, RusNet 5ebbe8e |
| JH-T45 | 2026-11-27 | feature | open | The live LinkedIn search and the fit score's salary maths are proven by offline tests | — |
| JH-T46 | 2026-11-27 | feature | open | JobHunt logs through MindAttic.Log, is installed only from the shared run menu, and its docs are true | — |
| JH-T47 | 2026-11-27 | feature | closed | NUnit coverage of LinkedInSearcher results and listing flows with a fake browser surface | children done |
| JH-T48 | 2026-11-27 | feature | closed | NUnit coverage of JobPosting.AnnualizedSalary, which the fit score salary floor depends on | children done |
| JH-T49 | 2026-11-27 | feature | open | Every JobHunt entry point logs to its MindAttic.Log database instead of the Serilog daily file | — |
| JH-T50 | 2026-11-27 | feature | closed | docs/overview.md is current (the README is a generated pointer) | children done |
| JH-T51 | 2026-11-27 | feature | open | JobHunt runs only from R:\MindAttic\Apps\JobHunt; the old C: deploy is removed | — |
| JH-T52 | 2026-11-29 | feature | closed | Replace the README-rendered GitHub Page with a marketing brochure (.github/brochure.json, shared Agency generator, MAT-T356) | 675ecf6 |
| JH-T53 | 2026-11-29 | chore | closed | README.md becomes the standard short pointer to the repo's MindAttic docs wiki page; its full content moves to docs/overview.md, the wiki front page (MAT-T355) | — |
| JH-T54 | 2026-11-30 | feature | closed | Several applicants, each with a full profile, requirements and board sign-in | built: PLAN.md milestones 1, 1b, 2 |
| JH-T55 | 2026-11-30 | feature | closed | Profile once, per-applicant sessions, import/export, backup | built: PLAN.md 1b |
| JH-T56 | 2026-11-30 | feature | closed | As a household, I keep several applicants apart, each with their own profile and LinkedIn sign-in | built: PLAN.md 1b, 51 unit tests |
| JH-T57 | 2026-11-30 | feature | closed | As an applicant, I fill every profile section and screening answer once and export or import it as JSON | built: PLAN.md 1, 1b |
| JH-T58 | 2026-11-30 | feature | closed | As an applicant, I back up and restore the whole database | built: PLAN.md 1b |
| JH-T59 | 2026-11-30 | feature | closed | Search terms, filters and weights with a live preview | built: PLAN.md 1b |
| JH-T60 | 2026-11-30 | feature | closed | As an applicant, I set terms, filters and weights and see the LinkedIn searches they will run | built: Job Requirements tab |
| JH-T61 | 2026-11-30 | feature | closed | A human-paced LinkedIn hunt that fills a scored Best Fits list | built: PLAN.md milestone 3 (live run pending under MS-63) |
| JH-T62 | 2026-11-30 | feature | closed | Every term page by page at a human pace, stopping at any challenge | built: Hunting/HuntRunner |
| JH-T63 | 2026-11-30 | feature | closed | As an applicant, the hunt walks every search at a human pace, reads each job and de-duplicates across terms | built: HuntRunner, verify-hunt.mjs |
| JH-T64 | 2026-11-30 | feature | closed | As an applicant, the hunt stops at once on any CAPTCHA, checkpoint or sign-out and never touches applied or dismissed jobs | built: fb43a3a JH-T41, 3f758ea JH-T38 |
| JH-T65 | 2026-11-30 | feature | closed | As an applicant, I can run the same hunt on Indeed as a pilot board | built: JH-T27..T29, 0566331 JH-T39 |
| JH-T66 | 2026-11-30 | feature | closed | Hard filters with reasons, then a 0-100 weighted score | built: Scoring/FitScorer |
| JH-T67 | 2026-11-30 | feature | closed | As an applicant, Best Fits ranks each job by a 0-100 score and shows which filter or weight placed it there | built: FitScorer |
| JH-T68 | 2026-11-30 | feature | closed | Vault settings, BYOK keys, run menu and R: deploy | built: 24f105e JH-T22, b96691c MAT-T309 |
| JH-T69 | 2026-11-30 | feature | closed | Vault-backed preferences and keys; shared run menu | built |
| JH-T70 | 2026-11-30 | feature | closed | As the owner, JobHunt preferences and LLM keys live in MindAttic Vault and apply live | built: 24f105e JH-T22 |
| JH-T71 | 2026-11-30 | feature | open | Each hunted job is read once, through Legion, into plain facts the filters and fit score use | — |
| JH-T72 | 2026-11-30 | feature | open | Plain description, type, duration, terms, salary and matched requirements with evidence | — |
| JH-T73 | 2026-11-30 | feature | open | As an applicant, every hunted job is read once into plain facts and requirements matched to my profile with evidence | — |
| JH-T74 | 2026-11-30 | feature | open | As an applicant, filters and the fit score use the read facts, and code does the arithmetic | — |
| JH-T75 | 2026-11-30 | feature | open | Paste an existing resume to prefill the profile | — |
| JH-T76 | 2026-11-30 | feature | open | As a new applicant, I paste my resume and review a prefilled profile before it is saved | — |
| JH-T77 | 2026-11-30 | feature | open | A resume and cover letter per job that only use profile facts | — |
| JH-T78 | 2026-11-30 | feature | open | A resume and cover letter per job, rendered through MindAttic.Export, checked against the profile, never overwriting hand edits | — |
| JH-T79 | 2026-11-30 | feature | open | As an applicant, I get a DOCX resume and cover letter per job following RESUME_GUIDE | — |
| JH-T80 | 2026-11-30 | feature | open | As an applicant, a validator rejects any document that states a fact my profile does not hold | — |
| JH-T81 | 2026-11-30 | feature | open | As an applicant, a document I edited by hand is detected and never overwritten | — |
| JH-T82 | 2026-11-30 | feature | open | Fit and finish, docs current, owner sign-off | — |
| JH-T83 | 2026-11-30 | feature | open | As the owner, I hunt, read and tailor for one live job end to end and approve 2.0; docs/overview.md and PLAN.md match | — |
| JH-T84 | 2026-11-30 | feature | open | Apply (N) through Easy Apply, safely | — |
| JH-T85 | 2026-11-30 | feature | open | Easy Apply driven through Auto.WebNav: pre-flight question scan, the state machine, the queue and the daily cap | — |
| JH-T86 | 2026-11-30 | feature | open | As an applicant, before applying I see which screening questions need me, in one panel | — |
| JH-T87 | 2026-11-30 | feature | open | As an applicant, Apply (N) fills each Easy Apply form and, in dry run, stops before Submit | — |
| JH-T88 | 2026-11-30 | feature | open | As an applicant, a queue applies at most my daily cap and shows what is waiting | — |
| JH-T89 | 2026-11-30 | feature | open | Status back from LinkedIn, outcomes, scheduled hunts, CSV | — |
| JH-T90 | 2026-11-30 | feature | open | Read status back and record outcomes | — |
| JH-T91 | 2026-11-30 | feature | open | As an applicant, JobHunt reads each application status from LinkedIn's Applied page | — |
| JH-T92 | 2026-11-30 | feature | open | As an applicant, I set outcomes by hand and export every application to CSV | — |
| JH-T93 | 2026-11-30 | feature | open | A daily hunt declared as a MindAttic.Scheduler job, ready when the app opens | — |
| JH-T94 | 2026-11-30 | feature | open | As an applicant, a scheduled hunt runs daily and Best Fits is ready when I open the app | — |
| JH-T95 | 2026-11-30 | feature | open | Fit and finish, docs current, owner sign-off | — |
| JH-T96 | 2026-11-30 | feature | open | As the owner, I run a scheduled hunt, apply in dry run and then for real once, and approve 3.0 | — |
| JH-T97 | 2026-12-02 | fix | closed | Fails on main: JobHunt.Tests.LampSettingsTests.VaultSaves_RefreshTheRunningApp — Assert.That(s.DryRun, Is.False) Expected: False But was: True (landed on main since the last green run: tickets JH-T33, JH-T4, JH-T7 in a385f20 JobHunt.App logs to MindAttic.Log 3.0.0 (VaultPaths.LoggingDbPath, Component tag) instead of a daily file (JH-T33); 514d9c9 Add NUnit tests for LinkedInSearcher's browser flow (JH-T4); 2e33590 NUnit tests for JobPosting.AnnualizedSalary's period multipliers (JH-T7)) | dac17f1 |
| JH-T98 | 2026-12-03 | chore | closed | Commit the regenerated docs/USER_STORIES.md before the workspace reset (MAT-T541) | 11e0250 |
| JH-T99 | 2026-12-03 | chore | open | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | — |
| JH-T100 | 2026-12-03 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| JH-T101 | 2026-12-03 | fix | closed | Use the Release folder: one flat Release deploy, no C:\Apps or Debug/Release paths (MAT-T550) | 50af1a0 |
| JH-T102 | 2026-12-03 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| JH-T103 | 2026-12-04 | feature | open | MS-63 check #2 (exists) fails: Release exe on R: | — |
| JH-T104 | 2026-12-07 | feature | open | JobHunt gets an Electron desktop app (JobHunt.Electron.exe) on the MindAttic.Components.Electron kit over a headless JobHunt.UiHost, at parity or better with the WPF app, which stays installed | — |
| JH-T105 | 2026-12-07 | feature | open | What MainWindow.xaml.cs decides moves into a UI-neutral JobHuntSession in JobHunt.Core, hosted by JobHunt.UiHost on MindAttic.Components.Electron.Host; WPF reads the same session | — |
| JH-T106 | 2026-12-07 | feature | closed | Every panel action JobHunt.App handles is a JobHuntSession method in JobHunt.Core | children done |
| JH-T107 | 2026-12-07 | feature | closed | JobHuntSession in Core owns applicants, profile, search, jobs, application log and settings; MainWindow delegates to it | 6a36bb8 |
| JH-T108 | 2026-12-07 | feature | closed | Hunt, sign-in, apply and dry run move into JobHuntSession behind IBoardViews and IShellActions; WPF implements both | ff3904c |
| JH-T109 | 2026-12-07 | feature | closed | JobHunt.UiHost hosts JobHuntSession on the Electron Bridge with a typed contract | children done |
| JH-T110 | 2026-12-07 | feature | closed | New JobHunt.UiHost (net10.0) hosts JobHuntSession on MindAttic.Components.Electron.Host | ca0c631 |
| JH-T111 | 2026-12-07 | feature | closed | JobHunt.UiHost/contract/jobhunt.contract.ts types every method, state slice and event on both sides | 3d4b650 |
| JH-T112 | 2026-12-07 | feature | open | JobHunt.Electron on the kit opens the JobHunt window layout and connects to JobHunt.UiHost | — |
| JH-T113 | 2026-12-07 | feature | closed | JobHunt.Electron.exe opens the panel, splitter, board area and command bar and connects to the UiHost | children done |
| JH-T114 | 2026-12-07 | feature | closed | npm create @mindattic/electron-app JobHunt.Electron with the UiHost as its supervised backend | 080046a |
| JH-T115 | 2026-12-07 | feature | closed | Renderer layout of the JobHunt window: tabbed panel, splitter, board area and command bar | 3ca6ad3 |
| JH-T116 | 2026-12-07 | feature | open | The Applicant and Job Requirements pages run in Electron at parity with panel.html | — |
| JH-T117 | 2026-12-07 | feature | open | Add, pick and edit applicants, their board sign-ins and profile transfer in Electron | — |
| JH-T118 | 2026-12-07 | feature | closed | Applicant picker and the full profile form in JobHunt.Electron | bf4d12d |
| JH-T119 | 2026-12-07 | feature | open | Board password rows, sign-in buttons and profile export/import on the Applicant page | — |
| JH-T120 | 2026-12-07 | feature | open | Edit the search profile and preview the LinkedIn searches in Electron | — |
| JH-T121 | 2026-12-07 | feature | open | Job Requirements page with live search preview in JobHunt.Electron | — |
| JH-T122 | 2026-12-07 | feature | open | The Best Fits and Applications pages run in Electron at parity with panel.html | — |
| JH-T123 | 2026-12-07 | feature | open | Ranked best fits with selection feeding Apply, in Electron | — |
| JH-T124 | 2026-12-07 | feature | open | Best Fits page on the kit ListView with selection and open actions | — |
| JH-T125 | 2026-12-07 | feature | open | The application log per applicant in Electron | — |
| JH-T126 | 2026-12-07 | feature | open | Applications page on the kit DataGrid | — |
| JH-T127 | 2026-12-07 | feature | open | The Settings page (keys, dry run, backup, deleted applicants) runs in Electron at parity with panel.html | — |
| JH-T128 | 2026-12-07 | feature | open | Settings and API keys, backup and restore, and deleted applicants in Electron | — |
| JH-T129 | 2026-12-07 | feature | open | Settings page section for settings, dry run and Open in Vault | — |
| JH-T130 | 2026-12-07 | feature | open | Backup & restore and Deleted applicants sections on the Electron Settings page | — |
| JH-T131 | 2026-12-07 | feature | open | The job-board pane (one browser view per board per applicant, address bar, automation over CDP, live observation) runs in Electron at parity with JobHunt.App | — |
| JH-T132 | 2026-12-07 | feature | open | JobHunt's keyboard shortcuts and toasts work in Electron; no tray, deep links or single instance because JobHunt.App has none | — |
| JH-T133 | 2026-12-07 | feature | open | Alt+H, Alt+A, Escape and the dev-tools keys behave as in JobHunt.App | — |
| JH-T134 | 2026-12-07 | feature | open | Access keys, toast host and dev-tools keys in JobHunt.Electron | — |
| JH-T135 | 2026-12-07 | feature | open | run.ps1 and /release build JobHunt.Electron and ship it beside JobHunt.App.exe in R:\Apps\JobHunt | — |
| JH-T136 | 2026-12-07 | feature | open | One Release build puts JobHunt.Electron.exe and JobHunt.UiHost beside JobHunt.App.exe | — |
| JH-T137 | 2026-12-07 | chore | open | run.ps1 and the Release deploy build and package JobHunt.Electron with its UiHost | — |
| JH-T138 | 2026-12-07 | feature | open | Electron becomes JobHunt's default UI only after a recorded parity check; JobHunt.App stays installed | — |
| JH-T139 | 2026-12-07 | docs | closed | docs/SPEC.md describes the Electron app plan beside the WPF app's sections | children done |
| JH-T140 | 2026-12-07 | docs | closed | Add the Electron app section to docs/SPEC.md | 88e68a3 |
| JH-T141 | 2026-12-07 | feature | open | Every JobHunt.App action is checked in Electron and the result recorded | — |
| JH-T142 | 2026-12-07 | docs | open | Walk JobHunt.App against JobHunt.Electron and record the result in docs/electron-parity.md | — |
| JH-T143 | 2026-12-07 | feature | open | JobHunt launches the Electron app by default; JobHunt.App stays installed | — |
| JH-T144 | 2026-12-07 | chore | open | run.ps1 and shortcuts launch JobHunt.Electron by default, JobHunt.App kept | — |
| JH-T145 | 2026-12-07 | feature | open | Each applicant's boards open in their own persistent Electron browser views with tabs and an address bar | — |
| JH-T146 | 2026-12-07 | feature | open | Electron main hosts per-applicant, per-board WebContentsViews behind board.open/close/show | — |
| JH-T147 | 2026-12-07 | feature | open | Hunt, auto sign-in and apply drive the Electron board views through CDP, unchanged in JobHunt.Core | — |
| JH-T148 | 2026-12-07 | feature | open | ElectronBoardViews hands JobHuntSession a CDP IBrowserSurface per Electron board view | — |
| JH-T149 | 2026-12-07 | feature | open | Electron JobHunt registers with AutoWebNav Live Observation and writes the session recording | — |
| JH-T150 | 2026-12-17 | feature | closed | The app's exe carries its own icon (ApplicationIcon on its assets icon), so the taskbar, window and MindAttic Apps shortcut stop showing the stock icon; part of MAT-T703 | 1710658 |
| JH-T151 | 2026-12-17 | chore | closed | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | children done |
| JH-T152 | 2026-12-17 | feature | open | Intake works as one: wire its features together and prove the epic's acceptance end to end | — |
| JH-T153 | 2026-12-19 | feature | closed | Every caller of JobHunt's WPF app is listed in docs/ELECTRON-PORT.md as kept, repointed or shimmed, and src/JobHunt.Electron/contract.ts with its generated C# declares every method and state path the WPF UI uses (MAT-T732, mindattic-agent-standard/docs/ELECTRON-STANDARD.md section 8 feature 1) | children done |
| JH-T154 | 2026-12-19 | docs | closed | JobHunt: write docs/ELECTRON-PORT.md, the caller inventory for the Electron port (mindattic-agent-standard/docs/ELECTRON-STANDARD.md section 6): grep the workspace D:\Projects\MindAttic (plus R:\Apps shortcuts, Auto.GamePlay's TourGroup entries and MindAttic.Scheduler jobs) for the exe built from JobHunt/JobHunt.App (JobHunt.App.csproj, WPF frame around WebView2 panel.html), its command-line switches, named pipes, mutexes, x:// protocol, app-bus source names and every x:Name/AutomationId a tour, test or doc names; list each with file:line and mark it kept (UiHost or kit keeps it), repointed (a proposed task filed in the caller's repo) or shimmed (MindAttic.Components.Electron.Shim). Also record each WPF window/view with its XAML line count and the MainWindow size/min size for createApp({ window }). Its TourGroup entry keeps record:false; list the Auto.WebNav live-observation hooks. Acceptance: docs-only commit; the repo still builds (dotnet build) | 84efd63 |
| JH-T155 | 2026-12-19 | feature | open | After the owner signs off the parity check (JH-T138), JobHunt/JobHunt.App (JobHunt.App.csproj, WPF frame around WebView2 panel.html) with its tests, its MindAttic.Components.Wpf reference and App.xaml is deleted in one task and beside is removed from .agent/publish.json (MAT-T732 amends this epic's 'WPF stays installed'; mindattic-agent-standard/docs/ELECTRON-STANDARD.md section 1 rule 4) | — |
| JH-T156 | 2026-12-19 | feature | open | Headless JobHunt session works as one: wire its stories together and prove the feature's acceptance end to end | — |

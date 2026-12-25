---
layer: plan
status: living
ticket: JH-T142
---
# JobHunt: Electron parity record

`JobHunt.App` (WPF) walked against `JobHunt.Electron` on 2026-12-25, source at `f4d041c`. Contract names and file
references are in [ELECTRON-PORT.md](ELECTRON-PORT.md).

## Before JH-T144 makes Electron the default

**The owner checks these; the walk couldn't:**

1. **One real sign-in per board**, LinkedIn and Indeed, by hand and with a saved password (JH-T170). The sessions don't
   carry over from the WPF app: each applicant signs in to each board once more.
2. **A real hunt on each board's live pages.** Only a local LinkedIn stand-in was hunted; Indeed hunting wasn't run.
3. **Your own applicants and data** show in the Electron app. It reads the same database; the walk used a made-up
   applicant in a separate one.
4. **Open in MindAttic Vault**, and that a key saved there is picked up. Not clicked.
5. **Open résumé / Open cover letter** with a real generated file. There was none, so both stayed disabled in both apps.
6. **Dry run can be turned off from the Electron Settings tab** with one switch and no question; the WPF app only offers
   it in MindAttic Vault. Decide that this is wanted. The switch wasn't touched.
7. The Electron window has the kit's left navigation column with the single entry "JobHunt", which takes about 240 px
   the WPF window doesn't. Decide whether to keep it.

**Gaps filed, all required by JH-T144:**

| Ticket | Gap |
|---|---|
| JH-T172 | The applicant picker, Add, Edit and Delete are on the Applicant tab only |
| JH-T173 | The hunt's summary line leaves Best Fits when the hunt ends |
| JH-T174 | A set-aside or unopenable database isn't explained to the person |

## How it was checked

Release builds of both apps were published to the ticket's scratch folder (the Release folder had no Electron copy), and
started on a private Windows desktop, off the visible one. Each got its own data, documents, secrets, Vault, profile and
AppData folders, and both board addresses pointed at local stand-ins (`tools/verify-hunt.mjs`'s LinkedIn pages; a
one-form Indeed page). Dry run stayed on; no real board page was loaded, and no application or e-mail was sent. The panel
was driven over DevTools, the WPF window's own controls through UI Automation, and file pickers and message boxes by
their buttons.

One exception to the separation: an earlier attempt that redirected `LOCALAPPDATA` but not `USERPROFILE` let the
Electron app's UiHost write its connection files (`uihost.json`, `uihost.token`) in the real data folder, replacing those
left by an earlier run. The database there wasn't written. Setting `USERPROFILE` as well moves them.

In the tables, **seen** means it was done in the running app; **read** means only the code was compared. "Result" is
JobHunt.Electron against JobHunt.App.

## Panel messages (`MainWindow.OnPanelMessage`)

| `action` | Result | WPF | Electron | What was done |
|---|---|---|---|---|
| `ready` | same | seen | seen | Both fill the panel on start |
| `switchUser` | missing on the other tabs (JH-T172) | read | seen | Switched between two applicants; the board and Apply count followed |
| `saveProfile` | same | seen | seen | Added an applicant; unsaved marker and Discard question both work |
| `deleteUser` | same | seen | seen | Asked first, then hid the applicant. Electron's button says "Delete applicant", WPF's "OK" |
| `restoreUser` | better | seen | seen | Restored from Settings; Electron asks first |
| `saveBoardPassword` | same | read | seen | Saved a made-up password; the box emptied |
| `forgetBoardPassword` | same | read | seen | Forgotten; the button went disabled |
| `openSignIn` | same | read | seen (LinkedIn) | The pane went to the stand-in's `/login`. Indeed's button not clicked |
| `signInNow` | same | read | seen (stand-in) | The stand-in has no form, and the app said so. Electron enables it only once the sign-in e-mail is saved |
| `saveAndHunt` | missing: the summary line (JH-T173) | seen | seen | Hunted the stand-in: 4 jobs, 2 best fits, then Best Fits opened |
| `stopHunt` | same | read | read | The stand-in hunt ended before it could be stopped |
| `saveSearch` | same | seen | seen | "Job requirements saved." |
| `previewSearch` | same | seen | seen | Preview listed the search; its link opened in the board pane |
| `select` | same | seen | seen | Select all gave 2 of 2 and Apply (2); kept across tabs |
| `openPosting` | same | seen | seen | Open posting; in Electron a double-click on the job did it too |
| `openDocument` | same | read | read | Both open only a file inside the documents folder |
| `openVault` | same | read | read | Both call `VaultSettings.Open("JobHunt")` |
| `exportProfile` | same | seen | seen | Save picker, file written, message |
| `importProfile` | same | seen | seen | Open picker; imported as a new applicant |
| `exportBackup` | same | seen | seen | Save picker, file written, message |
| `importBackup` | same | seen (up to the question) | seen | Picker, then "replace everything?"; Electron's import was confirmed and reported |

## Command bar

| Action | Result | WPF | Electron | What was done |
|---|---|---|---|---|
| Hunt now / Stop hunt | same | seen | seen | Started from the panel and by key; the label turned to Stop hunt while running. Stop itself: read |
| Status line | same | read | seen | Electron showed progress and the hunt's result |
| DRY RUN badge | same | seen | seen | Shown throughout |
| Apply (n) | same | seen | seen | Disabled at 0; with 2 selected, the "engine isn't built yet" box. Nothing was opened or sent |

## Board pane

| Action | Result | WPF | Electron | What was done |
|---|---|---|---|---|
| Empty state | same | read | seen | "Add an applicant on the left" |
| Board tabs | same | seen | seen | Electron switched to Indeed (stand-in loaded) and back. WPF: tab invoked, the Indeed page wasn't confirmed to load |
| Address bar | better | seen | seen | Shows the address; Electron adds back and forward |
| Signed-in line | better | seen | seen | LinkedIn detected by cookie. Electron says to open Indeed sign-in where WPF stays at "Checking" |
| Pane locked while hunting | same | read | read | |
| Applicant's own browser profile | same | read | read | |
| Splitter | same | read | seen | Electron's moved by keyboard |

## Shortcuts and window

| Item | Result | WPF | Electron | What was done |
|---|---|---|---|---|
| Alt+H | same | read | seen | Started a hunt |
| Alt+A | same | read | seen | Opened the Apply box |
| Escape on a message | better | read | seen | Takes the message away |
| F11 / F10 developer tools | same | read | read | Development builds only in both |
| Window size and place | better | read | read | Electron remembers them |
| Second launch | better | read | read | Electron has a single-instance lock; its effect wasn't confirmed |
| Closing stops the hunt | same | read | read | |
| Applicant picker, Add, Edit, Delete above every tab | missing (JH-T172) | seen | seen | Electron shows them on the Applicant tab only |
| Database problems at start | missing (JH-T174) | read | read | |
| Unexpected errors | not compared | read | read | WPF shows a box and carries on; what Electron shows wasn't checked |
| Session recording | same | seen | seen | Both wrote one. WPF's goes to Downloads whatever `JOBHUNT_RECORDINGS_DIR` says |
| Live observation | same | read | read | |

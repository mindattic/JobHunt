---
layer: plan
status: living
ticket: JH-T154
---
# JobHunt: Electron port, callers and inventory

The app `JobHunt.App.exe` (a WPF window: a WebView2 panel serving `wwwroot/panel.html` on `https://jobhunt.local/`, a
native board area with one WebView2 per board per applicant, and a native command bar) becomes `JobHunt.Electron.exe`
with its backend `resources\backend\JobHunt.UiHost.exe` (MAT-T732, `mindattic-agent-standard/docs/ELECTRON-STANDARD.md`).
It is a shape-B app: the panel's own HTML/JS moves over, the WebView2 messages below become contract calls, and the
native parts (board tabs, address bar, board panes, command bar) become kit components and Electron views.

Searched on 2026-12-19: the workspace `D:\Projects\MindAttic` (generated lint/measure dumps and brochure blurbs left
out), `R:\Apps` shortcuts, Auto.GamePlay's TourGroup and MindAttic.Scheduler's job files.

## Callers

| Caller | Where | What it uses | Verdict |
|---|---|---|---|
| Auto.GamePlay TourGroup entry `JobHunt` | `Auto.GamePlay/tours/mindattic.tourgroup.json:616-638` | `kind: "app"`, `exe: "JobHunt.App.exe"`, `record: false`, stops by DOM id and by board-tab text (table below) | **repointed**: `kind: "electron"`, `exe: "JobHunt.Electron.exe"`, `record: false` kept, stops unchanged (a task in Auto.GamePlay, filed with the Release feature) |
| Start-menu shortcut `R:\Apps\MindAttic Apps\JobHunt.lnk` | target `R:\Apps\JobHunt\JobHunt.App.exe`, made by `mindattic-agent-standard/shared/refresh-shortcuts.ps1` from run.ps1's `Exe` | the exe name | **kept** on the WPF app until the parity check (JH-T142); regenerated once run.ps1's override says `Exe = 'JobHunt.Electron.exe'` (JH-T144) |
| run.ps1 override | `run.ps1:44`, `run.ps1:46-51` | `Exe = 'JobHunt.App.exe'`; after a deploy it runs `JobHunt.App.exe --write-settings-manifest` | **kept** until the parity check (JH-T142), then `Exe = 'JobHunt.Electron.exe'` and the manifest step runs `resources\backend\JobHunt.UiHost.exe --write-settings-manifest` (JH-T144). `.agent/publish.json` is `kind: electron` with `beside` the WPF project, so a redeploy ships both apps (JH-T137) |
| `--write-settings-manifest` switch | `JobHunt.App/App.xaml.cs:27`, `:67-74` | install step: imports preferences into Vault, writes the manifest, exits | **kept** by the UiHost (standard section 6: headless switches move to the UiHost) |
| MindAttic.Vault settings tab | `JobHunt.Core/Settings/JobHuntSettings.cs:11,18` (`[SettingsApp("JobHunt")]`), `MindAttic.Vault/MindAttic.Vault.Ecosystem.Tests/Ecosystem.cs:26` | app id `JobHunt`; the panel's `openVault` calls `VaultSettings.Open(AppId)` | **kept**: the UiHost reads the same settings and opens the same tab |
| MindAttic.Vault app-scoped keys | `MindAttic.Vault/MindAttic.Vault/Credentials/KeyImporter.cs:55` (`["jobhunt"] = "JobHunt"`), `JobHunt.Core/Llm/ByokKeys.cs:18` | app id `JobHunt` | **kept**: Core code, unchanged by the port |
| MindAttic.Log | `JobHunt.App/AppLogging.cs:19`, `App.xaml.cs:30` | application `JobHunt.App` in `VaultPaths.LoggingDbPath` | **kept** as the application name for history; the UiHost logs under `JobHunt` per the standard, so MindAttic.Log.Reader shows two entries until WPF is deleted |
| MindAttic.Media.Capture tray | `MindAttic.Media.Capture/src/MindAttic.Media.Capture.Tray/MindAtticApps.cs:58,75` | any exe under `R:\Apps` | **kept**: the Electron exe deploys to `R:\Apps\JobHunt\` too |
| AutoWebNav Live Observation | `JobHunt.App/MainWindow.xaml.cs:71` (`new LiveObservation("JobHunt")`), `:102` (window title `JobHunt - PID: <n>`), `:127-137` (CDP ports 9366 panel, 9367 boards); `Auto.WebNav/AutoWebNav.WebView2/LiveObservation.cs:46-59`, `Auto.WebNav/tools/awn-observe.mjs` | an instance file in `%LocalAppData%\MindAttic\AutoWebNav\instances` naming the app, PID and CDP ports | **kept**: the UiHost registers app `JobHunt` with its own PID and the panes `panel` and `board`, both on the app's one DevTools port (`ElectronBoardViews.cs`), and the window keeps `window.__awnObserve` (`LiveObservation.tsx`). The window title stays `JobHunt` (JH-T149) |
| AutoWebNav Spectator recording | `JobHunt.App/MainWindow.xaml.cs:76` (`new SessionRecording("JobHunt")`), `Auto.WebNav/AutoWebNav.WebView2/SessionRecording.cs:10,56` | `JobHunt-session-<timestamp>.autowebnav-recording.json` in Downloads | **kept**: `BoardSessionRecording.cs` in the UiHost writes it, same name, place and format, and keeps less ("The session recording" below; JH-T149) |
| Repo tools | `tools/verify-ui.mjs:27,35,51`, `tools/verify-hunt.mjs:22-23,91`, `tools/inspect-board.mjs:6,21` | spawn `JobHunt.App.exe`, attach CDP on 9366/9367, find the page by `jobhunt.local`, click panel ids | **repointed** in this repo: spawn `JobHunt.Electron.exe --remote-debugging-port`, find the page by `app://jobhunt/` (Parity feature; Playwright e2e specs replace them) |
| WebView2 user data | `JobHunt.Core/Data/JobHuntPaths.cs:30-31` (`WebView2\user-<id>`, `PanelWebView2`) | per-applicant board sign-ins | **kept** for the WPF app until it is deleted; Electron uses one session partition per applicant and board (`persist:jobhunt-<applicantId>-<board>`), so applicants sign in to each board once more |

Not found anywhere: other command-line switches, named pipes, mutexes (WPF allows several windows; Electron adds the
kit's single-instance lock), an `x://` protocol, app-bus source names, MindAttic.Scheduler jobs, Orchestrator or
Launcher references to the exe. No **shim** is needed: no compiled binary names `JobHunt.App.exe`.

### Ids a tour or test names

The panel is already HTML, so its ids carry over as they are (`JobHunt.App/wwwroot/panel.html`).

| Named by | Element | Kept as |
|---|---|---|
| TourGroup `tab-requirements`, `tab-jobs`, `tab-applications`; `tools/verify-ui.mjs` `#tab-applicant`, `#tab-jobs` | panel tab buttons (`panel.html:22-26`) | same ids |
| TourGroup `LinkedIn`, `Indeed` | board tab buttons by text (`MainWindow.xaml.cs:274-297`, `Content = b.DisplayName`) | kit buttons with those accessible names; ids `board-tab-<boardId>` added |
| `tools/verify-ui.mjs` `#user-picker`, `#user-add`, `#applicant-save`, `#applicant-title`, `#toast-alert` | panel (`panel.html:15-16,34,44,130`) | same ids |
| `tools/verify-ui.mjs` `#acct-email-<boardId>` | built by `applicant.js` | same ids |

Other panel ids that stay: `user-edit`, `user-delete`, `tab-settings`, `view-*`, `import-profile`, `export-profile`,
`applicant-sections`, `applicant-dirty`, `applicant-discard`, `requirements-*`, `hunt-status`, `select-all`,
`jobs-count`, `job-list`, `jobs-empty`, `job-detail`, `show-dry-runs`, `application-rows`, `applications-empty`,
`vault-status`, `open-vault`, `export-backup`, `import-backup`, `deleted-users`, `toast`.

The native `x:Name`s (`PanelColumn`, `Panel`, `BoardTabs`, `BoardAddressBar`, `BoardHost`, `BoardPlaceholder`,
`HuntButton`, `StatusText`, `ApplyButton`, `DryRunBadge`) are named by no tour, test or doc; they become DOM ids
`board-tabs`, `board-address`, `board-host`, `hunt-button`, `status-text`, `apply-button`, `dry-run-badge`, and the
command bar keeps the accessible names `Hunt now`, `Status`, `Apply to selected jobs` and the Alt+H / Alt+A keys.

## Keys, messages and window state (JH-T134)

- **Alt+H, Alt+A** click Hunt now / Stop hunt and Apply (`CommandBar.tsx`): nothing when the button is disabled or
  still working, or under a dialog, and a held key clicks once. They don't fire while a board page has the focus. WPF
  has no window-wide binding either, only the two buttons' access keys (`MainWindow.xaml`).
- **Escape** takes the message (toast) away, except under a dialog, where it is the dialog's. An info message also goes
  after 6 s; an error stays.
- **F11 / F10** open the panel's / shown board's developer tools in an unpackaged (dev) build only (`main/devTools.ts`, a
  `before-input-event` handler: the application menu is the renderer's Help menu).
- **Window state:** the kit keeps the window's place, size and maximised state in `userData/window-state.json`.

## Windows and views

| File | Lines | Notes |
|---|---|---|
| `JobHunt.App/MainWindow.xaml` | 92 | title `JobHunt` (code sets `JobHunt - PID: <n>`), `Width="1600" Height="1000" MinWidth="1000" MinHeight="600"`, centred; panel column 680 (460-1100) + 6 px splitter + board area; command bar row |
| `JobHunt.App/MainWindow.xaml.cs` | 979 | message dispatch, board panes, hunt, sign-in, import/export; moves to `JobHuntSession` in Core (JH-T105 stories) |
| `JobHunt.App/App.xaml` | 11 | merges the Components WPF theme only |
| `JobHunt.App/App.xaml.cs` | 92 | DI, logging, migration, `--write-settings-manifest`; moves to the UiHost |
| `JobHunt.App/wwwroot/panel.html` | 136 | five tabs: Applicant, Requirements, Jobs, Applications, Settings |
| `JobHunt.App/wwwroot/panel.js` | 361 | tabs, users, jobs, applications, settings, message receive |
| `JobHunt.App/wwwroot/applicant.js` | 342 | applicant profile form and board accounts |
| `JobHunt.App/wwwroot/forms.js` | 230 | form helpers |
| `JobHunt.App/wwwroot/requirements.js` | 91 | requirements form and search preview |
| `JobHunt.App/wwwroot/panel.css` | 204 | own styles; moves to the kit's CSS class contract and tokens |

No other windows: the only dialogs are `MessageBox`es (unhandled error, database failure, set-aside database in
`App.xaml.cs`; the Apply placeholder at `MainWindow.xaml.cs:931-937`) and the file pickers behind import/export; they
become the main requests `shell.confirm`, `shell.inform` and `shell.pickFile`, which main answers with native dialogs.

`createApp({ window: { width: 1600, height: 1000, minWidth: 1000, minHeight: 600 } })`, title `JobHunt`.
F11 (panel) and F10 (board) open dev tools in Debug only (`MainWindow.xaml.cs:111-118`).

## Beside the WPF app (JH-T137)

- **Links:** `registerProtocol: false`, so starting the Electron app doesn't make it Windows' handler for `jobhunt://`. The
  WPF app registers none either; the switch to Electron as the default decides it (JH-T144).
- **Both open:** the WPF app has no single-instance lock and no host, so the Electron app starts its own UiHost, takes a
  free DevTools port when the WPF boards have 9367, and shares the database and settings with it.

## DevTools port (JH-T148)

The UiHost drives the board views over Chromium's DevTools port (CDP), so `JobHunt.Electron` **has the port open for the
whole run**: Chromium can only open it at startup, not per board or per hunt.

- **Port:** 9367 (the WPF board panes' port), or a free one when another program has it (`src/main/debugPort.ts`).
  A `--remote-debugging-port` on the command line wins, except `0` (Playwright's Electron launcher passes it): main
  puts a free port in its place, because it can't learn which one Chromium would pick. A tour opens none: its boards are
  shown but not driven.
- **Reach:** bound to 127.0.0.1 only. `--remote-allow-origins` is never set, so Chromium refuses a WebSocket from a web
  page (403). It has no password: any program running on this computer can reach the board pages, signed in as the
  applicant, and the app's own page. The WPF app is as open: 9366 (panel) and 9367 (boards), also unauthenticated, on
  127.0.0.1 and for as long as it runs (`Auto.WebNav/AutoWebNav.WebView2/LiveObservation.cs`).
- **Which page:** `board.open` answers with the view's target id and the port, and `ElectronBoardViews` attaches to that
  id only, never by address or by "the first page": two applicants can have the same board open. When the port or the
  target isn't there, the board fails to start and a toast says why. A view that closes itself is opened again by
  `board.open` and attached to by its new id.
- **Cookies:** `board.hasCookie` answers whether the view holds the board's session cookie; the value stays in main.

### Live Observation (JH-T149)

`node tools/awn-observe.mjs status jobhunt` (Auto.WebNav) reports the hunt, the best fits and selection counts, and every
message and hunt report since the window loaded. The UiHost asks main for the port (`board.url`) each time main connects; a tour has none
and isn't listed. Two limits are awn-observe's own: for the `board` pane it reads the live page, so it prints that page's
whole address, title and buttons, sign-in pages included; and with both boards open it can't tell which one `board` is and
says so.

### The session recording (JH-T149)

AutoWebNav's `SessionRecording` picks its page by address and needs the WebView2 package, so the UiHost has its own over
the same recorder script, step builder and file format, attached by target id. It goes to Downloads, or to
`JOBHUNT_RECORDINGS_DIR` when that is set. It binds to each page without `Runtime.enable`, which a site can detect.

| | WPF | Electron |
|---|---|---|
| Cookies, page contents | never | never |
| Password fields | masked | masked |
| Sign-in and checkpoint pages, messages, profiles | recorded | only the address's first part (`/checkpoint`) |
| Other sites (Google's sign-in, an employer's form) | recorded | only that the page went to that site |
| Addresses of job pages | whole | without query and fragment |
| Typed text on job pages | recorded | masked, except the two job search boxes: LinkedIn's title and location boxes, Indeed's `q` and `l` |
| Choices (lists, radio buttons, checkboxes) | recorded | that one was made, not which |
| Files picked | the file's name | that one was picked |
| Buttons and links clicked, field labels | recorded | the page's words, without e-mail addresses, links, numbers of four digits or more, and document names |

A hunt opens its searches by address, so their keywords aren't in the recording; the hunt log has them. A button or a
label can still hold a name the page put there.

## Panel to host messages (become contract calls)

The panel posts `{ action, ... }` with `window.chrome.webview.postMessage` (`panel.js:15`); `MainWindow.OnPanelMessage`
(`MainWindow.xaml.cs:339-490`) dispatches them. Any handler that throws becomes a toast; that becomes the call's
JSON-RPC error, which carries the reason when the person can do something about it (`JobHuntMethods.DoAsync`).

| `action` | Sent from | Payload | Contract |
|---|---|---|---|
| `ready` | `panel.js:360` | none | dropped: the renderer reads the state paths on connect; the UiHost watches Vault settings from start |
| `switchUser` | `panel.js:87` | `id` | `jobhunt.users.switch` |
| `saveProfile` | `panel.js:119` | `profile` | `jobhunt.profile.save` |
| `deleteUser` / `restoreUser` | `panel.js:104` / `:70` | `id` | `jobhunt.users.delete` / `jobhunt.users.restore` |
| `saveBoardPassword` / `forgetBoardPassword` | `applicant.js:302` / `:305` | `boardId`, `password` | `jobhunt.boards.savePassword` / `jobhunt.boards.forgetPassword` |
| `openSignIn` / `signInNow` | `applicant.js:277` / `:307` | `boardId` | `jobhunt.boards.openSignIn` / `jobhunt.boards.signIn` (the UiHost asks main `board.show`) |
| `saveSearch` / `previewSearch` | `panel.js:132` / `:146` | `search` | `jobhunt.search.save` / `jobhunt.search.preview` |
| `saveAndHunt` / `stopHunt` | `panel.js:139` / `:136` | `search` | `jobhunt.hunt.start` (saves first) / `jobhunt.hunt.stop` |
| `select` | `panel.js:190` | `userId`, `jobIds` | `jobhunt.jobs.select` |
| `openPosting` | `panel.js:213`, `requirements.js:83` | `url` (board host only) | `jobhunt.boards.openPosting` |
| `openDocument` | `panel.js:239` | `path` (inside the documents root only) | `jobhunt.documents.open` (UiHost opens only a document it listed, inside the root, and asks main `shell.openPath`) |
| `openVault` | `panel.js:274` | none | `jobhunt.settings.openVault` |
| `exportProfile` / `importProfile` | `panel.js:127` / `:126` | none | `jobhunt.profile.export` / `jobhunt.profile.import` (main `shell.pickFile`) |
| `exportBackup` / `importBackup` | `panel.js:275` / `:276` | none | `jobhunt.backup.export` / `jobhunt.backup.import` |
| native Hunt button | `MainWindow.xaml.cs:830` | none | `jobhunt.hunt.start` / `jobhunt.hunt.stop` |
| native Apply button | `MainWindow.xaml.cs:931` | none | `jobhunt.apply.start` (still the placeholder message until the apply engine lands) |
| native board tab | `MainWindow.xaml.cs:289-294` | board id | `jobhunt.boards.show` |

## Host to panel messages (become state and events)

`PostAsync` sends `{ type, ... }` (`MainWindow.xaml.cs:509-515`); `JH.receive` (`panel.js:299-318`) handles them.

| `type` | Pushed by | Becomes |
|---|---|---|
| `users` | `PushUsersAsync` (`:554`) | state path `jobhunt.users` (`activeId`, list incl. deleted) |
| `profile` | `PushProfileAsync` (`:596`) | state path `jobhunt.profile` |
| `boardStatus` | `:574`, `:604` | state path `jobhunt.boards` (`signedIn` per board, active board id) |
| `search` | `:662`, `:679` | state path `jobhunt.search` (`search`, `preview`) |
| `jobs` | `PushJobsAsync` (`:705`) | state path `jobhunt.jobs` |
| `applications` | `PushApplicationLogAsync` (`:709-722`) | state path `jobhunt.applications` |
| `settings` | `PushSettingsAsync` (`:726-740`) | state path `jobhunt.settings` (`settings`, `providers`), patched when the Vault file changes; drives the dry-run badge |
| `hunt` | `:853`, `:889`, `:894`, `:905` | state path `jobhunt.hunt` (`running`, `message`, counts) |
| `toast` | `ToastAsync` (`:515`) | event `jobhunt.toast` (shown by `HostNotices`; one message at a time, as in the panel) |
| native `StatusText`, Apply count | `MainWindow.xaml.cs:702`, `:893`, `:904`, `:920-926` | state path `jobhunt.status` (`text`, `selectedCount`) |

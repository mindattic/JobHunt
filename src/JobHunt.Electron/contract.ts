import { defineContract, t } from "@mindattic/electron-bridge/contract";
import {
  applicationsSnapshot,
  boardStatusSnapshot,
  huntSnapshot,
  jobsSnapshot,
  profileSnapshot,
  searchPreview,
  searchProfile,
  searchSnapshot,
  settingsSnapshot,
  statusSnapshot,
  userProfile,
  usersSnapshot,
} from "./contract.core.g";

/** The answer of a method that has nothing to return. */
const done = t.object({}).named("Done");

const userId = t.object({ id: t.integer().describe("An applicant's id.") }).named("UserIdParams");
const boardId = t.object({ boardId: t.string().describe("A job board's id, e.g. linkedin.") }).named("BoardIdParams");
const optionalBoardId = t.object({
  boardId: t.optional(t.string().describe("A job board's id; left out means the board being shown.")),
}).named("OptionalBoardIdParams");

/**
 * A request to Electron. The Bridge protocol has no host-to-client call, so the UiHost publishes the event with a
 * fresh id and is answered through jobhunt.main.reply with that id (JH-T110; M.COMP-T716 replaces this). Main answers
 * board.*, shell.openExternal and shell.openPath; the renderer answers the ones that ask the person: shell.pickFile
 * (FilePicker), shell.confirm and shell.inform (ShellDialogs).
 */
const mainRequest = <P extends ReturnType<typeof t.object>>(params: P) =>
  t.object({ id: t.string().describe("Echoed back in jobhunt.main.reply."), params });

const fileFilter = t.object({ name: t.string(), extensions: t.array(t.string()) }).named("FileFilter");

/**
 * The one contract both sides are typed by: the renderer's host hooks and JobHunt.UiHost's methods. Each method
 * replaces a panel message or native button of the WPF app (docs/ELECTRON-PORT.md); a failed action is the call's
 * error, with the reason when the person can do something about it. What the session has to tell the person comes as
 * jobhunt.toast. Profiles and requirements are
 * JobHunt.Core's own shapes, generated into contract.core.g.ts by tools/contract-schemas.cs.
 */
export default defineContract({
  name: "JobHunt",
  namespace: "JobHunt.Contract",
  methods: {
    "jobhunt.users.switch": { params: userId, result: done, description: "Makes the applicant the active one." },
    "jobhunt.users.delete": { params: userId, result: done, description: "Hides the applicant; Settings can restore them." },
    "jobhunt.users.restore": { params: userId, result: done, description: "Brings a deleted applicant back." },
    "jobhunt.profile.save": {
      params: t.object({ profile: userProfile }),
      result: done,
      description: "Saves the active applicant's profile.",
    },
    "jobhunt.profile.export": { params: t.object({}), result: done, description: "Saves the profile to a file the person picks." },
    "jobhunt.profile.import": { params: t.object({}), result: done, description: "Reads a profile from a file the person picks." },

    "jobhunt.boards.show": { params: boardId, result: done, description: "Shows the board's view for the active applicant." },
    "jobhunt.boards.savePassword": {
      params: t.object({ boardId: t.string(), password: t.string() }),
      result: done,
      description: "Keeps the board password, encrypted outside the database.",
    },
    "jobhunt.boards.forgetPassword": { params: boardId, result: done, description: "Deletes the saved board password." },
    "jobhunt.boards.openSignIn": { params: optionalBoardId, result: done, description: "Shows the board's sign-in page." },
    "jobhunt.boards.signIn": { params: optionalBoardId, result: done, description: "Signs in with the saved password now." },
    "jobhunt.boards.openPosting": {
      params: t.object({ url: t.string() }),
      result: done,
      description: "Shows a job posting in the board view.",
    },
    "jobhunt.boards.navigated": {
      params: t.object({
        userId: t.integer(),
        boardId: t.string(),
        url: t.string(),
        loaded: t.boolean().describe("True once the page has finished loading; false when the view has just moved to it."),
      }),
      result: done,
      description: "Main tells the UiHost that an applicant's board view moved to another page, or finished loading one.",
    },

    "jobhunt.search.save": {
      params: t.object({ search: searchProfile }),
      result: done,
      description: "Saves the active applicant's job requirements.",
    },
    "jobhunt.search.preview": {
      params: t.object({ search: searchProfile }),
      result: done,
      description: "Saves the requirements and shows the first keyword's search in the board view.",
    },
    "jobhunt.search.previewUrls": {
      params: t.object({ search: searchProfile }),
      result: t.object({ preview: t.array(searchPreview) }),
      description: "The board search each keyword of these requirements would run. Saves nothing and leaves the board view alone.",
    },
    "jobhunt.hunt.start": {
      params: t.object({ search: t.optional(searchProfile) }),
      result: done,
      description: "Starts a hunt. With requirements, saves them first (Save & hunt); without, the Hunt button.",
    },
    "jobhunt.hunt.stop": { params: t.object({}), result: done, description: "Stops the running hunt." },

    "jobhunt.jobs.select": {
      params: t.object({
        userId: t.optional(t.integer().describe("The applicant the jobs belong to; left out means the active one.")),
        jobIds: t.array(t.integer()).describe("Every job selected to apply to; the rest are unselected."),
      }),
      result: done,
      description: "Sets which best fits are selected to apply to.",
    },
    "jobhunt.documents.open": {
      params: t.object({ path: t.string() }),
      result: done,
      description: "Opens a tailored resume or cover letter; only one the best fits or applications list.",
    },
    "jobhunt.apply.start": { params: t.object({}), result: done, description: "Applies to the selected jobs." },

    "jobhunt.settings.save": {
      params: t.object({
        selectedLlmProvider: t.optional(t.string().describe("The id of the AI provider tried first, e.g. claude.")),
        dryRun: t.optional(t.boolean()),
        dailyApplyCap: t.optional(t.integer().describe("Real applications per day, 1 to 200.")),
        preflightQuestionScan: t.optional(t.boolean()),
      }),
      result: done,
      description: "Saves the settings given and keeps the rest.",
    },
    "jobhunt.settings.openVault": { params: t.object({}), result: done, description: "Opens JobHunt's tab in MindAttic Vault." },
    "jobhunt.backup.export": { params: t.object({}), result: done, description: "Writes a backup to a file the person picks." },
    "jobhunt.backup.import": { params: t.object({}), result: done, description: "Restores a backup the person picks." },

    "jobhunt.main.ready": {
      params: t.object({
        debugPort: t.optional(t.number().describe("The DevTools port on 127.0.0.1; absent in a tour, which has none.")),
      }),
      result: done,
      description:
        "Main can host board views now, or replaced one that closed; the UiHost shows the active applicant's and attaches to it again.",
    },
    "jobhunt.main.reply": {
      params: t.object({
        id: t.string().describe("The id of the request answered."),
        result: t.optional(
          t
            .object({
              url: t.optional(t.string().describe("board.open and board.url: the page the view is on; left out when none is shown.")),
              path: t.optional(t.string().describe("shell.pickFile: the file picked; left out when cancelled.")),
              ok: t.optional(
                t.boolean().describe("shell.confirm: whether the person agreed. board.hasCookie: whether the view holds the cookie."),
              ),
              targetId: t.optional(t.string().describe("board.open: the view's DevTools target id, the only one to attach to.")),
              debugPort: t.optional(
                t.integer().describe("board.open: the DevTools port on 127.0.0.1; left out in a tour, which opens none."),
              ),
            })
            .named("MainReplyResult"),
        ),
        error: t.optional(t.string().describe("Why it couldn't be done.")),
      }),
      result: t.object({ handled: t.boolean().describe("False when nothing waited for this id.") }),
      description: "Electron's answer to one of the UiHost's requests (the events board.* and shell.*).",
    },
  },
  state: {
    "jobhunt.users": usersSnapshot,
    "jobhunt.profile": profileSnapshot,
    "jobhunt.boards": boardStatusSnapshot,
    "jobhunt.search": searchSnapshot,
    "jobhunt.jobs": jobsSnapshot,
    "jobhunt.applications": applicationsSnapshot,
    "jobhunt.settings": settingsSnapshot,
    "jobhunt.hunt": huntSnapshot,
    "jobhunt.status": statusSnapshot,
  },
  events: {
    "jobhunt.toast": t.object({ text: t.string(), error: t.boolean() }),

    "board.open": mainRequest(
      t
        .object({
          userId: t.integer(),
          boardId: t.string(),
          homeUrl: t.string(),
          declutterScript: t.string().describe("Script the view runs on each page to hide the board's clutter."),
        })
        .named("BoardOpenRequest"),
    ),
    "board.close": mainRequest(t.object({}).named("BoardCloseRequest")),
    "board.show": mainRequest(t.object({ url: t.string() }).named("BoardShowRequest")),
    "board.url": mainRequest(t.object({}).named("BoardUrlRequest")),
    "board.hasCookie": mainRequest(t.object({ url: t.string(), name: t.string() }).named("BoardHasCookieRequest")),
    "shell.pickFile": mainRequest(
      t
        .object({
          mode: t.enum(["open", "save"]),
          title: t.string(),
          fileName: t.optional(t.string().describe("Save only: the name offered.")),
          filters: t.array(fileFilter),
        })
        .named("PickFileRequest"),
    ),
    "shell.openExternal": mainRequest(t.object({ url: t.string() }).named("OpenExternalRequest")),
    "shell.openPath": mainRequest(t.object({ path: t.string() }).named("OpenPathRequest")),
    "shell.confirm": mainRequest(t.object({ title: t.string(), message: t.string() }).named("ConfirmRequest")),
    "shell.inform": mainRequest(t.object({ title: t.string(), message: t.string() }).named("InformRequest")),
  },
});

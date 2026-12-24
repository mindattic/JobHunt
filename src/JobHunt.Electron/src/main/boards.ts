import { BridgeClient, BridgeConnection, BridgeEvents } from "@mindattic/electron-bridge";
import type { EventOf, ParamsOf } from "@mindattic/electron-bridge/contract";
import { loopbackEndpoint } from "@mindattic/electron-bridge/main";
import { withPageAddresses, type BackendSupervisor, type BrowserOptions, type MindAtticApp } from "@mindattic/electron-main";
import { app, type WebContents } from "electron";
import type contract from "../../contract";
import { BOARD_BROWSER, boardInstance } from "../boardView";
import { debugPort } from "./debugPort";
import { openExternal, openPath } from "./shellOpen";
import { isRefused, isTestRun } from "./testRun";

type Contract = typeof contract;
type BoardOpenRequest = EventOf<Contract, "board.open">["params"];
type BoardHasCookieRequest = EventOf<Contract, "board.hasCookie">["params"];
type Reply = NonNullable<ParamsOf<Contract, "jobhunt.main.reply">["result"]>;
type MainRequest =
  | "board.open"
  | "board.close"
  | "board.show"
  | "board.url"
  | "board.hasCookie"
  | "shell.openExternal"
  | "shell.openPath";

/** The UiHost gives a board request 30 s, and board.open 3 minutes (MainRequestOptions); main answers before that. */
const CLOSE_TIMEOUT_MS = 10_000;
/** The renderer places a view once it has loaded and drawn, which can take far longer than usual on a busy PC. */
const PLACE_TIMEOUT_MS = 2 * 60 * 1000;
const SLOW_PLACE_MS = 10_000;
const HOME_TIMEOUT_MS = 15_000;
/** Showing the boards can sign the applicant in, which waits for the board's pages. */
const READY_TIMEOUT_MS = 5 * 60 * 1000;

/** One view per applicant and board, each with sign-ins of its own that outlive the app. */
export const boardBrowser: BrowserOptions = {
  partition: (instance) => `persist:jobhunt-${instance}`,
  // A new window would escape automation, and a page's dialog would block every script behind it.
  popups: "pane",
  dialogs: "accept",
};

// A failed load names the whole address in its message, and a search's query says what and where the applicant is
// looking, so addresses are cut before the text is logged or sent to the UiHost.
const messageOf = (error: unknown): string => withPageAddresses(error instanceof Error ? error.message : String(error));

/**
 * Answers the UiHost's board.* requests, and shell.openExternal and shell.openPath. The renderer's BoardArea places the
 * active applicant's view, which the kit then makes; main hides the board's clutter in it, opens the board's home page
 * and reports where it goes. Returns what gives the page of the view being shown.
 */
export function hostBoards(kit: MindAtticApp, backend: BackendSupervisor): () => WebContents | undefined {
  const log = kit.logger.forCategory("boards");
  const ready = (): void => {
    let params: ParamsOf<Contract, "jobhunt.main.ready"> = {};
    try {
      const port = debugPort();
      if (port !== undefined) params = { debugPort: port };
    } catch {
      // A port that can't be used: board.open says so, and the person is told.
    }
    connection.call("jobhunt.main.ready", params, { timeoutMs: READY_TIMEOUT_MS }).catch((error: unknown) => {
      log("warn", `The UiHost couldn't show the boards: ${messageOf(error)}`);
    });
  };
  const boards = new BoardViews(
    kit,
    log,
    (moved) => {
      connection.call("jobhunt.boards.navigated", moved).catch((error: unknown) => {
        log("warn", `The UiHost wasn't told of a page: ${messageOf(error)}`);
      });
    },
    ready,
  );

  const client = new BridgeClient({
    transport: async () => {
      await backend.refresh();
      return loopbackEndpoint(backend.target)();
    },
    token: backend.token,
    client: "electron-main",
    role: "electron",
  });
  const connection = new BridgeConnection(client, { retryUnauthorizedOnce: true });
  const events = new BridgeEvents(client);

  const answer = <E extends MainRequest>(
    name: E,
    run: (params: EventOf<Contract, E>["params"]) => Promise<Reply> | Reply,
  ) => {
    events.on<EventOf<Contract, E>>(name, ({ id, params }) => {
      const reply = async (): Promise<void> => {
        let answered: ParamsOf<Contract, "jobhunt.main.reply">;
        try {
          answered = { id, result: await run(params) };
        } catch (error) {
          log("warn", `${name} failed: ${messageOf(error)}`);
          answered = { id, error: messageOf(error) };
        }
        await connection.call("jobhunt.main.reply", answered);
      };
      reply().catch((error: unknown) => {
        log("warn", `${name} wasn't answered: ${messageOf(error)}`);
      });
    });
  };
  answer("board.open", async (request) => {
    const contents = await boards.open(request);
    const port = debugPort();
    return {
      url: contents.getURL() || request.homeUrl,
      targetId: contents.getOrCreateDevToolsTargetId(),
      ...(port === undefined ? {} : { debugPort: port }),
    };
  });
  answer("board.close", async () => {
    await boards.close();
    return {};
  });
  answer("board.show", ({ url }) => {
    boards.show(url);
    return {};
  });
  answer("board.url", () => {
    const url = boards.url;
    return url === undefined ? {} : { url };
  });
  answer("board.hasCookie", async (request) => ({ ok: await boards.hasCookie(request) }));
  answer("shell.openExternal", async ({ url }) => {
    await openExternal(url);
    return {};
  });
  answer("shell.openPath", async ({ path }) => {
    await openPath(path);
    return {};
  });

  // Every new connection may be a restarted UiHost, which knows of no view yet.
  connection.status.subscribe(({ state }) => {
    if (state === "open") ready();
  });
  app.on("will-quit", () => {
    connection.stop();
  });
  void connection.start();
  return () => boards.current();
}

type Log = ReturnType<MindAtticApp["logger"]["forCategory"]>;

class BoardViews {
  /** The views main has set up, by instance; they stay open while their applicant is the active one. */
  readonly #views = new Map<string, WebContents>();
  readonly #opening = new Map<string, Promise<WebContents>>();
  #shown: string | undefined;

  constructor(
    private readonly kit: MindAtticApp,
    private readonly log: Log,
    private readonly navigated: (moved: ParamsOf<Contract, "jobhunt.boards.navigated">) => void,
    /** A view that closed itself has a new page, which the UiHost has yet to attach to. */
    private readonly replaced: () => void,
  ) {}

  /** The page of the view being shown; undefined when none is. */
  get url(): string | undefined {
    return this.current()?.getURL();
  }

  /** True when the view being shown holds a live cookie; its value never leaves main. */
  async hasCookie({ url, name }: BoardHasCookieRequest): Promise<boolean> {
    const contents = this.current();
    if (!contents) return false;
    const cookies = await contents.session.cookies.get({ url, name });
    return cookies.some((cookie) => cookie.value !== "");
  }

  /** Shows the applicant's view of the board, on the board's home page the first time, and returns its page. */
  async open(request: BoardOpenRequest): Promise<WebContents> {
    const instance = boardInstance(request.userId, request.boardId);
    this.#shown = instance;
    // Asked again while it opens (a replaced view, a reconnected UiHost): one set-up, one answer.
    const opening = this.#opening.get(instance);
    if (opening) return opening;
    const open = this.#views.get(instance);
    if (open) return open;

    const started = this.#start(instance, request).finally(() => this.#opening.delete(instance));
    this.#opening.set(instance, started);
    return started;
  }

  async #start(instance: string, request: BoardOpenRequest): Promise<WebContents> {
    const contents = await this.#placed(instance);
    this.#views.set(instance, contents);
    contents.once("destroyed", () => {
      if (this.#views.get(instance) === contents) this.#views.delete(instance);
      // close() clears #shown first, so a page that closed itself gets a new view on the board's home page.
      if (this.#shown !== instance || !this.kit.mainWindow) return;
      this.open(request).then(this.replaced, (error: unknown) => {
        this.log("warn", `${request.boardId}: its view didn't open again: ${messageOf(error)}`);
      });
    });
    // In a test run no real board site is asked for anything, by a link, a redirect or a popup either.
    if (isTestRun()) {
      contents.session.webRequest.onBeforeRequest((details, callback) => {
        callback({ cancel: isRefused(details.url) });
      });
    }
    this.#report(contents, request);
    await this.#declutter(contents, request);
    // A failed load is shown in the view, and a slow page goes on loading there.
    await Promise.race([contents.loadURL(request.homeUrl).catch(() => undefined), delay(HOME_TIMEOUT_MS)]);
    if (contents.isDestroyed()) throw new Error("The board view closed while it was opening.");
    return contents;
  }

  /** Ends every view, so the next applicant never meets the last one's; their sign-ins stay on disk. */
  async close(): Promise<void> {
    this.#shown = undefined;
    const ended = [...this.#views.values()].map(
      (contents) =>
        new Promise<void>((resolve) => {
          contents.once("destroyed", () => {
            resolve();
          });
          contents.close();
        }),
    );
    await Promise.race([Promise.all(ended), delay(CLOSE_TIMEOUT_MS)]);
  }

  show(url: string): void {
    const contents = this.current();
    if (!contents) throw new Error("No board view is open.");
    if (!/^https?:\/\//i.test(url)) throw new Error("A board view opens http(s) addresses only.");
    // The view shows a failed load itself.
    contents.loadURL(url).catch(() => undefined);
  }

  /** The view being shown; undefined when none is. */
  current(): WebContents | undefined {
    return this.#shown === undefined ? undefined : this.#views.get(this.#shown);
  }

  /** The view once the renderer has placed it. */
  async #placed(instance: string): Promise<WebContents> {
    const started = Date.now();
    let slow = false;
    for (;;) {
      const contents = this.kit.browsers.get(BOARD_BROWSER, instance);
      if (contents && !contents.isDestroyed()) return contents;
      if (this.#shown !== instance) throw new Error("Another board view was asked for first.");
      if (!this.kit.mainWindow) throw new Error("The window closed before it made room for the board view.");
      const waited = Date.now() - started;
      if (waited > PLACE_TIMEOUT_MS) throw new Error("The window didn't make room for the board view.");
      if (waited > SLOW_PLACE_MS && !slow) {
        slow = true;
        this.log("info", "Still waiting for the window to make room for the board view.");
      }
      await delay(50);
    }
  }

  #report(contents: WebContents, { userId, boardId }: BoardOpenRequest): void {
    contents.on("did-navigate", (_event, url) => {
      this.navigated({ userId, boardId, url, loaded: false });
    });
    contents.on("did-navigate-in-page", (_event, url, isMainFrame) => {
      if (isMainFrame) this.navigated({ userId, boardId, url, loaded: false });
    });
    contents.on("did-finish-load", () => {
      this.navigated({ userId, boardId, url: contents.getURL(), loaded: true });
    });
  }

  /** Runs the board's clean-up script on every page before the page's own; the kit's dialog handling holds the debugger. */
  async #declutter(contents: WebContents, { boardId, declutterScript }: BoardOpenRequest): Promise<void> {
    if (!declutterScript) return;
    try {
      await contents.debugger.sendCommand("Page.addScriptToEvaluateOnNewDocument", { source: declutterScript });
    } catch (error) {
      this.log("warn", `${boardId}: its clutter can't be hidden: ${messageOf(error)}`);
    }
  }
}

function delay(ms: number): Promise<void> {
  return new Promise((resolve) => {
    setTimeout(resolve, ms);
  });
}

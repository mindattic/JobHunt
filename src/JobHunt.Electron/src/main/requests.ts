/** What the UiHost asks main for and what main answers; JobHunt.UiHost/MainMessages.cs has the same shapes. */
export interface BoardOpenRequest {
  readonly userId: number;
  readonly boardId: string;
  readonly homeUrl: string;
  /** Script the view runs on each page to hide the board's clutter. */
  readonly declutterScript: string;
}

export interface BoardShowRequest {
  readonly url: string;
}

export interface BoardHasCookieRequest {
  readonly url: string;
  readonly name: string;
}

export interface PickFileRequest {
  readonly mode: "open" | "save";
  readonly title: string;
  readonly filters: { name: string; extensions: string[] }[];
  /** Save only: the name offered. */
  readonly fileName?: string;
}

export interface OpenExternalRequest {
  readonly url: string;
}

export interface OpenPathRequest {
  readonly path: string;
}

/** shell.confirm and shell.inform. */
export interface MessageRequest {
  readonly title: string;
  readonly message: string;
}

export interface MainAnswer {
  /** board.open and board.url: the page the view is on; left out when none is shown. */
  readonly url?: string;
  /** shell.pickFile: the file picked; left out when cancelled. */
  readonly path?: string;
  /** shell.confirm: whether the person agreed. board.hasCookie: whether the view holds the cookie. */
  readonly ok?: boolean;
  /** board.open: the view's DevTools target id, the only one to attach to. */
  readonly targetId?: string;
  /** board.open and board.url: the DevTools port on 127.0.0.1; left out in a tour, which opens none. */
  readonly debugPort?: number;
}

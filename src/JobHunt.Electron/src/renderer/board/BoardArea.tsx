import { useEffect, useRef, useState, type ReactNode } from "react";
import type { BrowserState } from "@mindattic/electron-bridge";
import {
  AddressBar,
  EmbeddedBrowser,
  TabStrip,
  type AddressBarAction,
  type EmbeddedBrowserHandle,
} from "@mindattic/electron-react";
import { BOARD_BROWSER, boardInstance } from "../../boardView";
import { host } from "../host";
import { useErrorToast } from "../pages/applicant/useErrorToast";

/** Showing a board can sign the applicant in, which waits for the board's pages. */
const WAIT_FOR_BOARD = { timeoutMs: 5 * 60 * 1000 };

/** The job boards beside the panel (MainWindow.xaml's BoardTabs, BoardAddressBar and BoardHost). */
export function BoardArea() {
  const users = host.useHostState("jobhunt.users");
  const boards = host.useHostState("jobhunt.profile")?.boards ?? [];
  const boardId = host.useHostState("jobhunt.boards")?.boardId;
  const hunting = host.useHostState("jobhunt.hunt")?.running === true;
  const showBoard = host.useHostCall("jobhunt.boards.show", WAIT_FOR_BOARD);
  useErrorToast(showBoard.error, "The board didn't open.");

  const view = useRef<EmbeddedBrowserHandle>(null);
  const [latest, setLatest] = useState<BrowserState>();
  const [closes, setCloses] = useState(0);

  const userId = users?.activeId ?? undefined;
  const instance = userId === undefined || !boardId ? undefined : boardInstance(userId, boardId);
  const page = latest?.instance === instance && !latest?.closed ? latest : undefined;
  const boardName = boards.find((board) => board.id === boardId)?.name ?? "Job board";
  const lockedReason = hunting ? "The hunt is using this page. Stop it first." : undefined;

  const onStateChange = (state: BrowserState) => {
    setLatest(state);
    // Main closes the views of a UiHost that restarted, then opens them again: a new view has to be there for it.
    if (state.closed) setCloses((count) => count + 1);
  };

  const onAction = (action: AddressBarAction) => {
    const current = view.current;
    if (!current) return;
    // The address is there to read: the panel and the hunt choose the pages. Stop is only offered while loading.
    if (action === "back" || action === "forward" || action === "reload") current[action]().catch(() => undefined);
  };

  return (
    <div className="jobhunt-board">
      <TabStrip
        id="board-tabs"
        label="Job boards"
        items={boards.map(({ id, name }) => ({ key: id, id: `board-tab-${id}`, label: name }))}
        selectedKey={boardId ?? ""}
        onSelectedKeyChange={(key) => void showBoard.call({ boardId: key })}
      />
      <ReadOnlyFields disabled={!page}>
        <AddressBar
          id="board-address"
          label="Board address"
          url={page && page.url !== "about:blank" ? page.url : ""}
          canGoBack={page?.canGoBack}
          canGoForward={page?.canGoForward}
          lockedReason={lockedReason}
          onAction={onAction}
        />
      </ReadOnlyFields>
      <div id="board-host" className="jobhunt-board__host">
        {instance === undefined ? (
          <p className="jobhunt-board__placeholder">
            Add an applicant on the left. LinkedIn opens here, signed in as them.
          </p>
        ) : (
          <EmbeddedBrowser
            key={`${instance}/${String(closes)}`}
            handle={view}
            name={BOARD_BROWSER}
            instance={instance}
            label={boardName}
            addressBar={false}
            lockedReason={lockedReason}
            onStateChange={onStateChange}
          />
        )}
      </div>
    </div>
  );
}

/** Text fields inside can be read, selected and copied but not changed; `disabled` turns their buttons off too. */
function ReadOnlyFields({ disabled, children }: { readonly disabled: boolean; readonly children: ReactNode }) {
  const fields = useRef<HTMLFieldSetElement>(null);
  useEffect(() => {
    const element = fields.current;
    if (!element) return;
    // The native event: React's onBeforeInput doesn't cover deleting.
    const refuse = (event: Event) => {
      event.preventDefault();
    };
    element.addEventListener("beforeinput", refuse);
    return () => {
      element.removeEventListener("beforeinput", refuse);
    };
  }, []);
  return (
    <fieldset ref={fields} disabled={disabled} className="jobhunt-board__address">
      {children}
    </fieldset>
  );
}

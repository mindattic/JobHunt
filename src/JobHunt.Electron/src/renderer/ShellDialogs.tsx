import { useState } from "react";
import type { EventOf } from "@mindattic/electron-bridge/contract";
import { Dialog } from "@mindattic/electron-react";
import type contract from "../../contract";
import { ConfirmDialog } from "./ConfirmDialog";
import { host } from "./host";
import { useErrorToast } from "./pages/applicant/useErrorToast";

type Asked =
  | { readonly kind: "confirm"; readonly request: EventOf<typeof contract, "shell.confirm"> }
  | { readonly kind: "inform"; readonly request: EventOf<typeof contract, "shell.inform"> };

/**
 * Answers the UiHost's shell.confirm (backup import, applicant delete) and shell.inform (Apply), one at a time in
 * order; the UiHost goes on only once the person has. Mount it once: every mounted copy would ask again.
 */
export function ShellDialogs() {
  const reply = host.useHostCall("jobhunt.main.reply");
  useErrorToast(reply.error, "JobHunt didn't get your answer.");
  const [waiting, setWaiting] = useState<readonly Asked[]>([]);

  host.useHostEvent("shell.confirm", (request) => {
    setWaiting((asked) => [...asked, { kind: "confirm", request }]);
  });
  host.useHostEvent("shell.inform", (request) => {
    setWaiting((asked) => [...asked, { kind: "inform", request }]);
  });

  const first = waiting[0];
  if (!first) return null;

  const { id, params } = first.request;
  const answer = (ok: boolean) => {
    setWaiting((asked) => asked.filter(({ request }) => request.id !== id));
    void reply.call({ id, result: { ok } });
  };

  if (first.kind === "inform") {
    return (
      <Dialog
        key={id}
        open
        title={params.title}
        onResult={() => {
          answer(true);
        }}
      >
        <p className="ma-dialog__message">{params.message}</p>
      </Dialog>
    );
  }
  return (
    <ConfirmDialog
      key={id}
      title={params.title}
      message={params.message}
      confirmLabel={params.title}
      onAnswer={answer}
    />
  );
}

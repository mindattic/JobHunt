import { useState } from "react";
import type { EventOf } from "@mindattic/electron-bridge/contract";
import { toast } from "@mindattic/electron-react";
import type contract from "../../contract";
import { ConfirmDialog } from "./ConfirmDialog";
import { host } from "./host";

type ConfirmRequest = EventOf<typeof contract, "shell.confirm">;

/**
 * Answers the UiHost's shell.confirm (backup import, applicant delete), which does nothing until the person agrees.
 * Mount it once: every mounted copy would ask again.
 */
export function ShellConfirm() {
  const reply = host.useHostCall("jobhunt.main.reply");
  const [requests, setRequests] = useState<readonly ConfirmRequest[]>([]);

  host.useHostEvent("shell.confirm", (request) => {
    setRequests((waiting) => [...waiting, request]);
  });

  const request = requests[0];
  if (!request) return null;

  const answer = async (ok: boolean) => {
    setRequests((waiting) => waiting.filter(({ id }) => id !== request.id));
    try {
      await reply.call({ id: request.id, result: { ok } });
    } catch (error) {
      toast({
        kind: "error",
        message: `JobHunt didn't get your answer. ${error instanceof Error ? error.message : String(error)}`,
      });
    }
  };

  const { title, message } = request.params;
  return (
    <ConfirmDialog
      key={request.id}
      title={title}
      message={message}
      confirmLabel={title}
      onAnswer={(ok) => void answer(ok)}
    />
  );
}

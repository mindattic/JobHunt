import { dismissToast, toast } from "@mindattic/electron-react";

const ID = "jobhunt-notice";
let latest = 0;

/**
 * Shows JobHunt's message, as the WPF panel's toast: there is one at a time, so a new message replaces the last, and
 * an error stays until then. Returns what clearNotice takes.
 */
export function showNotice(text: string, error = false): number {
  toast({
    id: ID,
    kind: error ? "error" : "info",
    message: <span id={error ? "toast-alert" : "toast"}>{text}</span>,
    duration: error ? 0 : 6000,
  });
  return ++latest;
}

/** Takes the message away, unless a later one has replaced it. */
export function clearNotice(notice: number): void {
  if (notice === latest) dismissToast(ID);
}

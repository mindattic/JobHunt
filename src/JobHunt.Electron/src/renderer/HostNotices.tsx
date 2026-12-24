import { dismissToast, useShortcut } from "@mindattic/electron-react";
import { dialogOpen } from "./dialogOpen";
import { host } from "./host";
import { showNotice } from "./notice";

/**
 * Shows what the UiHost tells the person (jobhunt.toast), and Escape takes the message away from anywhere in the
 * window; under a dialog, Escape is the dialog's alone. Mount it once.
 */
export function HostNotices() {
  host.useHostEvent("jobhunt.toast", ({ text, error }) => {
    showNotice(text, error);
  });
  useShortcut(
    "Escape",
    () => {
      if (!dialogOpen()) dismissToast();
    },
    { allowInInputs: true, preventDefault: false },
  );
  return null;
}

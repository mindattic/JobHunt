import { host } from "./host";
import { showNotice } from "./notice";

/** Shows what the UiHost tells the person (jobhunt.toast). Mount it once. */
export function HostNotices() {
  host.useHostEvent("jobhunt.toast", ({ text, error }) => {
    showNotice(text, error);
  });
  return null;
}

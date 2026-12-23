import { useEffect, useRef } from "react";
import { host } from "../../host";

/**
 * Calls `show` when a hunt ends with new best fits. The host keeps that last report, so only a hunt seen running
 * counts: a reload long after it ended leaves the tab where it is.
 */
export function useShowBestFits(show: () => void) {
  const hunt = host.useHostState("jobhunt.hunt");
  const running = useRef(false);

  useEffect(() => {
    if (!hunt) return;
    if (running.current && !hunt.running && hunt.showBestFits) show();
    running.current = hunt.running;
  }, [hunt, show]);
}

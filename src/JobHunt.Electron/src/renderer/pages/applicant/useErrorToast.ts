import { useEffect, useRef } from "react";
import { clearNotice, showNotice } from "../../notice";

/** Shows a host call's failure once, as "`what` <reason>", until the call is made again or another message comes. */
export function useErrorToast(error: { readonly message: string } | undefined, what: string) {
  const shown = useRef<number>(undefined);
  useEffect(() => {
    if (error) {
      shown.current = showNotice(`${what} ${error.message}`, true);
    } else if (shown.current !== undefined) {
      clearNotice(shown.current);
      shown.current = undefined;
    }
  }, [error, what]);
}

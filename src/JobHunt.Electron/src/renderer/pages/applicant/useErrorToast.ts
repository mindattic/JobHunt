import { useEffect } from "react";
import { toast } from "@mindattic/electron-react";

/** Shows a host call's failure once, as "`what` <reason>". */
export function useErrorToast(error: { readonly message: string } | undefined, what: string) {
  useEffect(() => {
    if (error) toast({ kind: "error", message: `${what} ${error.message}` });
  }, [error, what]);
}

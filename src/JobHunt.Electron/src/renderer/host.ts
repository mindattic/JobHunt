import { createHostHooks } from "@mindattic/electron-react";
import contract from "../../contract";

/** The contract's typed hooks: host.useHostState, host.useHostCall, host.useHostEvent. */
export const host = createHostHooks(contract);

/** For a call that answers only once the person has dealt with a dialog, or a hunt has ended: a day, not the default 30 s. */
export const WAIT_FOR_PERSON = { timeoutMs: 24 * 60 * 60 * 1000 };

import { useRef, useState } from "react";
import type { Infer } from "@mindattic/electron-bridge/contract";
import type { jobsSnapshot } from "../../../../contract.core.g";
import { host } from "../../host";
import { useErrorToast } from "../applicant/useErrorToast";

type Jobs = Infer<typeof jobsSnapshot>;
export type JobCard = Jobs["jobs"][number];

export const jobKey = (job: JobCard) => String(job.id);

interface Selection {
  readonly snapshot: Jobs | undefined;
  /** The applicant the jobs belong to, so a late call never changes another applicant's selection. */
  readonly userId: number | undefined;
  readonly selected: ReadonlySet<string>;
  /** What the host last took; a failed call goes back to it. */
  readonly saved: ReadonlySet<string>;
}

function startFrom(snapshot: Jobs | undefined, userId: number | undefined): Selection {
  const selected = new Set(snapshot?.jobs.filter((job) => job.selectedForApply).map(jobKey));
  return { snapshot, userId, selected, saved: selected };
}

/**
 * The best fits and which of them Apply (n) covers. The ticks change at once and are sent to the host in order; each
 * new list from the host starts them over from its own selection.
 */
export function useApplySelection() {
  const snapshot = host.useHostState("jobhunt.jobs");
  // The host publishes the applicants before their jobs, so this is the applicant a new list belongs to.
  const userId = host.useHostState("jobhunt.users")?.activeId ?? undefined;
  const { call: select, error } = host.useHostCall("jobhunt.jobs.select");
  useErrorToast(error, "The selection wasn't saved.");

  const [state, setState] = useState(() => startFrom(snapshot, userId));
  if (state.snapshot !== snapshot) setState(startFrom(snapshot, userId));

  const queue = useRef(Promise.resolve());
  const latest = useRef(0);

  const setSelected = (selected: ReadonlySet<string>) => {
    const mine = ++latest.current;
    const jobIds = (snapshot?.jobs ?? []).filter((job) => selected.has(jobKey(job))).map((job) => job.id);
    const params = state.userId === undefined ? { jobIds } : { userId: state.userId, jobIds };
    setState((now) => ({ ...now, selected }));
    queue.current = queue.current.then(async () => {
      const taken = (await select(params)) !== undefined;
      const newest = mine === latest.current;
      setState((now) => {
        if (now.snapshot !== snapshot) return now;
        if (taken) return { ...now, saved: selected };
        return newest ? { ...now, selected: now.saved } : now;
      });
    });
  };

  return { loaded: snapshot !== undefined, jobs: snapshot?.jobs ?? [], selected: state.selected, setSelected };
}

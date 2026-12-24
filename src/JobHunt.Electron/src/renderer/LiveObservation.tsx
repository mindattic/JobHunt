import { useEffect, useRef } from "react";
import { host } from "./host";

declare global {
  interface Window {
    /** What AutoWebNav's `awn-observe status jobhunt` reports for the panel. */
    __awnObserve?: () => { running: boolean; summary: string; log: readonly string[] };
  }
}

const LOG_LINES = 500;

/** The app's own account of itself for Live Observation, as panel.js's `window.__awnObserve`: whether a hunt runs, and
 * every message and hunt report since the page loaded. Mount it once. */
export function LiveObservation() {
  const users = host.useHostState("jobhunt.users");
  const jobs = host.useHostState("jobhunt.jobs")?.jobs.length ?? 0;
  const selected = host.useHostState("jobhunt.status")?.selectedCount ?? 0;
  const hunt = host.useHostState("jobhunt.hunt");
  const running = hunt?.running ?? false;
  const message = hunt?.message;
  const log = useRef<string[]>([]);

  const note = (text: string): void => {
    log.current.push(`${new Date().toTimeString().slice(0, 8)} ${text}`);
    if (log.current.length > LOG_LINES) log.current.shift();
  };
  host.useHostEvent("jobhunt.toast", ({ text, error }) => {
    note((error ? "⚠ " : "") + text);
  });
  useEffect(() => {
    if (message) note(message);
  }, [message]);

  useEffect(() => {
    const user = users?.users.find(({ id }) => id === users.activeId);
    const summary = `${user?.displayName ?? "no applicant"} · ${String(jobs)} best fits · ${String(selected)} selected`;
    window.__awnObserve = () => ({ running, summary, log: [...log.current] });
    return () => {
      delete window.__awnObserve;
    };
  }, [users, jobs, selected, running]);
  return null;
}

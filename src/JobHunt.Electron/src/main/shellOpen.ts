import { isAbsolute } from "node:path";
import { shell } from "electron";
import { isRefused } from "./testRun";

const WEB_PROTOCOLS: ReadonlySet<string> = new Set(["https:", "http:"]);

/** Opens a web page in the default browser; any other kind of address could start a program, so it is refused. */
export async function openExternal(url: string): Promise<void> {
  const target = URL.canParse(url) ? new URL(url) : undefined;
  if (!target || !WEB_PROTOCOLS.has(target.protocol)) throw new Error("JobHunt opens http and https addresses only.");
  if (isRefused(target.href)) throw new Error(`This is a test run, so JobHunt won't open ${target.hostname}.`);
  await shell.openExternal(target.href);
}

/**
 * Opens a file in whatever handles it. `path` comes from the UiHost, which takes it from its own records and checks
 * that it is in the documents folder; the page has no way to ask main for this.
 */
export async function openPath(path: string): Promise<void> {
  if (!isAbsolute(path)) throw new Error("JobHunt opens a file by its full path only.");
  const problem = await shell.openPath(path);
  if (problem) throw new Error(problem);
}

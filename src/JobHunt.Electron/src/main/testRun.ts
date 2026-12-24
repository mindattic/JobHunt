/**
 * The UiHost's safety net (BoardSites, JobBoardRegistry.Refusal), for what only main sees: a page's own links, redirects
 * and requests. With either board's address overridden, no real board site is opened.
 */
const BOARDS = [
  ["JOBHUNT_LINKEDIN_BASE_URL", "https://www.linkedin.com"],
  ["JOBHUNT_INDEED_BASE_URL", "https://www.indeed.com"],
] as const;
const REAL_DOMAINS = ["indeed.com", "linkedin.com", "lnkd.in"];

export function isTestRun(): boolean {
  return BOARDS.some(([name, real]) => {
    const set = process.env[name]?.replace(/\/+$/, "").toLowerCase();
    return set !== undefined && set.trim() !== "" && set !== real;
  });
}

/** True for an address on a real board's site during a test run. */
export function isRefused(url: string): boolean {
  if (!isTestRun() || !URL.canParse(url)) return false;
  const host = new URL(url).hostname.replace(/\.$/, "");
  return REAL_DOMAINS.some((domain) => host === domain || host.endsWith(`.${domain}`));
}

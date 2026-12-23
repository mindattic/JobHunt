import { Badge, Button } from "@mindattic/electron-react";
import { host, WAIT_FOR_PERSON } from "../host";
import { useErrorToast } from "./applicant/useErrorToast";

/** The command bar under both panes (MainWindow.xaml): Hunt now, the status line, the dry-run badge and Apply. */
export function CommandBar() {
  const status = host.useHostState("jobhunt.status");
  const startHunt = host.useHostCall("jobhunt.hunt.start", WAIT_FOR_PERSON);
  const stopHunt = host.useHostCall("jobhunt.hunt.stop");
  const apply = host.useHostCall("jobhunt.apply.start", WAIT_FOR_PERSON);
  useErrorToast(startHunt.error, "The hunt didn't start.");
  useErrorToast(stopHunt.error, "The hunt didn't stop.");
  useErrorToast(apply.error, "Apply didn't start.");
  const hunting = status?.hunting ?? false;
  const selected = status?.selectedCount ?? 0;

  return (
    <footer className="jobhunt-command-bar">
      <Button
        id="hunt-button"
        accessKey="h"
        aria-label={hunting ? "Stop hunt" : "Hunt now"}
        title="Search LinkedIn with this applicant's job requirements (Alt+H)."
        disabled={!status?.canHunt}
        // The start answers only when the hunt ends, and meanwhile this button stops it.
        busy={(startHunt.loading && !hunting) || stopHunt.loading}
        onClick={() => void (hunting ? stopHunt.call({}) : startHunt.call({}))}
      >
        {hunting ? "Stop hunt" : "Hunt now"}
      </Button>
      <span id="status-text" className="jobhunt-command-bar__status" role="status" aria-live="polite">
        {status ? status.text : "Starting..."}
      </span>
      {status?.dryRun && (
        <Badge
          id="dry-run-badge"
          kind="warn"
          aria-label="Dry run is on: applications stop before the final submit"
          title="Dry run: every application stops just before the final submit. Turn it off in Settings."
        >
          DRY RUN
        </Badge>
      )}
      <Button
        id="apply-button"
        variant="primary"
        accessKey="a"
        aria-label="Apply to selected jobs"
        disabled={selected === 0}
        busy={apply.loading}
        onClick={() => void apply.call({})}
      >
        Apply ({selected})
      </Button>
    </footer>
  );
}

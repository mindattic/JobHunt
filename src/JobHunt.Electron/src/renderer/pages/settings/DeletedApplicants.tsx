import { useState } from "react";
import type { SettingsContribution } from "@mindattic/electron-shell";
import { Button } from "@mindattic/electron-react";
import { ConfirmDialog } from "../../ConfirmDialog";
import { host } from "../../host";
import { useErrorToast } from "../applicant/useErrorToast";

/** The applicants deleting has hidden, each with Restore. Nothing here deletes for good; JobHunt has no such action. */
function DeletedApplicantsList() {
  const deleted = host.useHostState("jobhunt.users")?.deleted;
  const hunting = host.useHostState("jobhunt.status")?.hunting ?? false;
  const restore = host.useHostCall("jobhunt.users.restore");
  useErrorToast(restore.error, "The applicant wasn't restored.");
  const [askingId, setAskingId] = useState<number | null>(null);
  const asking = deleted?.find(({ id }) => id === askingId);

  if (!deleted) return <p className="jobhunt-help">Loading applicants...</p>;

  return (
    <>
      {deleted.length === 0 ? (
        <p id="deleted-users" className="jobhunt-help">
          None.
        </p>
      ) : (
        <ul id="deleted-users" className="jobhunt-rows">
          {deleted.map(({ id, displayName }) => (
            <li key={id}>
              <span>{displayName}</span>
              <Button
                size="sm"
                aria-label={`Restore ${displayName}`}
                disabled={hunting || restore.loading}
                onClick={() => {
                  setAskingId(id);
                }}
              >
                Restore
              </Button>
            </li>
          ))}
        </ul>
      )}
      {asking && (
        <ConfirmDialog
          title="Restore applicant"
          message={`Restore ${asking.displayName}?\n\nTheir profile, job requirements, jobs and application history show again. No other applicant is changed or replaced.`}
          confirmLabel="Restore applicant"
          onAnswer={(agreed) => {
            setAskingId(null);
            if (agreed) void restore.call({ id: asking.id });
          }}
        />
      )}
    </>
  );
}

/** The "Deleted applicants" section, after Backup & restore. */
export const deletedApplicants: SettingsContribution = {
  id: "deleted-applicants",
  title: "Deleted applicants",
  description: "Deleting an applicant hides them. Their data stays until you restore them.",
  order: -1800,
  component: DeletedApplicantsList,
};

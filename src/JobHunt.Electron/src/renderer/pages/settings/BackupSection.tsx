import type { SettingsContribution } from "@mindattic/electron-shell";
import { Button } from "@mindattic/electron-react";
import { host, WAIT_FOR_PERSON } from "../../host";
import { useErrorToast } from "../applicant/useErrorToast";

/**
 * Export and import of everything JobHunt holds. The UiHost asks for the file (shell.pickFile) and, once it has read a
 * backup, whether to replace everything (shell.confirm); main shows both.
 */
function BackupFields() {
  const hunting = host.useHostState("jobhunt.status")?.hunting ?? false;
  const exportBackup = host.useHostCall("jobhunt.backup.export", WAIT_FOR_PERSON);
  const importBackup = host.useHostCall("jobhunt.backup.import", WAIT_FOR_PERSON);
  useErrorToast(exportBackup.error, "The backup wasn't exported.");
  useErrorToast(importBackup.error, "The backup wasn't imported.");

  return (
    <div className="jobhunt-toolbar">
      <Button id="export-backup" busy={exportBackup.loading} onClick={() => void exportBackup.call({})}>
        Export everything…
      </Button>
      <Button
        id="import-backup"
        disabled={hunting}
        busy={importBackup.loading}
        onClick={() => void importBackup.call({})}
      >
        Import a backup…
      </Button>
    </div>
  );
}

/** The "Backup & restore" section, after Settings & API keys. */
export const backupSection: SettingsContribution = {
  id: "backup",
  title: "Backup & restore",
  description:
    "Everything JobHunt knows in one .jobhunt-backup.json file: every applicant, their requirements, jobs, and applications with their history. Importing one replaces what's here. API keys and job-site passwords are never included.",
  order: -1900,
  component: BackupFields,
};

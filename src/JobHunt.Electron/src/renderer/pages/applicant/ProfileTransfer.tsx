import { Button } from "@mindattic/electron-react";
import { host } from "../../host";
import { useErrorToast } from "./useErrorToast";

/** The calls answer only once the person has dealt with the file dialog, so they get a day, not the default 30 s. */
const WAIT_FOR_PERSON = { timeoutMs: 24 * 60 * 60 * 1000 };

export interface ProfileTransferProps {
  /** Whether there is a saved applicant to export. */
  readonly canExport: boolean;
  readonly hunting: boolean;
  /** Asks about unsaved edits, which showing the imported applicant drops; false keeps them. */
  readonly confirmDiscard: () => Promise<boolean>;
}

/** Import and export of one applicant; the UiHost asks for the file through shell.pickFile (FilePicker). */
export function ProfileTransfer({ canExport, hunting, confirmDiscard }: ProfileTransferProps) {
  const importProfile = host.useHostCall("jobhunt.profile.import", WAIT_FOR_PERSON);
  const exportProfile = host.useHostCall("jobhunt.profile.export", WAIT_FOR_PERSON);
  useErrorToast(importProfile.error, "The applicant wasn't imported.");
  useErrorToast(exportProfile.error, "The applicant wasn't exported.");

  const onImport = async () => {
    if (await confirmDiscard()) await importProfile.call({});
  };

  return (
    <>
      <Button id="import-profile" disabled={hunting} busy={importProfile.loading} onClick={() => void onImport()}>
        Import applicant…
      </Button>
      <Button id="export-profile" disabled={!canExport} busy={exportProfile.loading} onClick={() => void exportProfile.call({})}>
        Export this applicant…
      </Button>
    </>
  );
}

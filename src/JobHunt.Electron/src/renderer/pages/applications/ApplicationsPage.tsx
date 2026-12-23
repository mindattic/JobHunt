import { useState } from "react";
import type { Infer } from "@mindattic/electron-bridge/contract";
import { Badge, Button, Checkbox, EmptyState } from "@mindattic/electron-react";
import { DataGrid, type DataGridColumn } from "@mindattic/electron-react/rich";
import type { applicationEntry, applicationOutcome } from "../../../../contract.core.g";
import { host, WAIT_FOR_PERSON } from "../../host";
import { useErrorToast } from "../applicant/useErrorToast";

type Application = Infer<typeof applicationEntry>;

const OUTCOMES: Record<Infer<typeof applicationOutcome>, string> = {
  submitted: "Submitted",
  viewed: "Viewed",
  inReview: "In review",
  interviewing: "Interviewing",
  offer: "Offer",
  accepted: "Accepted",
  rejected: "Rejected",
  withdrawn: "Withdrawn",
  noResponse: "No response",
  closed: "Closed",
};

const COLUMNS: readonly DataGridColumn<Application>[] = [
  {
    key: "appliedAt",
    header: "Date",
    type: "date",
    format: (value) => new Date(value as string).toLocaleDateString(),
    width: 100,
  },
  { key: "title", header: "Job", value: (row) => row.job.title, width: 210 },
  { key: "company", header: "Company", value: (row) => row.job.company, width: 140 },
  { key: "outcome", header: "Status", value: (row) => OUTCOMES[row.outcome], width: 110 },
  {
    key: "kind",
    header: "Kind",
    value: (row) => (row.isDryRun ? "Dry run" : ""),
    render: (row) => row.isDryRun && <Badge kind="warn">DRY RUN</Badge>,
    width: 90,
  },
];

const rowKey = (row: Application) => String(row.id);

/** The Applications tab (panel.html #view-applications): every application sent and every dry run, newest first. */
export function ApplicationsPage() {
  const snapshot = host.useHostState("jobhunt.applications");
  const hunting = host.useHostState("jobhunt.status")?.hunting ?? false;
  const { call: openPosting, error: postingError } = host.useHostCall("jobhunt.boards.openPosting");
  const { call: openDocument, error: documentError } = host.useHostCall("jobhunt.documents.open", WAIT_FOR_PERSON);
  useErrorToast(postingError, "The posting didn't open.");
  useErrorToast(documentError, "The document didn't open.");

  const [showDryRuns, setShowDryRuns] = useState(true);
  const [selectedKeys, setSelectedKeys] = useState<ReadonlySet<string>>(new Set());

  const all = snapshot?.applications ?? [];
  const rows = showDryRuns ? all : all.filter((row) => !row.isDryRun);
  const selected = rows.find((row) => selectedKeys.has(rowKey(row)));

  const showPosting = (row: Application) => {
    if (row.job.url && !hunting) void openPosting({ url: row.job.url });
  };
  const documentTitle = (exists: boolean | undefined) =>
    exists === false ? "No file for this application" : undefined;

  return (
    <section id="view-applications" className="jobhunt-view jobhunt-applications">
      <Checkbox id="show-dry-runs" checked={showDryRuns} onCheckedChange={setShowDryRuns}>
        Show dry runs
      </Checkbox>

      {rows.length > 0 && (
        <>
          <DataGrid
            id="application-rows"
            className="jobhunt-applications__grid"
            label="Applications"
            rows={rows}
            columns={COLUMNS}
            rowKey={rowKey}
            defaultSort={{ key: "appliedAt", direction: "desc" }}
            selectionMode="single"
            selectedKeys={selectedKeys}
            onSelectionChange={setSelectedKeys}
            onActivate={showPosting}
            persistKey="jobhunt.applicationsGrid"
            emptyText="No application matches the filters."
          />
          <div className="jobhunt-toolbar">
            <span id="application-selected" className="jobhunt-toolbar__grow" role="status">
              {selected
                ? `${selected.job.title} at ${selected.job.company}`
                : "Select an application to open its posting or documents."}
            </span>
            <Button
              id="application-posting"
              disabled={!selected?.job.url || hunting}
              title={hunting ? "Stop the hunt first" : undefined}
              onClick={() => {
                if (selected) showPosting(selected);
              }}
            >
              Open posting
            </Button>
            <Button
              id="application-resume"
              disabled={!selected?.resumeExists}
              title={documentTitle(selected?.resumeExists)}
              onClick={() => {
                if (selected) void openDocument({ path: selected.resumePath });
              }}
            >
              Open résumé
            </Button>
            <Button
              id="application-cover-letter"
              disabled={!selected?.coverLetterExists}
              title={documentTitle(selected?.coverLetterExists)}
              onClick={() => {
                if (selected) void openDocument({ path: selected.coverLetterPath });
              }}
            >
              Open cover letter
            </Button>
          </div>
        </>
      )}
      {snapshot && rows.length === 0 && (
        <EmptyState
          id="applications-empty"
          compact
          title={all.length > 0 ? "Only dry runs so far" : "Nothing applied to yet."}
          description={all.length > 0 ? "Check Show dry runs to see them." : undefined}
        />
      )}
    </section>
  );
}

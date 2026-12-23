import { useEffect, useRef, useState, type KeyboardEvent, type MouseEvent } from "react";
import {
  Badge,
  Button,
  Checkbox,
  EmptyState,
  ListView,
  ProgressBar,
  type ListRowState,
} from "@mindattic/electron-react";
import { host, WAIT_FOR_PERSON } from "../../host";
import { useErrorToast } from "../applicant/useErrorToast";
import { jobKey, useApplySelection, type JobCard } from "./useApplySelection";

const WORKPLACES: Record<JobCard["workplace"], string> = {
  unknown: "",
  remote: "Remote",
  hybrid: "Hybrid",
  onSite: "On-site",
};

const EMPLOYMENT_TYPES: Record<JobCard["employmentType"], string> = {
  unknown: "",
  fullTime: "Full-time",
  partTime: "Part-time",
  contract: "Contract",
  contractToHire: "Contract-to-hire",
  temporary: "Temporary",
  internship: "Internship",
};

const ROW_REASONS = 3;
/** A row's height before it is measured. */
const ROW_ESTIMATE = 92;

const jobLabel = (job: JobCard) => `${job.title} at ${job.company}`;

const scoreKind = (score: number | null) => (score === null || score < 60 ? "neutral" : score >= 80 ? "good" : "info");

/** Why the job fits, shortest form: its highlights, or before it has any, what earned most of its score. */
function reasons(job: JobCard): string[] {
  if (job.highlights.length > 0) return job.highlights.slice(0, ROW_REASONS);
  return job.breakdown
    .filter((part) => part.earned > 0 && part.earned >= part.weight / 2)
    .sort((a, b) => b.earned - a.earned)
    .slice(0, ROW_REASONS)
    .map((part) => (part.detail ? `${part.criterion}: ${part.detail}` : part.criterion));
}

/**
 * What the click or key about to reach the list means for the ticks. They are what Apply (n) sends, so moving through
 * the list leaves them alone: only the box, Space, Ctrl, Shift and Ctrl+A change them.
 */
type Gesture = "browse" | "toggle" | "select";

function clickGesture(event: MouseEvent): Gesture {
  if (event.ctrlKey || event.metaKey || event.shiftKey) return "select";
  return event.target instanceof Element && event.target.closest(".jobhunt-fit__tick") ? "toggle" : "browse";
}

function keyGesture(event: KeyboardEvent): Gesture {
  if (event.ctrlKey || event.metaKey) return "select";
  if (event.key === " ") return event.shiftKey ? "select" : "toggle";
  // Shift with a letter is typeahead; with a named key (arrows, Home, PageDown) it extends the range.
  return event.shiftKey && event.key.length > 1 ? "select" : "browse";
}

interface JobRowProps {
  readonly job: JobCard;
  readonly row: ListRowState;
  readonly onCurrent: (key: string) => void;
}

function JobRow({ job, row, onCurrent }: JobRowProps) {
  const key = jobKey(job);
  useEffect(() => {
    if (row.active) onCurrent(key);
  }, [row.active, key, onCurrent]);

  const facts = [WORKPLACES[job.workplace], EMPLOYMENT_TYPES[job.employmentType], job.duration, job.salary].filter(
    Boolean,
  );
  const why = reasons(job);
  return (
    <div className="jobhunt-fit">
      {/* The row itself says whether it is selected, so the box is only its picture and click target. */}
      <span
        className="jobhunt-fit__tick"
        aria-hidden="true"
        onDoubleClick={(event) => {
          event.stopPropagation();
        }}
      >
        <Checkbox checked={row.selected} readOnly tabIndex={-1} />
      </span>
      <Badge
        kind={scoreKind(job.score)}
        aria-label={job.score === null ? "Not scored" : `Fit score ${String(job.score)}`}
      >
        {job.score ?? "–"}
      </Badge>
      <div className="jobhunt-fit__text">
        <strong>{job.title}</strong>
        <div className="jobhunt-fit__muted">{[job.company, job.location, ...facts].filter(Boolean).join(" · ")}</div>
        {why.length > 0 && <div>{why.join(" · ")}</div>}
      </div>
      {job.redFlags.length > 0 && (
        <Badge kind="warn">
          {job.redFlags.length === 1 ? "1 red flag" : `${String(job.redFlags.length)} red flags`}
        </Badge>
      )}
    </div>
  );
}

/** What the job is and why it scored what it did (panel.html #job-detail). */
function JobDetail({ job }: { readonly job: JobCard }) {
  return (
    <article id="job-detail" className="jobhunt-fit-detail" aria-label={jobLabel(job)} tabIndex={0}>
      <h3>What this job actually is</h3>
      <p>{job.plainDescription || "Not summarized yet."}</p>
      {job.highlights.length > 0 && (
        <ul>
          {job.highlights.map((text, i) => (
            <li key={i}>{text}</li>
          ))}
        </ul>
      )}
      {job.redFlags.length > 0 && (
        <>
          <h3>Red flags</h3>
          <ul>
            {job.redFlags.map((text, i) => (
              <li key={i}>{text}</li>
            ))}
          </ul>
        </>
      )}
      {job.breakdown.length > 0 && (
        <>
          <h3>{job.score === null ? "Score breakdown" : `Why it scored ${String(job.score)}`}</h3>
          <div className="jobhunt-fit-detail__scores">
            {job.breakdown.map((part, i) => (
              <ProgressBar
                key={i}
                label={part.criterion}
                value={part.weight > 0 ? Math.round((100 * part.earned) / part.weight) : 0}
                before={part.criterion}
                after={part.detail}
              />
            ))}
          </div>
        </>
      )}
    </article>
  );
}

/** The Best Fits tab (panel.html #view-jobs): the hunt's best jobs, best first, and which of them to apply to. */
export function BestFitsPage() {
  const { loaded, jobs, selected, setSelected } = useApplySelection();
  const huntMessage = host.useHostState("jobhunt.hunt")?.message;
  const hunting = host.useHostState("jobhunt.status")?.hunting ?? false;
  const { call: openPosting, error: postingError } = host.useHostCall("jobhunt.boards.openPosting");
  const { call: openDocument, error: documentError } = host.useHostCall("jobhunt.documents.open", WAIT_FOR_PERSON);
  useErrorToast(postingError, "The posting didn't open.");
  useErrorToast(documentError, "The document didn't open.");

  const [currentKey, setCurrentKey] = useState<string>();
  const gesture = useRef<Gesture>("browse");

  const current = jobs.find((job) => jobKey(job) === currentKey);
  const count = jobs.filter((job) => selected.has(jobKey(job))).length;

  const changeSelection = (keys: ReadonlySet<string>) => {
    if (gesture.current === "browse") return;
    if (gesture.current === "select") {
      setSelected(keys);
      return;
    }
    // A plain click or Space reports just its own row.
    const next = new Set(selected);
    for (const key of keys) {
      if (!next.delete(key)) next.add(key);
    }
    setSelected(next);
  };
  const showPosting = (job: JobCard) => {
    if (job.url && !hunting) void openPosting({ url: job.url });
  };
  const documentTitle = (exists: boolean | undefined) => (exists === false ? "Not generated yet" : undefined);

  return (
    <section id="view-jobs" className="jobhunt-view jobhunt-fits">
      {huntMessage && (
        <p id="hunt-status" className="jobhunt-help" role="status">
          {huntMessage}
        </p>
      )}
      {jobs.length > 0 && (
        <>
          <div className="jobhunt-toolbar">
            <Checkbox
              id="select-all"
              checked={count === jobs.length}
              indeterminate={count > 0 && count < jobs.length}
              onCheckedChange={(checked) => {
                setSelected(new Set(checked ? jobs.map(jobKey) : []));
              }}
            >
              Select all
            </Checkbox>
            <span id="jobs-count" className="jobhunt-fit__muted">
              {count} of {jobs.length} selected
            </span>
          </div>
          <ListView
            id="job-list"
            className="jobhunt-fits__list"
            label="Best-fit jobs"
            items={jobs}
            getKey={jobKey}
            getLabel={jobLabel}
            renderItem={(job, row) => <JobRow job={job} row={row} onCurrent={setCurrentKey} />}
            rowHeight={ROW_ESTIMATE}
            measureRows
            selectionMode="multiple"
            selectedKeys={selected}
            onSelectionChange={changeSelection}
            onClickCapture={(event) => {
              gesture.current = clickGesture(event);
            }}
            onKeyDown={(event) => {
              gesture.current = keyGesture(event);
            }}
            onActivate={showPosting}
          />
          {current && <JobDetail key={current.id} job={current} />}
          <div className="jobhunt-toolbar">
            <span id="job-current" className="jobhunt-toolbar__grow" role="status">
              {current ? jobLabel(current) : "Click a job to open its posting or documents."}
            </span>
            <Button
              id="job-posting"
              disabled={!current?.url || hunting}
              title={hunting ? "Stop the hunt first" : undefined}
              onClick={() => {
                if (current) showPosting(current);
              }}
            >
              Open posting
            </Button>
            <Button
              id="job-resume"
              disabled={!current?.resumeExists}
              title={documentTitle(current?.resumeExists)}
              onClick={() => {
                if (current) void openDocument({ path: current.resumePath });
              }}
            >
              Open résumé
            </Button>
            <Button
              id="job-cover-letter"
              disabled={!current?.coverLetterExists}
              title={documentTitle(current?.coverLetterExists)}
              onClick={() => {
                if (current) void openDocument({ path: current.coverLetterPath });
              }}
            >
              Open cover letter
            </Button>
          </div>
        </>
      )}
      {loaded && jobs.length === 0 && (
        <EmptyState
          id="jobs-empty"
          compact
          title="No best fits yet"
          description="Fill in the Applicant tab, set the Job Requirements and add an LLM key on the Settings tab. Then click Hunt now (Alt+H) at the bottom of the window."
        />
      )}
    </section>
  );
}

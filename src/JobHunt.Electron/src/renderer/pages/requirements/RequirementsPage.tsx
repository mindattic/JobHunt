import { useEffect, useState } from "react";
import type { Infer } from "@mindattic/electron-bridge/contract";
import { Button, Card, EmptyState } from "@mindattic/electron-react";
import { searchProfile } from "../../../../contract.core.g";
import { host, WAIT_FOR_PERSON } from "../../host";
import { ProfileForm } from "../applicant/ProfileForm";
import type { FormObject } from "../applicant/profileSections";
import { useErrorToast } from "../applicant/useErrorToast";
import { requirementsEdits } from "./requirementsEdits";
import { REQUIREMENTS } from "./requirementsFields";

type SearchProfile = Infer<typeof searchProfile>;

/** How long after the last edit the searches list is worked out again. */
const PREVIEW_DELAY_MS = 400;
/** Save & hunt turns into Stop hunt almost at once; a double click must not stop what it started. */
const HUNT_GUARD_MS = 1500;

/** The Job Requirements tab (panel.html #view-requirements): what to search for and what to rule out. */
export function RequirementsPage() {
  const snapshot = host.useHostState("jobhunt.search");
  const status = host.useHostState("jobhunt.status");
  const save = host.useHostCall("jobhunt.search.save");
  const show = host.useHostCall("jobhunt.search.preview");
  const { call: loadPreview, reset: resetPreview, data: live, error: previewError } = host.useHostCall("jobhunt.search.previewUrls");
  const startHunt = host.useHostCall("jobhunt.hunt.start", WAIT_FOR_PERSON);
  const stopHunt = host.useHostCall("jobhunt.hunt.stop");
  const openPosting = host.useHostCall("jobhunt.boards.openPosting");
  useErrorToast(save.error, "The job requirements weren't saved.");
  useErrorToast(show.error, "The search didn't open.");
  useErrorToast(startHunt.error, "The hunt didn't start.");
  useErrorToast(stopHunt.error, "The hunt didn't stop.");
  useErrorToast(openPosting.error, "The search didn't open.");

  const saved = snapshot?.search ?? null;
  const [edited, setEdited] = useState<SearchProfile | null>(null);
  const [editedFrom, setEditedFrom] = useState(saved);
  const [huntGuard, setHuntGuard] = useState(false);
  // Requirements saved or another applicant shown: the form starts over from what the host has.
  if (saved !== editedFrom) {
    setEditedFrom(saved);
    setEdited(null);
  }
  const search = edited ?? saved;
  const dirty = edited !== null;
  const hunting = status?.hunting ?? false;

  useEffect(() => {
    requirementsEdits.dirty = dirty;
    return () => {
      requirementsEdits.dirty = false;
    };
  }, [dirty]);

  // The list follows the form while it is edited, without saving it; otherwise it is the saved search's own.
  useEffect(() => {
    if (!edited) {
      resetPreview();
      return;
    }
    const timer = setTimeout(() => void loadPreview({ search: edited }), PREVIEW_DELAY_MS);
    return () => {
      clearTimeout(timer);
    };
  }, [edited, loadPreview, resetPreview]);

  useEffect(() => {
    if (!huntGuard) return;
    const timer = setTimeout(() => {
      setHuntGuard(false);
    }, HUNT_GUARD_MS);
    return () => {
      clearTimeout(timer);
    };
  }, [huntGuard]);

  if (!search) {
    return (
      <section id="view-requirements" className="jobhunt-view">
        <EmptyState
          id="requirements-none"
          compact
          title="Job requirements"
          description={'Add an applicant first. Their job requirements start from their "What I want next" answers.'}
        />
      </section>
    );
  }

  /** Runs a call that saves the form; edits made since it was sent stay unsaved. */
  const send = async (call: (params: { search: SearchProfile }) => Promise<object | undefined>) => {
    if (await call({ search })) setEdited((current) => (current === search ? null : current));
  };

  const onHunt = () => {
    if (hunting) {
      void stopHunt.call({});
      return;
    }
    setHuntGuard(true);
    // Answers only when the hunt ends, so the button isn't busy meanwhile: it is how the hunt is stopped.
    void send(startHunt.call);
  };

  const preview = (dirty ? live?.preview : undefined) ?? snapshot?.preview ?? [];

  return (
    <section id="view-requirements" className="jobhunt-view jobhunt-requirements">
      <h2 className="jobhunt-toolbar__grow">Job requirements</h2>

      <div id="requirements-form">
        <ProfileForm
          key={search.id}
          nodes={REQUIREMENTS}
          schema={searchProfile}
          value={search as FormObject}
          onChange={(next) => {
            setEdited(next as SearchProfile);
          }}
        />
      </div>

      <Card id="requirements-preview-card" title="The LinkedIn searches this runs">
        {dirty && previewError ? (
          <p className="jobhunt-help" role="status">
            Couldn&apos;t work out the searches for these changes: {previewError.message}
          </p>
        ) : preview.length === 0 ? (
          <p className="jobhunt-help">Add a search keyword to see the search it runs.</p>
        ) : (
          <ul id="requirements-preview" className="jobhunt-searches">
            {preview.map(({ term, url }) => (
              <li key={term}>
                <span>{term}</span>
                <Button
                  size="sm"
                  aria-label={`Show the ${term} search on LinkedIn`}
                  onClick={() => void openPosting.call({ url })}
                >
                  Show on LinkedIn
                </Button>
              </li>
            ))}
          </ul>
        )}
      </Card>

      <div id="requirements-actions" className="jobhunt-toolbar jobhunt-save-bar">
        <span id="requirements-dirty" className="jobhunt-toolbar__grow jobhunt-help" hidden={!dirty}>
          Unsaved changes
        </span>
        <Button id="requirements-preview-btn" busy={show.loading} onClick={() => void send(show.call)}>
          Save &amp; show on LinkedIn
        </Button>
        <Button id="requirements-save" busy={save.loading} onClick={() => void send(save.call)}>
          Save requirements
        </Button>
        <Button id="requirements-hunt" variant="primary" disabled={huntGuard} onClick={onHunt}>
          {hunting ? "Stop hunt" : "Save & hunt now"}
        </Button>
      </div>
    </section>
  );
}

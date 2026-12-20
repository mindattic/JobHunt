import { EmptyState } from "@mindattic/electron-react";

/** The Applicant tab (panel.html #view-applicant); filled in by its own story. */
export function ApplicantPage() {
  return (
    <section id="view-applicant" className="jobhunt-view">
      <EmptyState compact title="Applicant" description="Everything an application asks for, entered once." />
    </section>
  );
}

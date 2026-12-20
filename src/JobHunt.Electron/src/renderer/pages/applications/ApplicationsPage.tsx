import { EmptyState } from "@mindattic/electron-react";

/** The Applications tab (panel.html #view-applications); filled in by its own story. */
export function ApplicationsPage() {
  return (
    <section id="view-applications" className="jobhunt-view">
      <EmptyState compact title="Applications" description="Every application sent, and every dry run." />
    </section>
  );
}

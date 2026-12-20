import { EmptyState } from "@mindattic/electron-react";

/** The Best Fits tab (panel.html #view-jobs); filled in by its own story. */
export function JobsPage() {
  return (
    <section id="view-jobs" className="jobhunt-view">
      <EmptyState compact title="Best Fits" description="The best fits from the last hunt, ready to apply to." />
    </section>
  );
}

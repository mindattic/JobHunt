import { EmptyState } from "@mindattic/electron-react";

/** The Job Requirements tab (panel.html #view-requirements); filled in by its own story. */
export function RequirementsPage() {
  return (
    <section id="view-requirements" className="jobhunt-view">
      <EmptyState compact title="Job Requirements" description="What to search for and what a good fit looks like." />
    </section>
  );
}

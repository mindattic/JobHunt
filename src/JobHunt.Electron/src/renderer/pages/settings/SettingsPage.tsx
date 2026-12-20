import { EmptyState } from "@mindattic/electron-react";

/** The Settings tab (panel.html #view-settings); filled in by its own story. */
export function SettingsPage() {
  return (
    <section id="view-settings" className="jobhunt-view">
      <EmptyState compact title="Settings" description="Dry run, AI keys, backups and deleted applicants." />
    </section>
  );
}

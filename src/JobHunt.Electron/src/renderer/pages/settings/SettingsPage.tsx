import { SettingsPage as KitSettingsPage } from "@mindattic/electron-shell";

const NO_PARAMS = {};

/** The Settings tab (panel.html #view-settings): the kit's Settings page, showing the sections main.tsx registers. */
export function SettingsPage() {
  return (
    <section id="view-settings">
      <KitSettingsPage params={NO_PARAMS} />
    </section>
  );
}

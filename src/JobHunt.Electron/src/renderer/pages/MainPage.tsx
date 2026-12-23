import { useEffect, useRef, useState } from "react";
import { Splitter, Tabs, usePersistedState, type TabsItem } from "@mindattic/electron-react";
import { FilePicker } from "../FilePicker";
import { ApplicantPage } from "./applicant/ApplicantPage";
import { ApplicationsPage } from "./applications/ApplicationsPage";
import { CommandBar } from "./CommandBar";
import { BestFitsPage } from "./jobs/BestFitsPage";
import { RequirementsPage } from "./requirements/RequirementsPage";
import { SettingsPage } from "./settings/SettingsPage";
import "./jobhunt.css";

/** The panel column's width in pixels, as MainWindow.xaml's PanelColumn: 680 by default, 460 to 1100. */
const PANEL_DEFAULT = 680;
const PANEL_MIN = 460;
const PANEL_MAX = 1100;

const TABS: readonly TabsItem[] = [
  { key: "applicant", id: "tab-applicant", label: "Applicant", content: <ApplicantPage /> },
  { key: "requirements", id: "tab-requirements", label: "Job Requirements", content: <RequirementsPage /> },
  { key: "jobs", id: "tab-jobs", label: "Best Fits", content: <BestFitsPage /> },
  { key: "applications", id: "tab-applications", label: "Applications", content: <ApplicationsPage /> },
  { key: "settings", id: "tab-settings", label: "Settings", content: <SettingsPage /> },
];

/** The JobHunt window (MainWindow.xaml): tabbed panel, splitter, board area and command bar. */
export function MainPage() {
  const [tab, setTab] = usePersistedState("jobhunt.panelTab", "applicant");
  const [panelWidth, setPanelWidth] = usePersistedState("jobhunt.panelWidth", PANEL_DEFAULT);
  const splitRef = useRef<HTMLDivElement>(null);
  const [splitWidth, setSplitWidth] = useState(0);

  useEffect(() => {
    const element = splitRef.current;
    if (!element) return;
    const observer = new ResizeObserver(([entry]) => {
      if (entry) setSplitWidth(entry.contentRect.width);
    });
    observer.observe(element);
    return () => {
      observer.disconnect();
    };
  }, []);

  const percent = (px: number) => (splitWidth > 0 ? Math.min(100, (px / splitWidth) * 100) : 50);

  return (
    <div className="jobhunt-window">
      <div ref={splitRef} className="jobhunt-split">
        {splitWidth > 0 && (
          <Splitter
            size={percent(panelWidth)}
            min={percent(PANEL_MIN)}
            max={percent(PANEL_MAX)}
            collapsible={false}
            handleLabel="Resize the panel"
            onSizeChange={(size) => {
              setPanelWidth(Math.round((size / 100) * splitWidth));
            }}
          >
            <Tabs
              id="panel"
              className="jobhunt-panel"
              label="Sections"
              keepMounted
              items={TABS}
              selectedKey={tab}
              onSelectedKeyChange={setTab}
            />
            <div id="board-host" className="jobhunt-board">
              <p className="jobhunt-board__placeholder">
                Add an applicant on the left. LinkedIn opens here, signed in as them.
              </p>
            </div>
          </Splitter>
        )}
      </div>
      <CommandBar />
      <FilePicker />
    </div>
  );
}

import "@mindattic/electron-react/styles.css";
import "@mindattic/electron-shell/styles.css";
import { defineApp, mountApp, type AppDefinition } from "@mindattic/electron-shell";
import contract from "../../contract";
import { FilePicker } from "./FilePicker";
import { HostNotices } from "./HostNotices";
import { LiveObservation } from "./LiveObservation";
import { MainPage } from "./pages/MainPage";
import { backupSection } from "./pages/settings/BackupSection";
import { deletedApplicants } from "./pages/settings/DeletedApplicants";
import { jobHuntSettings } from "./pages/settings/JobHuntSettings";
import { ShellDialogs } from "./ShellDialogs";

const defined = defineApp({
  name: "JobHunt",
  pages: [{ id: "main", title: "JobHunt", path: "/", component: MainPage }],
  settings: [jobHuntSettings, backupSection, deletedApplicants],
});

/** Settings is a tab, as in the WPF window; the kit's Settings page and its command would be a second way to the same sections. */
const app: AppDefinition = {
  ...defined,
  registry: {
    ...defined.registry,
    pages: defined.registry.pages.filter(({ id }) => id !== "shell.settings"),
    commands: defined.registry.commands.filter(({ id }) => id !== "shell.openSettings"),
  },
};

/** What answers the UiHost's requests and shows its messages: in the frame, which stays mounted on every page (About too). */
const answerers = (
  <>
    <FilePicker />
    <ShellDialogs />
    <HostNotices />
    <LiveObservation />
  </>
);

mountApp(app, "#root", { contract, role: "electron", frame: { statusBarStart: answerers } });

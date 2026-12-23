import "@mindattic/electron-react/styles.css";
import "@mindattic/electron-shell/styles.css";
import { defineApp, mountApp } from "@mindattic/electron-shell";
import contract from "../../contract";
import { FilePicker } from "./FilePicker";
import { MainPage } from "./pages/MainPage";
import { backupSection } from "./pages/settings/BackupSection";
import { deletedApplicants } from "./pages/settings/DeletedApplicants";
import { jobHuntSettings } from "./pages/settings/JobHuntSettings";
import { ShellDialogs } from "./ShellDialogs";

const app = defineApp({
  name: "JobHunt",
  pages: [{ id: "main", title: "JobHunt", path: "/", component: MainPage }],
  settings: [jobHuntSettings, backupSection, deletedApplicants],
});

/** What answers the UiHost's requests: in the frame, which stays mounted on every page (the kit's own Settings page too). */
const answerers = (
  <>
    <FilePicker />
    <ShellDialogs />
  </>
);

mountApp(app, "#root", { contract, role: "electron", frame: { statusBarStart: answerers } });

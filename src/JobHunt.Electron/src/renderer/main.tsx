import "@mindattic/electron-react/styles.css";
import "@mindattic/electron-shell/styles.css";
import { defineApp, mountApp } from "@mindattic/electron-shell";
import contract from "../../contract";
import { MainPage } from "./pages/MainPage";

const app = defineApp({
  name: "JobHunt",
  pages: [{ id: "main", title: "JobHunt", path: "/", component: MainPage }],
});

mountApp(app, "#root", { contract, role: "electron" });

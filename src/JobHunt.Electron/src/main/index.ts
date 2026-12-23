import { createApp } from "@mindattic/electron-main";
import { BOARD_BROWSER } from "../boardView";
import { boardBrowser, hostBoards } from "./boards";

const starting = createApp({
  name: "jobhunt",
  title: "JobHunt",
  protocol: "jobhunt",
  bridgeRole: "electron",
  window: { width: 1600, height: 1000, minWidth: 1000, minHeight: 600 },
  backend: {
    appName: "JobHunt",
    devPath: "../../JobHunt.UiHost/bin/Debug/net10.0/JobHunt.UiHost.exe",
  },
  browsers: { [BOARD_BROWSER]: boardBrowser },
});

void starting.then((kit) => {
  if (kit?.backend) hostBoards(kit, kit.backend);
});

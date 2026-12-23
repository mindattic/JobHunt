import { createApp } from "@mindattic/electron-main";
import { BOARD_BROWSER } from "../boardView";
import { boardBrowser, hostBoards } from "./boards";
import { chooseDebugPort } from "./debugPort";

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
  // The UiHost drives the board views over it. Loopback only, but open for as long as the app runs (docs/ELECTRON-PORT.md).
  remoteDebuggingPort: await chooseDebugPort(),
});

void starting.then((kit) => {
  if (kit?.backend) hostBoards(kit, kit.backend);
});

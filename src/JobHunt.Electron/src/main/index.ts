import { createApp } from "@mindattic/electron-main";
import { BOARD_BROWSER } from "../boardView";
import { boardBrowser, boardHost } from "./boards";
import { chooseDebugPort } from "./debugPort";
import { devToolsKeys } from "./devTools";
import { shellRequests } from "./shellRequests";

const boards = boardHost();

const starting = createApp({
  name: "jobhunt",
  title: "JobHunt",
  protocol: "jobhunt",
  // The WPF app stays the default until the parity check: starting this one must not claim jobhunt:// links (JH-T144).
  registerProtocol: false,
  bridgeRole: "electron",
  window: { width: 1600, height: 1000, minWidth: 1000, minHeight: 600 },
  backend: {
    appName: "JobHunt",
    devPath: "../../JobHunt.UiHost/bin/Debug/net10.0/JobHunt.UiHost.exe",
  },
  browsers: { [BOARD_BROWSER]: boardBrowser },
  mainRequests: { ...boards.requests, ...shellRequests },
  // The UiHost drives the board views over it. Loopback only, but open for as long as the app runs (docs/ELECTRON-PORT.md).
  remoteDebuggingPort: await chooseDebugPort(),
});

void starting.then((kit) => {
  if (!kit) return;
  const board = kit.backend ? boards.host(kit, kit.backend) : undefined;
  devToolsKeys(kit, () => board?.());
});

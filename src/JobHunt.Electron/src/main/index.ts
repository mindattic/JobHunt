import { createApp } from "@mindattic/electron-main";

void createApp({
  name: "jobhunt",
  title: "JobHunt",
  protocol: "jobhunt",
  bridgeRole: "electron",
  window: { width: 1600, height: 1000, minWidth: 1000, minHeight: 600 },
  backend: {
    appName: "JobHunt",
    devPath: "../../JobHunt.UiHost/bin/Debug/net10.0/JobHunt.UiHost.exe",
  },
});

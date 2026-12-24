import { app, webContents, type WebContents } from "electron";
import type { MindAtticApp } from "@mindattic/electron-main";

/**
 * F11 opens the panel's developer tools and F10 the shown board's, as MainWindow's Debug build, whichever of the two
 * has the focus. Dev builds only: in a packaged app nothing listens. Not menu accelerators: the application menu is
 * the renderer's (the kit's Help menu), which replaces any that main sets.
 */
export function devToolsKeys(kit: MindAtticApp, board: () => WebContents | undefined): void {
  if (app.isPackaged) return;
  const watch = (contents: WebContents) => {
    contents.on("before-input-event", (event, input) => {
      if (input.type !== "keyDown" || input.alt || input.control || input.meta || input.shift) return;
      if (input.key !== "F11" && input.key !== "F10") return;
      // Developer tools step through code with these keys.
      if (contents.getURL().startsWith("devtools:")) return;
      event.preventDefault();
      const target = input.key === "F11" ? kit.mainWindow?.webContents : board();
      target?.openDevTools({ mode: "detach" });
    });
  };
  webContents.getAllWebContents().forEach(watch);
  app.on("web-contents-created", (_event, contents) => {
    watch(contents);
  });
}

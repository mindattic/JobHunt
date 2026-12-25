import type { MainRequestContext, MainRequestHandler } from "@mindattic/electron-main";
import { dialog, type MessageBoxOptions, type OpenDialogOptions, type SaveDialogOptions } from "electron";
import type { MainAnswer, MessageRequest, OpenExternalRequest, OpenPathRequest, PickFileRequest } from "./requests";
import { openExternal, openPath } from "./shellOpen";

/** shell.pickFile: profile and backup transfer. */
async function pickFile({ mode, title, fileName, filters }: PickFileRequest, { window }: MainRequestContext): Promise<MainAnswer> {
  if (mode === "save") {
    const options: SaveDialogOptions = { title, filters, ...(fileName === undefined ? {} : { defaultPath: fileName }) };
    const { canceled, filePath } = await (window ? dialog.showSaveDialog(window, options) : dialog.showSaveDialog(options));
    return canceled || !filePath ? {} : { path: filePath };
  }
  const options: OpenDialogOptions = { title, filters, properties: ["openFile"] };
  const { canceled, filePaths } = await (window ? dialog.showOpenDialog(window, options) : dialog.showOpenDialog(options));
  const [path] = filePaths;
  return canceled || path === undefined ? {} : { path };
}

/** A message box over the window, closed when the UiHost stops waiting; returns the index of the button clicked. */
async function ask(options: MessageBoxOptions, { window, signal }: MainRequestContext): Promise<number> {
  const asked = { ...options, signal, noLink: true };
  const { response } = await (window ? dialog.showMessageBox(window, asked) : dialog.showMessageBox(asked));
  return response;
}

/** The shell.* methods of createApp's mainRequests: the UiHost goes on only once the person has answered. */
export const shellRequests: Readonly<Record<string, MainRequestHandler>> = {
  "shell.pickFile": (params, context) => pickFile(params as unknown as PickFileRequest, context),
  "shell.openExternal": async (params) => {
    await openExternal((params as unknown as OpenExternalRequest).url);
    return {};
  },
  "shell.openPath": async (params) => {
    await openPath((params as unknown as OpenPathRequest).path);
    return {};
  },
  // Applicant delete and backup import. The default is Cancel, as WpfShellActions' warning box; the other button names the action.
  "shell.confirm": async (params, context) => {
    const { title, message } = params as unknown as MessageRequest;
    const clicked = await ask(
      { type: "warning", title, message, buttons: ["Cancel", title], defaultId: 0, cancelId: 0 },
      context,
    );
    return { ok: clicked === 1 } satisfies MainAnswer;
  },
  // Apply.
  "shell.inform": async (params, context) => {
    const { title, message } = params as unknown as MessageRequest;
    await ask({ type: "info", title, message, buttons: ["OK"] }, context);
    return { ok: true } satisfies MainAnswer;
  },
};

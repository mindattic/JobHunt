import { openFile, saveFile } from "@mindattic/electron-react";
import { host } from "./host";

/**
 * Answers the UiHost's shell.pickFile (profile and backup transfer) with the native file dialog, which the kit opens
 * through main. Mount it once: every mounted copy would open its own dialog.
 */
export function FilePicker() {
  const reply = host.useHostCall("jobhunt.main.reply");

  host.useHostEvent("shell.pickFile", ({ id, params }) => {
    const { mode, title, fileName, filters } = params;
    const pick = async () => {
      try {
        const path =
          mode === "save" ? await saveFile({ title, defaultPath: fileName, filters }) : (await openFile({ title, filters }))[0];
        await reply.call({ id, result: path ? { path } : {} });
      } catch (error) {
        await reply.call({ id, error: error instanceof Error ? error.message : String(error) });
      }
    };
    void pick();
  });

  return null;
}

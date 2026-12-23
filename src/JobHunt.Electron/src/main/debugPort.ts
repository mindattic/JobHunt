import { createServer, type AddressInfo } from "node:net";
import { app } from "electron";

/** The port the WPF app's board panes used; tools/inspect-board.mjs looks there. */
const PREFERRED_PORT = 9367;
const PORT_SWITCH = "remote-debugging-port";

/**
 * The DevTools port for `createApp`: the preferred one, or any free one when another program (the WPF app, say) has it.
 * `--remote-debugging-port=0` on the command line (Playwright's Electron launcher passes it) lets Chromium pick a port
 * it tells only stderr about, so a free port is named here in its place. Any other port given there wins over this one.
 * Call it before the app is ready.
 */
export async function chooseDebugPort(): Promise<number> {
  if (app.commandLine.getSwitchValue(PORT_SWITCH) === "0") {
    const port = await tryPort(0);
    app.commandLine.appendSwitch("remote-debugging-address", "127.0.0.1");
    app.commandLine.appendSwitch(PORT_SWITCH, String(port));
    return port;
  }
  try {
    return await tryPort(PREFERRED_PORT);
  } catch {
    return tryPort(0);
  }
}

function tryPort(port: number): Promise<number> {
  return new Promise((resolve, reject) => {
    const probe = createServer();
    probe.once("error", reject);
    probe.listen({ host: "127.0.0.1", port, exclusive: true }, () => {
      const { port: free } = probe.address() as AddressInfo;
      probe.close(() => {
        resolve(free);
      });
    });
  });
}

/** The DevTools port this run was started with; undefined when it has none (a tour). */
export function debugPort(): number | undefined {
  if (!app.commandLine.hasSwitch(PORT_SWITCH)) return undefined;
  const value = app.commandLine.getSwitchValue(PORT_SWITCH);
  const port = Number(value);
  if (Number.isInteger(port) && port > 0 && port < 65536) return port;
  throw new Error(`JobHunt can't drive the boards: --remote-debugging-port=${value} is not a port number.`);
}

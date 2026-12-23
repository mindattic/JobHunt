import { createServer, type AddressInfo } from "node:net";
import { app } from "electron";

/** The port the WPF app's board panes used; tools/inspect-board.mjs looks there. */
const PREFERRED_PORT = 9367;

/** The preferred DevTools port, or any free one when another program (the WPF app, say) has it. */
export async function freeDebugPort(): Promise<number> {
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
  if (!app.commandLine.hasSwitch("remote-debugging-port")) return undefined;
  const value = app.commandLine.getSwitchValue("remote-debugging-port");
  const port = Number(value);
  if (Number.isInteger(port) && port > 0 && port < 65536) return port;
  throw new Error(`JobHunt can't drive the boards: --remote-debugging-port=${value} names no fixed port.`);
}

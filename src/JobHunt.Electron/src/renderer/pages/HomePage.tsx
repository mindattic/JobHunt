import { EmptyState } from "@mindattic/electron-react";
import { host } from "../host";

export function HomePage() {
  const status = host.useHostState("jobhunt.status");
  return <EmptyState title="JobHunt" description={status ? status.text : "Connecting to the backend..."} />;
}

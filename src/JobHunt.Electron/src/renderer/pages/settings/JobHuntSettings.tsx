import type { SettingsContribution } from "@mindattic/electron-shell";
import { Button, FormRow, NumberBox, Select, Toggle } from "@mindattic/electron-react";
import { host } from "../../host";
import { useErrorToast } from "../applicant/useErrorToast";

/**
 * JobHunt's preferences, each saved as soon as it changes. API keys stay in MindAttic Vault: the host only says
 * whether each provider has one. Labels and help are JobHunt.Core's JobHuntSettings, as Vault shows them.
 */
function JobHuntSettingsFields() {
  const snapshot = host.useHostState("jobhunt.settings");
  const save = host.useHostCall("jobhunt.settings.save");
  const openVault = host.useHostCall("jobhunt.settings.openVault");
  useErrorToast(save.error, "The setting wasn't saved.");
  useErrorToast(openVault.error, "MindAttic Vault didn't open.");

  const settings = snapshot?.settings;
  // Empty until the host has read the settings; showing defaults could pass off real applications as a dry run.
  const ready = settings !== undefined && settings.selectedLlmProvider !== "";
  const providers = snapshot?.providers ?? [];
  const withKey = providers.filter((provider) => provider.hasKey).map((provider) => provider.displayName);

  return (
    <>
      {ready && (
        <>
          <FormRow
            controlId="setting-dry-run"
            label="Dry run"
            hint="Recommended until you trust it: does everything a real application does and stops before the final Submit. Off is the only way anything reaches an employer."
          >
            <Toggle checked={settings.dryRun} onCheckedChange={(dryRun) => void save.call({ dryRun })} />
          </FormRow>
          <FormRow controlId="setting-daily-cap" label="Real applications per day">
            <NumberBox
              min={1}
              max={200}
              value={settings.dailyApplyCap}
              onValueChange={(dailyApplyCap) => {
                if (dailyApplyCap !== null) void save.call({ dailyApplyCap });
              }}
            />
          </FormRow>
          <FormRow
            controlId="setting-question-scan"
            label="Collect screening questions while hunting"
            hint="Opens each recommended job's application during the hunt to collect its questions (then discards it), so Apply can run unattended."
          >
            <Toggle
              checked={settings.preflightQuestionScan}
              onCheckedChange={(preflightQuestionScan) => void save.call({ preflightQuestionScan })}
            />
          </FormRow>
          <FormRow
            controlId="setting-provider"
            label="AI provider to use first"
            hint="The LLM JobHunt tries first; the others are fallbacks."
          >
            <Select
              options={providers.map(({ id, displayName, hasKey }) => ({
                value: id,
                label: hasKey ? displayName : `${displayName}: no key`,
              }))}
              value={settings.selectedLlmProvider}
              onValueChange={(selectedLlmProvider) => void save.call({ selectedLlmProvider })}
            />
          </FormRow>
        </>
      )}
      <p id="vault-status" className="jobhunt-help" role="status">
        {!ready
          ? "Loading settings..."
          : withKey.length > 0
            ? `Keys ready for ${withKey.join(", ")}.`
            : "No API key yet: add one in MindAttic Vault."}
      </p>
      <div className="jobhunt-toolbar">
        <Button id="open-vault" busy={openVault.loading} onClick={() => void openVault.call({})}>
          Open in MindAttic Vault
        </Button>
      </div>
    </>
  );
}

/** The "Settings & API keys" section, first on the kit's Settings page. */
export const jobHuntSettings: SettingsContribution = {
  id: "jobhunt",
  title: "Settings & API keys",
  description: "API keys and browser pacing are edited in MindAttic Vault, on the Keys tab and JobHunt's tab.",
  order: -2000,
  component: JobHuntSettingsFields,
};

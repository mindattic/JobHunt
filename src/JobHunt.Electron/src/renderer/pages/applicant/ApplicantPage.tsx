import { Fragment, useEffect, useState, type ReactNode } from "react";
import type { Infer } from "@mindattic/electron-bridge/contract";
import { Button, Card, Select, confirm, type ListOption } from "@mindattic/electron-react";
import { userProfile, type boardInfo } from "../../../../contract.core.g";
import { host, WAIT_FOR_PERSON } from "../../host";
import { showNotice } from "../../notice";
import { requirementsEdits } from "../requirements/requirementsEdits";
import { BoardSignIns, withBoardAccounts } from "./BoardSignIns";
import { ProfileForm, withDefaults } from "./ProfileForm";
import { DECLINE, SECTIONS, type FormObject } from "./profileSections";
import { ProfileTransfer } from "./ProfileTransfer";
import { useErrorToast } from "./useErrorToast";

type UserProfile = Infer<typeof userProfile>;
type BoardInfo = Infer<typeof boardInfo>;

const NO_BOARDS: readonly BoardInfo[] = [];

/** A new applicant (applicant.js blankProfile): the schema's empty values plus the usual answers. */
function blankProfile(): UserProfile {
  const now = new Date().toISOString();
  return withDefaults(userProfile, {
    id: 0,
    createdAt: now,
    updatedAt: now,
    contact: { phoneCountryCode: "+1", phoneType: "Mobile", address: { country: "United States" } },
    authorization: {
      authorizedCountries: ["United States"],
      isOver18: true,
      hasDriversLicense: true,
      hasReliableTransportation: true,
      consentsToBackgroundCheck: true,
      consentsToDrugTest: true,
    },
    compensation: { currency: "USD", openToEquity: true },
    preferences: { wantsRemote: true, wantsFullTime: true, wantsContract: true, wantsContractToHire: true, noticePeriodWeeks: 2 },
    disclosures: {
      gender: DECLINE,
      raceEthnicity: DECLINE,
      veteranStatus: DECLINE,
      disabilityStatus: DECLINE,
      sexualOrientation: DECLINE,
    },
  }) as UserProfile;
}

const editable = (profile: UserProfile | null | undefined, boards: readonly BoardInfo[]): UserProfile =>
  profile ? withBoardAccounts(withDefaults(userProfile, profile as FormObject) as UserProfile, boards) : blankProfile();

function displayName(profile: UserProfile): string {
  const { firstName, lastName, email } = profile.contact;
  return [firstName, lastName].filter(Boolean).join(" ") || email;
}

const DEFAULT_OPEN: Readonly<Record<string, boolean>> = { contact: true };

const focusFirstField = () => {
  requestAnimationFrame(() => {
    document.querySelector<HTMLElement>("#applicant-sections input")?.focus();
  });
};

interface SectionCardProps {
  readonly id: string;
  readonly title: string;
  readonly expanded: boolean;
  readonly onToggle: () => void;
  readonly children: ReactNode;
}

/** One section of the page; its content is there only while it is shown. */
function SectionCard({ id, title, expanded, onToggle, children }: SectionCardProps) {
  const bodyId = `sec-${id}-body`;
  return (
    <Card
      id={`sec-${id}`}
      title={title}
      actions={
        <Button
          size="sm"
          variant="tool"
          aria-expanded={expanded}
          aria-controls={bodyId}
          aria-label={`${expanded ? "Hide" : "Show"} ${title}`}
          onClick={onToggle}
        >
          {expanded ? "Hide" : "Show"}
        </Button>
      }
    >
      {expanded && <div id={bodyId}>{children}</div>}
    </Card>
  );
}

/** The Applicant tab (panel.html #view-applicant): the applicant picker and every field an application asks for. */
export function ApplicantPage() {
  const users = host.useHostState("jobhunt.users");
  const snapshot = host.useHostState("jobhunt.profile");
  const status = host.useHostState("jobhunt.status");
  const switchUser = host.useHostCall("jobhunt.users.switch");
  const deleteUser = host.useHostCall("jobhunt.users.delete", WAIT_FOR_PERSON);
  const saveProfile = host.useHostCall("jobhunt.profile.save");
  useErrorToast(switchUser.error, "The applicant wasn't switched.");
  useErrorToast(deleteUser.error, "The applicant wasn't deleted.");
  useErrorToast(saveProfile.error, "The applicant wasn't saved.");

  const saved = snapshot?.profile ?? null;
  const boards = snapshot?.boards ?? NO_BOARDS;
  const [working, setWorking] = useState<UserProfile>(() => editable(saved, boards));
  const [dirty, setDirty] = useState(false);
  const [draft, setDraft] = useState(false);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [open, setOpen] = useState<Record<string, boolean>>(DEFAULT_OPEN);

  const savedId = saved?.id ?? 0;
  useEffect(() => {
    setWorking(editable(saved, boards));
    setDirty(false);
    setDraft(false);
    setErrors({});
  }, [saved, boards]);
  useEffect(() => {
    setOpen(DEFAULT_OPEN);
  }, [savedId]);

  const activeId = users?.activeId ?? null;
  const list = users?.users ?? [];
  const hunting = status?.hunting ?? false;
  const isNew = draft || !working.id;

  const confirmDiscard = async () =>
    !dirty ||
    (await confirm({
      title: "Discard changes?",
      message: "Discard your unsaved changes to this applicant?",
      confirmLabel: "Discard",
    }));

  /** Switching applicant also drops unsaved job requirements, so it asks about those too (panel.js confirmDiscard). */
  const confirmSwitch = async () =>
    (!dirty && !requirementsEdits.dirty) ||
    (await confirm({
      title: "Discard changes?",
      message: "Discard your unsaved changes to this applicant or their job requirements?",
      confirmLabel: "Discard",
    }));

  const reset = (to: UserProfile) => {
    setWorking(to);
    setDirty(false);
    setErrors({});
  };

  const edit = (next: UserProfile) => {
    setWorking(next);
    setDirty(true);
  };

  const sectionProps = (id: string) => ({
    id,
    expanded: open[id] ?? false,
    onToggle: () => {
      setOpen((current) => ({ ...current, [id]: !(current[id] ?? false) }));
    },
  });

  const pickerOptions: ListOption[] = list.map((user) => ({ value: String(user.id), label: user.displayName }));
  if (!list.length) pickerOptions.push({ value: "", label: "No applicants yet", disabled: true });
  if (draft) pickerOptions.push({ value: "new", label: "New applicant…" });

  const onPick = async (value: string) => {
    const id = Number(value);
    if (!id) return;
    if (id === activeId) {
      // Back from an unsaved "New applicant…" draft to the applicant who is still active.
      if (draft && (await confirmDiscard())) {
        setDraft(false);
        reset(editable(saved, boards));
      }
      return;
    }
    if (await confirmSwitch()) void switchUser.call({ id });
  };

  const onAdd = async () => {
    if (!(await confirmDiscard())) return;
    setDraft(true);
    setOpen(DEFAULT_OPEN);
    reset(blankProfile());
    focusFirstField();
  };

  // The UiHost asks first (shell.confirm, which main shows).
  const onDelete = () => {
    if (activeId !== null) void deleteUser.call({ id: activeId });
  };

  const onSave = () => {
    const { firstName, lastName, email } = working.contact;
    if (!(firstName || lastName || email)) {
      setOpen((current) => ({ ...current, contact: true }));
      setErrors({ "contact.firstName": "Give the applicant at least a first name, last name or email." });
      focusFirstField();
      showNotice("Give the applicant at least a first name, last name or email.", true);
      return;
    }
    setErrors({});
    void saveProfile.call({ profile: { ...working, boardAccounts: working.boardAccounts.filter((a) => a.signInEmail || a.id) } });
  };

  const onDiscard = async () => {
    if (await confirmDiscard()) reset(draft ? blankProfile() : editable(saved, boards));
  };

  return (
    <section id="view-applicant" className="jobhunt-view jobhunt-applicant">
      <div className="jobhunt-toolbar" role="group" aria-label="Applicant">
        <Select
          id="user-picker"
          aria-label="Applicant"
          className="jobhunt-toolbar__grow"
          options={pickerOptions}
          value={draft ? "new" : activeId === null ? "" : String(activeId)}
          placeholder="No applicants yet"
          disabled={hunting}
          onValueChange={(value) => void onPick(value)}
        />
        <Button id="user-add" disabled={hunting} onClick={() => void onAdd()}>
          Add
        </Button>
        <Button id="user-edit" disabled={activeId === null || draft} onClick={focusFirstField}>
          Edit
        </Button>
        <Button
          id="user-delete"
          disabled={activeId === null || draft || hunting}
          busy={deleteUser.loading}
          onClick={onDelete}
        >
          Delete
        </Button>
      </div>

      <div className="jobhunt-toolbar">
        <h2 id="applicant-title" className="jobhunt-toolbar__grow">
          {isNew ? "New applicant" : displayName(working) || "Applicant"}
        </h2>
        <ProfileTransfer canExport={activeId !== null} hunting={hunting} confirmDiscard={confirmSwitch} />
      </div>

      <div id="applicant-sections" className="jobhunt-sections">
        {SECTIONS.map((section) => (
          <Fragment key={section.id}>
            <SectionCard {...sectionProps(section.id)} title={section.title}>
              <ProfileForm
                nodes={section.nodes}
                schema={userProfile}
                value={working as FormObject}
                errors={errors}
                onChange={(next) => {
                  edit(next as UserProfile);
                }}
              />
            </SectionCard>
            {section.id === "address" && (
              <SectionCard {...sectionProps("linkedin")} title="Job board sign-in">
                <BoardSignIns
                  boards={boards}
                  profile={working}
                  saved={saved}
                  passwordSaved={snapshot?.passwordSaved ?? {}}
                  hunting={hunting}
                  onChange={edit}
                />
              </SectionCard>
            )}
          </Fragment>
        ))}
      </div>

      <div className="jobhunt-toolbar jobhunt-save-bar">
        <span id="applicant-dirty" className="jobhunt-toolbar__grow jobhunt-help" hidden={!dirty}>
          Unsaved changes
        </span>
        <Button id="applicant-discard" onClick={() => void onDiscard()}>
          Discard changes
        </Button>
        <Button id="applicant-save" variant="primary" busy={saveProfile.loading} onClick={onSave}>
          Save applicant
        </Button>
      </div>
    </section>
  );
}

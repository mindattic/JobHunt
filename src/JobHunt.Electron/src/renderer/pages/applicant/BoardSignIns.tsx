import { useRef, useState } from "react";
import type { Infer } from "@mindattic/electron-bridge/contract";
import { Button, Card, Checkbox, FormRow, Textbox } from "@mindattic/electron-react";
import type { boardAccount, boardInfo, boardStatusSnapshot, userProfile } from "../../../../contract.core.g";
import { host } from "../../host";
import { useErrorToast } from "./useErrorToast";

type UserProfile = Infer<typeof userProfile>;
type BoardAccount = Infer<typeof boardAccount>;
type BoardInfo = Infer<typeof boardInfo>;
type BoardStatus = Infer<typeof boardStatusSnapshot>;

/** Signing in waits for the board's pages, which can outlast the default 30 s. */
const WAIT_FOR_BOARD = { timeoutMs: 5 * 60 * 1000 };

const accountOf = (profile: UserProfile | null, boardId: string): BoardAccount | undefined =>
  profile?.boardAccounts.find((account) => account.boardId === boardId);

/**
 * The profile with an account for every board. A missing sign-in email starts as the contact email, which a password
 * account usually signs in with (applicant.js renderAccounts); an account left without one isn't saved.
 */
export function withBoardAccounts(profile: UserProfile, boards: readonly BoardInfo[]): UserProfile {
  const { email } = profile.contact;
  const existing = profile.boardAccounts.map((account) => (account.signInEmail ? account : { ...account, signInEmail: email }));
  const missing = boards
    .filter((board) => !accountOf(profile, board.id))
    .map((board, index) => ({
      id: 0,
      boardId: board.id,
      signInEmail: email,
      autoSignIn: true,
      sortOrder: existing.length + index,
    }));
  return { ...profile, boardAccounts: [...existing, ...missing] };
}

export interface BoardSignInsProps {
  readonly boards: readonly BoardInfo[];
  /** The form's profile, unsaved edits included; id 0 is a new applicant. */
  readonly profile: UserProfile;
  /** The active applicant as saved: what the UiHost signs in with. */
  readonly saved: UserProfile | null;
  /** Whether the active applicant has a saved password, by board id. */
  readonly passwordSaved: Readonly<Record<string, boolean>>;
  readonly hunting: boolean;
  readonly onChange: (next: UserProfile) => void;
}

/** Each job board's sign-in for the applicant (applicant.js renderAccounts). */
export function BoardSignIns({ boards, profile, saved, passwordSaved, hunting, onChange }: BoardSignInsProps) {
  const status = host.useHostState("jobhunt.boards");
  const isNew = !profile.id;

  return (
    <div className="jobhunt-sections">
      {boards.map((board) => {
        const account = accountOf(profile, board.id) ?? {
          id: 0,
          boardId: board.id,
          signInEmail: "",
          autoSignIn: true,
          sortOrder: profile.boardAccounts.length,
        };
        return (
          <BoardSignIn
            key={`${String(profile.id)}-${board.id}`}
            board={board}
            account={account}
            savedAccount={isNew ? undefined : accountOf(saved, board.id)}
            contactEmail={profile.contact.email}
            isNew={isNew}
            passwordSaved={!isNew && passwordSaved[board.id] === true}
            hunting={hunting}
            status={status}
            onChange={(next) => {
              const others = profile.boardAccounts.filter((current) => current.boardId !== board.id);
              onChange({ ...profile, boardAccounts: [...others, next].sort((a, b) => a.sortOrder - b.sortOrder) });
            }}
          />
        );
      })}
    </div>
  );
}

function statusText({ id, name }: BoardInfo, status: BoardStatus | undefined, isNew: boolean): string {
  if (isNew) return `Save the applicant first, then sign in to ${name}.`;
  if (status?.boardId !== id) return `Open ${name} sign-in to see whether this applicant is signed in.`;
  if (status.signedIn === null) return `Checking whether the ${name} pane is signed in…`;
  return status.signedIn
    ? `✓ Signed in to ${name} in the pane on the right. JobHunt remembers this session for this applicant.`
    : `Not signed in. Sign in in the ${name} pane on the right with Google, Apple or your email. JobHunt remembers the session.`;
}

interface BoardSignInProps {
  readonly board: BoardInfo;
  readonly account: BoardAccount;
  readonly savedAccount: BoardAccount | undefined;
  readonly contactEmail: string;
  readonly isNew: boolean;
  readonly passwordSaved: boolean;
  readonly hunting: boolean;
  readonly status: BoardStatus | undefined;
  readonly onChange: (next: BoardAccount) => void;
}

function BoardSignIn(props: BoardSignInProps) {
  const { board, account, savedAccount, contactEmail, isNew, passwordSaved, hunting, status, onChange } = props;
  const { id: boardId, name } = board;
  const openSignIn = host.useHostCall("jobhunt.boards.openSignIn", WAIT_FOR_BOARD);
  const signInNow = host.useHostCall("jobhunt.boards.signIn", WAIT_FOR_BOARD);
  const savePassword = host.useHostCall("jobhunt.boards.savePassword");
  const forgetPassword = host.useHostCall("jobhunt.boards.forgetPassword");
  useErrorToast(openSignIn.error, `${name} sign-in didn't open.`);
  useErrorToast(signInNow.error, `Couldn't sign in to ${name}.`);
  useErrorToast(forgetPassword.error, `The ${name} password wasn't forgotten.`);

  // Kept only until it is sent: a password never joins the profile, which is saved to the database and exported.
  const [password, setPassword] = useState("");
  const passwordRef = useRef<HTMLInputElement>(null);
  const [expanded, setExpanded] = useState(
    () => passwordSaved || (account.signInEmail !== "" && account.signInEmail !== contactEmail),
  );
  const bodyId = `acct-auto-body-${boardId}`;

  // The UiHost signs in with the saved email, not the one being typed.
  const emailSaved = savedAccount?.signInEmail === account.signInEmail;

  const onSavePassword = async () => {
    if (!password) {
      passwordRef.current?.focus();
      return;
    }
    if (await savePassword.call({ boardId, password })) setPassword("");
  };

  return (
    <Card
      appearance="flat"
      title={name}
      actions={
        <Button
          id={`acct-open-${boardId}`}
          size="sm"
          disabled={isNew || hunting}
          busy={openSignIn.loading}
          title={isNew ? "Save the applicant first" : hunting ? "Stop the hunt first" : undefined}
          onClick={() => void openSignIn.call({ boardId })}
        >
          Open {name} sign-in
        </Button>
      }
    >
      <p id={`acct-status-${boardId}`} role="status">
        {statusText(board, status, isNew)}
      </p>

      <Button
        size="sm"
        variant="tool"
        aria-expanded={expanded}
        aria-controls={bodyId}
        onClick={() => {
          setExpanded(!expanded);
        }}
      >
        Optional: sign in automatically with a {name} email and password
      </Button>

      <div id={bodyId} hidden={!expanded}>
        <p className="jobhunt-help">
          Only for accounts with a {name} password. If you sign in with Google or Apple, skip this: the session in the pane is all
          JobHunt needs.
        </p>
        <div className="jobhunt-form-grid">
          <FormRow layout="vertical" label={`${name} email or phone`} controlId={`acct-email-${boardId}`}>
            <Textbox
              value={account.signInEmail}
              autoComplete="username"
              onValueChange={(signInEmail) => {
                onChange({ ...account, signInEmail });
              }}
            />
          </FormRow>
          <FormRow
            layout="vertical"
            label={`${name} password`}
            controlId={`acct-pw-${boardId}`}
            disabled={isNew}
            error={savePassword.error && `The password wasn't saved. ${savePassword.error.message}`}
          >
            <Textbox
              ref={passwordRef}
              secret
              value={password}
              autoComplete="current-password"
              placeholder={isNew ? "Save the applicant first" : passwordSaved ? "•••••••• (saved)" : "Password"}
              onValueChange={setPassword}
              onKeyDown={(event) => {
                if (event.key === "Enter") void onSavePassword();
              }}
            />
          </FormRow>
        </div>
        <Checkbox
          id={`acct-auto-${boardId}`}
          checked={account.autoSignIn}
          onCheckedChange={(autoSignIn) => {
            onChange({ ...account, autoSignIn });
          }}
        >
          Sign in automatically if the session expires
        </Checkbox>
        <div className="jobhunt-toolbar">
          <Button id={`acct-save-${boardId}`} disabled={isNew} busy={savePassword.loading} onClick={() => void onSavePassword()}>
            Save password
          </Button>
          <Button
            id={`acct-forget-${boardId}`}
            disabled={!passwordSaved}
            busy={forgetPassword.loading}
            onClick={() => void forgetPassword.call({ boardId })}
          >
            Forget password
          </Button>
          <Button
            id={`acct-signin-${boardId}`}
            disabled={!passwordSaved || !emailSaved || hunting}
            busy={signInNow.loading}
            onClick={() => void signInNow.call({ boardId })}
          >
            Sign in now
          </Button>
        </div>
        {passwordSaved && !emailSaved && (
          <p className="jobhunt-help">Save the applicant to sign in with this email.</p>
        )}
        <p className="jobhunt-help">
          {passwordSaved && "A password is saved, encrypted to your Windows account. "}A password is never stored in the JobHunt
          database or any export. If {name} asks for a verification code or a security check, JobHunt stops and leaves it to you.
        </p>
      </div>
    </Card>
  );
}

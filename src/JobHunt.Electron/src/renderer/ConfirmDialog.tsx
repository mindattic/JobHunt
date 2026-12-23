import { Dialog } from "@mindattic/electron-react";

export interface ConfirmDialogProps {
  readonly title: string;
  readonly message: string;
  /** The button that goes ahead; name the action, not "OK". */
  readonly confirmLabel: string;
  /** False for Cancel, Esc, the backdrop and the close button. */
  readonly onAnswer: (agreed: boolean) => void;
}

/** A question whose default is Cancel, as WpfShellActions' warning box: the kit's confirm() puts Enter on the action. */
export function ConfirmDialog({ title, message, confirmLabel, onAnswer }: ConfirmDialogProps) {
  return (
    <Dialog
      open
      title={title}
      actions={[
        { label: "Cancel", value: "cancel", primary: true },
        { label: confirmLabel, value: "confirm" },
      ]}
      onResult={(value) => {
        onAnswer(value === "confirm");
      }}
    >
      <p className="ma-dialog__message">{message}</p>
    </Dialog>
  );
}

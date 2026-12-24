/** True while a dialog is up: the kit's Modal, under which the window's own keys do nothing. */
export const dialogOpen = (): boolean => document.querySelector('[aria-modal="true"]') !== null;

/** The kit's embedded browser (`createApp({ browsers })`) every board view is an instance of. */
export const BOARD_BROWSER = "board";

/** The view of one applicant on one board, as main and the renderer both name it. */
export const boardInstance = (userId: number, boardId: string): string => `${String(userId)}-${boardId}`;

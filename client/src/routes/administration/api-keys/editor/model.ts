import { createModel } from "cx/ui";

import type { ApiKeyForm, ApiKeyItem, ApiScope } from "../../../../api/apiKeys";
import type { Option } from "../../../../api/assets";
import { encodeDate, formatDateTime, formatDay } from "../../../../dates";
import type { RecordState } from "../../../../recordController";

/** A scope as the form ticks it. */
export interface ScopeChoice extends ApiScope {
    checked: boolean;
}

export interface ApiKeyDraft {
    name?: string | null;
    scopes?: ScopeChoice[];
    /** How long it lasts: a number of days, `date` for a day picked, `never`. */
    expiryId?: string | null;
    expiryText?: string;
    /** The day picked, `YYYY-MM-DD`, while `expiryId` is `date`. */
    expiresOn?: string | null;
}

/** A key as its page states it: facts, since nothing of a key changes but its being revoked. */
export interface ApiKeyFacts {
    prefix: string;
    scopes: string;
    expires: string;
    /** "Active", "Expired" or "Revoked". */
    status: string;
    active: boolean;
    /** Not yet revoked: an expired key holds its name until it is. */
    revocable: boolean;
    created: string;
    lastUsed: string;
    /** When and by whom; absent unless revoked. */
    revoked?: string;
}

export interface ApiKeyState extends RecordState<ApiKeyDraft> {
    options: { expiries: Option[] };
    /** Absent while adding. */
    key?: ApiKeyFacts;
}

export interface Model {
    record: ApiKeyState;
    $route: { id: string };
    $scope: ScopeChoice;
}

export default createModel<Model>();

export const expiries: Option[] = [
    { id: "30", text: "In 30 days" },
    { id: "90", text: "In 90 days" },
    { id: "365", text: "In a year" },
    { id: "date", text: "On a date…" },
    { id: "never", text: "Never" },
];

/** A calendar date as the pages show one. Local noon, so no zone moves it to the day before. */
const day = (date: string) => formatDay(new Date(`${date}T12:00:00`));

/** The last day the key works, as the server takes it; `today` is the reader's. */
export function expiresOn(draft: ApiKeyDraft, today = new Date()): string | null {
    if (!draft.expiryId || draft.expiryId === "never") return null;
    if (draft.expiryId === "date") return draft.expiresOn ?? null;

    const last = new Date(today.getFullYear(), today.getMonth(), today.getDate() + Number(draft.expiryId));
    return encodeDate(last);
}

export const toForm = (d: ApiKeyDraft): ApiKeyForm => ({
    name: (d.name ?? "").trim(),
    scopes: (d.scopes ?? []).filter((s) => s.checked).map((s) => s.key),
    expiresOn: expiresOn(d),
});

/** A loaded key fills only the name: its page is facts, and it is never edited. */
export const toDraft = (k: ApiKeyItem): ApiKeyDraft => ({ name: k.name });

const statusText = { active: "Active", expired: "Expired", revoked: "Revoked" } as const;

/** `names` are the scopes' names by key; a scope the catalogue no longer has shows as its key. */
export const toFacts = (k: ApiKeyItem, names: Record<string, string>): ApiKeyFacts => ({
    prefix: `${k.prefix}…`,
    scopes: k.scopes.map((s) => names[s] ?? s).join(", "),
    expires: k.expiresOn ? day(k.expiresOn) : "Never",
    status: statusText[k.status],
    active: k.status === "active",
    revocable: k.status !== "revoked",
    created: `${formatDateTime(new Date(k.createdAt))} by ${k.createdBy}`,
    lastUsed: k.lastUsedOn ? day(k.lastUsedOn) : "Never",
    revoked: k.revokedAt
        ? `${formatDateTime(new Date(k.revokedAt))}${k.revokedBy ? ` by ${k.revokedBy}` : ""}`
        : undefined,
});

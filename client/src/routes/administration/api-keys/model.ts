import { createModel } from "cx/ui";

import type { ApiKeyItem, ApiKeySort } from "../../../api/apiKeys";
import { formatDay } from "../../../dates";
import type { PagerState } from "../../../paging";

export interface Row {
    id: string;
    name: string;
    prefix: string;
    /** "Never", or the last day it works. */
    expires: string;
    /** The last day a request carried it; absent, it never has. */
    lastUsed?: string;
    createdBy: string;
    /** "Revoked" or "Expired": why it no longer works; absent while it does. */
    flag?: string;
    ended: boolean;
}

/** Searched, not filtered; the list keeps the shape every list does. */
export type Filters = Record<string, never>;

export interface ListState {
    search?: string | null;
    filters: Filters;
    filtersOpen: boolean;
    chips: { key: string; text: string }[];
    sort: ApiKeySort;
    page: number;
    rows: Row[];
    total: number;
    loading: boolean;
    loaded: boolean;
    error?: string;
    pager: PagerState;
    idSearch?: boolean;
}

export interface Model {
    list: ListState;
    $row: Row;
}

export default createModel<Model>();

/** A calendar date as the lists show one. Local noon, so no zone moves it to the day before. */
export const day = (date: string) => formatDay(new Date(`${date}T12:00:00`));

export const toRows = (items: ApiKeyItem[]): Row[] =>
    items.map((k) => ({
        id: k.id,
        name: k.name,
        prefix: `${k.prefix}…`,
        expires: k.expiresOn ? day(k.expiresOn) : "Never",
        lastUsed: k.lastUsedOn ? day(k.lastUsedOn) : undefined,
        createdBy: k.createdBy,
        flag: k.status === "revoked" ? "Revoked" : k.status === "expired" ? "Expired" : undefined,
        ended: k.status !== "active",
    }));

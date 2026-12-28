import type { Page } from "../paging";
import { send, toQuery } from "./http";

/** A key as the application shows it: never its secret, which nothing keeps. */
export interface ApiKeyItem {
    id: string;
    name: string;
    /** The secret's first characters, to tell keys apart. */
    prefix: string;
    scopes: string[];
    /** The last day it works, `YYYY-MM-DD`; none, it never expires. */
    expiresOn: string | null;
    createdAt: string;
    createdBy: string;
    revokedAt: string | null;
    revokedBy: string | null;
    /** The last day a request carried it. */
    lastUsedOn: string | null;
    status: "active" | "expired" | "revoked";
}

export interface ApiScope {
    key: string;
    name: string;
    description: string;
    /** The reader holds the permission behind it: nobody grants what they do not hold. */
    grantable: boolean;
}

export interface ApiKeyForm {
    name: string;
    scopes: string[];
    expiresOn: string | null;
}

/** A key just made: the one answer that holds its secret. */
export interface CreatedApiKey {
    key: ApiKeyItem;
    secret: string;
}

export type ApiKeySort = `${"" | "-"}${"name" | "created" | "expires" | "lastUsed"}`;

const base = "/api/administration/api-keys";

export const listApiKeys = (q: { q?: string; sort?: ApiKeySort; page: number; pageSize: number }) =>
    send<Page<ApiKeyItem>>(`${base}/?${toQuery(q)}`);

/** What a key can be made to do. */
export const getApiScopes = () => send<ApiScope[]>(`${base}/scopes`);

export const getApiKey = (id: string) => send<ApiKeyItem>(`${base}/${id}`);
export const createApiKey = (form: ApiKeyForm) =>
    send<CreatedApiKey>(`${base}/`, { method: "POST", body: JSON.stringify(form) });
export const revokeApiKey = (id: string) => send<ApiKeyItem>(`${base}/${id}/revoke`, { method: "POST" });

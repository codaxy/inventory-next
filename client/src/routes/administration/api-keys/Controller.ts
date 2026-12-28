import { type ApiKeyItem, type ApiKeySort, listApiKeys } from "../../../api/apiKeys";
import { ListController } from "../../../listController";
import m, { type Filters, type Row, toRows } from "./model";

export default class extends ListController<Filters, ApiKeyItem, Row, ApiKeySort> {
    protected readonly s = m.list;
    protected readonly path = "~/administration/api-keys";
    protected readonly defaultSort = "name";
    protected readonly sorts = [
        "name",
        "-name",
        "expires",
        "-expires",
        "lastUsed",
        "-lastUsed",
        "created",
        "-created",
    ] as const;
    protected readonly failure = "The API keys could not be loaded.";

    protected fetch({
        filters: _,
        ...q
    }: {
        q?: string;
        sort: ApiKeySort;
        page: number;
        pageSize: number;
        filters: Filters;
    }) {
        return listApiKeys(q);
    }

    protected toRows = toRows;
    protected toChips = () => [];
    protected filtersFrom = (): Filters => ({});
    protected filtersTo = () => ({});
    protected without = (f: Filters) => f;

    /** A to Z; the soonest to expire first; the most recently used first. */
    sortBy(key: "name" | "expires" | "lastUsed") {
        this.sortOn(key, key === "lastUsed");
    }

    clearSearch() {
        this.clearAll();
    }
}

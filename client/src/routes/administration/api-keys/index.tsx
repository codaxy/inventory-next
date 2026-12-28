import { createFunctionalComponent, expr, hasValue } from "cx/ui";

import { searchList } from "../../../components/searchList";
import Controller from "./Controller";
import m from "./model";

const r = m.$row;

/** The keys other applications call the API with: every one made, the revoked and expired kept as history. */
export default createFunctionalComponent(() => (
    <cx>
        <div class="page-body page-wide list-fill" controller={Controller}>
            {searchList({
                s: m.list,
                row: r,
                title: "API keys",
                noun: "API keys",
                placeholder: "Search name, key, who made it…",
                newHref: "~/administration/api-keys/new",
                addText: "Add API key",
                href: (id) => `~/administration/api-keys/${id}`,
                columns: "api-key-columns",
                ended: r.ended,
                cells: [
                    {
                        header: "Name",
                        sort: "name",
                        cell: (
                            <cx>
                                <span class="record-title">
                                    <span text={r.name} />
                                    <span
                                        class="record-flag record-flag-ended"
                                        visible={hasValue(r.flag)}
                                        text={r.flag}
                                    />
                                </span>
                            </cx>
                        ),
                    },
                    {
                        header: "Key",
                        cell: (
                            <cx>
                                <span class="record-meta font-mono" text={r.prefix} />
                            </cx>
                        ),
                    },
                    {
                        header: "Expires",
                        sort: "expires",
                        cell: (
                            <cx>
                                <span class="record-meta">
                                    {/* A phone's card has no headers, so it keeps the word. */}
                                    <span class="md:hidden" text="Expires: " />
                                    <span text={r.expires} />
                                </span>
                            </cx>
                        ),
                    },
                    {
                        header: "Last used",
                        sort: "lastUsed",
                        cell: (
                            <cx>
                                <span class="record-meta">
                                    <span class="md:hidden" text="Last used: " />
                                    <span
                                        class={{ "record-blank": expr(r.lastUsed, (v) => !v) }}
                                        text={expr(r.lastUsed, (v) => v ?? "—")}
                                    />
                                </span>
                            </cx>
                        ),
                    },
                    {
                        header: "Made by",
                        cell: (
                            <cx>
                                <span class="record-meta">
                                    <span class="md:hidden" text="Made by " />
                                    <span text={r.createdBy} />
                                </span>
                            </cx>
                        ),
                    },
                ],
            })}
        </div>
    </cx>
));

import { createFunctionalComponent, expr, falsy, hasValue } from "cx/ui";
import { Button, Checkbox, Icon, PureContainer, Repeater } from "cx/widgets";

import { mayEdit, permissions } from "../../../../access";
import { formFields } from "../../../../components/formFields";
import { recordPage } from "../../../../components/recordPage";
import $app from "../../../../model";
import Controller from "./Controller";
import m from "./model";

const r = m.record;
const k = r.key;
const scope = m.$scope;
const { pick, text, date } = formFields(
    { draft: r.draft, options: r.options, errors: r.errors, viewing: r.viewing },
    "api-key",
);

const adding = expr(r.id, (id) => !id);
const onADate = expr(r.id, r.draft.expiryId, (id, expiry) => !id && expiry === "date");
const revocable = expr(
    r.key,
    r.viewing,
    $app.url,
    permissions,
    (key, viewing, url, held) => !!key && !!viewing && key.revocable && mayEdit(url, held),
);

/** A label over a value, for the read-only page. */
const fact = (label: string, value: typeof k.prefix | typeof k.revoked, cls = "") => (
    <cx>
        <div>
            <div class="editor-label" text={label} />
            <div class={`editor-value ${cls}`} text={expr(value, (v) => v ?? "—")} />
        </div>
    </cx>
);

/**
 * An API key's page. Adding is a form — its name, what it may do, how long it lasts — and saving it
 * shows the secret once. A key that exists is facts: nothing of it changes but its being revoked.
 */
export default createFunctionalComponent(() => (
    <cx>
        <div class="page-body page-narrow" controller={Controller}>
            {recordPage({
                r,
                path: "~/administration/api-keys",
                back: "API keys",
                deletable: false,
                primary: (
                    <cx>
                        <Button
                            mod="primary"
                            visible={revocable}
                            onClick="revoke"
                            attrs={{ "aria-label": "Revoke", title: "Revoke" }}
                        >
                            <Icon name="revoke" class="size-4" />
                            <span class="hidden sm:inline" text="Revoke" />
                        </Button>
                    </cx>
                ),
                fields: (
                    <cx>
                        {text("Name", "name", 100, { required: true, wide: true })}

                        <PureContainer visible={adding}>
                            <div class="editor-wide">
                                <div class="editor-label editor-required" text="What it may do" />
                                <div class="api-key-scopes">
                                    <Repeater records={r.draft.scopes} recordAlias={scope} keyField="key">
                                        <div class="api-key-scope">
                                            <Checkbox
                                                value={scope.checked}
                                                text={scope.name}
                                                disabled={falsy(scope.grantable)}
                                            />
                                            <p class="editor-hint" text={scope.description} />
                                            <p
                                                class="editor-hint"
                                                visible={falsy(scope.grantable)}
                                                text="Your own role does not let you read this, so you cannot grant it."
                                            />
                                        </div>
                                    </Repeater>
                                </div>
                                <p
                                    class="field-message"
                                    visible={hasValue(r.errors.scopes)}
                                    text={r.errors.scopes}
                                />
                            </div>
                            {pick("Expires", "expiry", "expiries", { required: true })}
                            <PureContainer visible={onADate}>
                                {date("Last day it works", "expiresOn", { required: true })}
                            </PureContainer>
                        </PureContainer>

                        <div class="contents" visible={hasValue(r.key)}>
                            {fact("Key", k.prefix, "font-mono")}
                            <div>
                                <div class="editor-label" text="Status" />
                                <div class="editor-value">
                                    <span visible={k.active} text={k.status} />
                                    <span
                                        class="record-flag record-flag-ended ml-0"
                                        visible={expr(k.active, (active) => active === false)}
                                        text={k.status}
                                    />
                                </div>
                            </div>
                            {fact("What it may do", k.scopes)}
                            {fact("Expires", k.expires)}
                            {fact("Last used", k.lastUsed)}
                            {fact("Made", k.created)}
                            <div class="contents" visible={hasValue(k.revoked)}>
                                {fact("Revoked", k.revoked)}
                            </div>
                        </div>
                    </cx>
                ),
            })}
        </div>
    </cx>
));

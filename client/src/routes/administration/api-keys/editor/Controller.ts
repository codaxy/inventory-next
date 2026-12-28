import {
    type ApiKeyForm,
    type ApiKeyItem,
    createApiKey,
    getApiKey,
    getApiScopes,
    revokeApiKey,
} from "../../../../api/apiKeys";
import { ApiError } from "../../../../api/http";
import { confirm } from "../../../../components/confirm";
import { RecordController } from "../../../../recordController";
import m, { type ApiKeyDraft, expiries, toDraft, toFacts, toForm } from "./model";
import { showSecret } from "./secretWindow";

export default class extends RecordController<ApiKeyDraft, ApiKeyItem, ApiKeyForm> {
    protected readonly r = m.record;
    protected readonly routeId = m.$route.id;
    protected readonly path = "~/administration/api-keys";
    protected readonly noun = "API key";
    protected readonly newTitle = "New API key";

    /** The scopes' names by key, once the catalogue is in. */
    private names: Record<string, string> = {};
    private catalogue = getApiScopes();
    private shown?: ApiKeyItem;

    protected load = getApiKey;
    protected update = () => Promise.reject(new Error("An API key is never edited."));
    protected destroy = () => Promise.reject(new Error("An API key is revoked, never deleted."));
    protected toDraft = toDraft;
    protected toForm = toForm;
    protected titleOf = (k: ApiKeyItem) => k.name;

    /** Made, then shown: the secret's window stays until it is closed, and only then does the page leave. */
    protected async create(form: ApiKeyForm) {
        const created = await createApiKey(form);
        await showSecret({ name: created.key.name, secret: created.secret });
        return created.key;
    }

    protected loaded(k: ApiKeyItem) {
        this.shown = k;
        this.store.set(m.record.key, toFacts(k, this.names));
    }

    onInit() {
        super.onInit();
        this.store.set(m.record.options, { expiries });
        this.addTrigger("adding", [m.record.id], (id) => (id ? undefined : this.start()), true);

        this.catalogue
            .then((scopes) => {
                this.names = Object.fromEntries(scopes.map((s) => [s.key, s.name]));
                if (this.shown && this.store.get(m.record.id) === this.shown.id) this.loaded(this.shown);
            })
            .catch(() => {});
    }

    /** A new key's form as it opens: every scope to tick — an only one ticked, where grantable — and 90 days. */
    private async start() {
        this.shown = undefined;
        this.store.delete(m.record.key);
        this.store.set(m.record.draft.expiryId, "90");
        this.store.set(m.record.draft.expiryText, expiries.find((e) => e.id === "90")!.text);
        this.rebase();

        try {
            const scopes = await this.catalogue;
            if (this.store.get(m.record.id)) return;
            this.store.set(
                m.record.draft.scopes,
                scopes.map((s) => ({ ...s, checked: scopes.length === 1 && s.grantable })),
            );
            // Where the form starts, not an edit to ask about on leaving.
            this.rebase();
        } catch {
            this.store.set(m.record.error, "What a key may do could not be loaded.");
        }
    }

    async revoke() {
        const id = this.store.get(m.record.id);
        if (!id) return;

        const confirmed = await confirm({
            title: "Revoke this API key?",
            message:
                this.shown?.status === "expired"
                    ? "It has expired, so nothing calls the API with it. Revoking frees its name for a new key, and cannot be undone."
                    : "Whatever calls the API with it is refused from its next request. A revoked key cannot be restored: a new one is made.",
            confirmText: "Revoke key",
            cancelText: "Keep key",
            danger: true,
        });
        if (!confirmed) return;

        this.store.delete(m.record.error);
        try {
            this.loaded(await revokeApiKey(id));
        } catch (error) {
            this.store.set(
                m.record.error,
                error instanceof ApiError ? error.message : "The API key could not be revoked.",
            );
        }
    }
}

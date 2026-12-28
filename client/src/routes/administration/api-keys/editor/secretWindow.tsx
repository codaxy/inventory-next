import { Controller, createModel, expr } from "cx/ui";
import { Button, createHotPromiseWindowFactoryWithProps, Window } from "cx/widgets";

import { historyEntry } from "../../../../historyEntry";

interface Props {
    name: string;
    secret: string;
}

interface WindowModel {
    w: { copied: boolean; failed: boolean };
}
const wm = createModel<WindowModel>();

const copiedFor = 2000;

/**
 * A new key's secret, the one time it is shown: the server keeps only its hash, so closing this is
 * the last anyone sees of it. No way to close it but its button — not Escape, not the backdrop — so
 * it is not lost to a stray click. It imports nothing from `src/api/`: it shows, it does not write.
 */
export const showSecret = createHotPromiseWindowFactoryWithProps<Props, void>(
    { hot: import.meta.hot },
    ({ name, secret }: Props) =>
        (resolve) => {
            const backEntry = historyEntry();

            class SecretController extends Controller {
                onInit() {
                    this.store.init(wm.w, { copied: false, failed: false });
                }

                /** A browser may refuse the clipboard — no permission, no secure context — and says so only by failing. */
                async copy() {
                    try {
                        await navigator.clipboard.writeText(secret);
                    } catch {
                        this.store.set(wm.w.failed, true);
                        return;
                    }
                    this.store.set(wm.w.failed, false);
                    this.store.set(wm.w.copied, true);
                    setTimeout(() => this.store.set(wm.w.copied, false), copiedFor);
                }
            }

            return Window.create(
                <cx>
                    <Window
                        class="confirm-window secret-window"
                        title="Copy the key now"
                        controller={SecretController}
                        modal
                        center
                        closable={false}
                        onDestroy={() => backEntry.release(() => resolve())}
                    >
                        <p
                            class="confirm-message"
                            text={`This is the only time the key for ${name} is shown. Inventory keeps no copy: a key that is lost is revoked and made again.`}
                        />
                        <code class="secret-value" text={secret} />
                        <p
                            class="secret-failed"
                            visible={wm.w.failed}
                            attrs={{ role: "alert" }}
                            text="The browser did not allow copying. Select the key above and copy it by hand."
                        />
                        <div putInto="footer" class="confirm-footer">
                            <Button
                                mod="hollow"
                                onClick="copy"
                                text={expr(wm.w.copied, (copied) => (copied ? "Copied" : "Copy"))}
                                autoFocus
                            />
                            <Button mod="primary" dismiss text="I have copied it" />
                        </div>
                    </Window>
                </cx>,
            );
        },
);

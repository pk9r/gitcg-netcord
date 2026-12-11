const GEETEST_SCRIPT_URL = "https://static.geetest.com/static/tools/gt.js";
let geetestLoadPromise = null;

function ensureGeetestLoaded() {
    if (typeof window.initGeetest === "function") {
        return Promise.resolve();
    }

    if (geetestLoadPromise) {
        return geetestLoadPromise;
    }

    geetestLoadPromise = new Promise((resolve, reject) => {
        const existing = document.querySelector(`script[src="${GEETEST_SCRIPT_URL}"]`);
        if (existing) {
            existing.addEventListener("load", () => resolve(), { once: true });
            existing.addEventListener("error", () => reject(new Error("Failed to load GeeTest script.")), { once: true });
            return;
        }

        const script = document.createElement("script");
        script.src = GEETEST_SCRIPT_URL;
        script.async = true;
        script.onload = () => {
            if (typeof window.initGeetest === "function") {
                resolve();
            } else {
                geetestLoadPromise = null;
                reject(new Error("GeeTest script loaded without initGeetest."));
            }
        };
        script.onerror = () => {
            geetestLoadPromise = null;
            reject(new Error("Failed to load GeeTest verification script."));
        };
        document.head.appendChild(script);
    });

    return geetestLoadPromise;
}

export async function renderGeetest(containerId, challenge, dotNetRef) {
    const container = document.getElementById(containerId);
    if (!container) {
        return;
    }

    container.replaceChildren();

    if (!challenge || challenge.mmtType !== 1 || !challenge.gt || !challenge.challenge) {
        await dotNetRef.invokeMethodAsync(
            "OnGeetestError",
            "Unsupported verification challenge from HoYoLAB. Please use Enter Token Manually in Discord."
        );
        return;
    }

    try {
        await ensureGeetestLoaded();
    } catch {
        await dotNetRef.invokeMethodAsync(
            "OnGeetestError",
            "Failed to load GeeTest verification script. Please disable any script blocker or use Enter Token Manually in Discord."
        );
        return;
    }

    window.initGeetest({
        gt: challenge.gt,
        challenge: challenge.challenge,
        api_server: "api-na.geetest.com",
        lang: "en",
        offline: challenge.success !== 1,
        new_captcha: challenge.newCaptcha === 1,
        product: "popup",
        width: "100%"
    }, (captchaObj) => {
        if (!document.getElementById(containerId)) {
            return;
        }

        captchaObj.appendTo(container);

        captchaObj.onSuccess(() => {
            const result = captchaObj.getValidate();
            if (!result) {
                dotNetRef.invokeMethodAsync("OnGeetestError", "Verification completed without tokens. Please retry.");
                return;
            }

            dotNetRef.invokeMethodAsync("OnGeetestSolved", {
                sessionId: challenge.sessionId,
                geetestChallenge: result.geetest_challenge,
                geetestValidate: result.geetest_validate,
                geetestSeccode: result.geetest_seccode
            });
        });

        captchaObj.onError(() => {
            dotNetRef.invokeMethodAsync("OnGeetestError", "Verification widget encountered a network error. Please try again.");
        });

        captchaObj.onClose(() => {
            dotNetRef.invokeMethodAsync("OnGeetestClosed");
        });
    });
}

export function destroyGeetest(containerId) {
    const container = document.getElementById(containerId);
    if (container) {
        container.replaceChildren();
    }
}

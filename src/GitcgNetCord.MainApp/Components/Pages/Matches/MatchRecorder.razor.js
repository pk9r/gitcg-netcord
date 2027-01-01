export function saveDraft(key, payload) {
    try {
        window.localStorage.setItem(key, payload);
    } catch {
        // Ignore storage quota or privacy mode errors.
    }
}

export function loadDraft(key) {
    try {
        return window.localStorage.getItem(key);
    } catch {
        return null;
    }
}

export function clearDraft(key) {
    try {
        window.localStorage.removeItem(key);
    } catch {
        // Ignore storage errors.
    }
}

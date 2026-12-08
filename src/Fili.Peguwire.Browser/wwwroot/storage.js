// The site's storage, for the settings and the pairing tokens: the page's file system is in memory
// and gone on reload.
// Every call answers rather than throws: storage can be off (private windows, blocked site data)
// or full, and the app then runs on what it holds in memory.

export function getItem(key) {
    try {
        return globalThis.localStorage.getItem(key);
    } catch {
        return null;
    }
}

export function setItem(key, value) {
    try {
        globalThis.localStorage.setItem(key, value);
        return true;
    } catch {
        return false;
    }
}

// A reload, for an update: the server already holds the new files (PageUpdateClient).
export function reload() {
    globalThis.location.reload();
}

// The keys starting with a prefix, one per line (the companion's store lists its items).
export function keys(prefix) {
    try {
        const found = [];
        for (let i = 0; i < globalThis.localStorage.length; i++) {
            const key = globalThis.localStorage.key(i);
            if (key !== null && key.startsWith(prefix)) {
                found.push(key);
            }
        }
        return found.join("\n");
    } catch {
        return "";
    }
}

export function removeItem(key) {
    try {
        globalThis.localStorage.removeItem(key);
    } catch {
    }
}

// What the app needs from the browser: its database, which keeps the campaigns on this device. service-worker.published.js reads pictures from it too.
"use strict";
window.device = (() => {
    const db = new Promise((done, failed) => {
        const r = indexedDB.open("campaign-loom", 1);
        r.onupgradeneeded = () => { r.result.createObjectStore("campaigns", { keyPath: "slug" }); r.result.createObjectStore("files"); };
        r.onsuccess = () => done(r.result);
        r.onerror = () => failed(r.error);
    });
    const ask = r => new Promise((done, failed) => { r.onsuccess = () => done(r.result); r.onerror = () => failed(r.error); });
    const all = slug => IDBKeyRange.bound([slug], [slug, []]);
    const change = async work => {
        const t = (await db).transaction(["campaigns", "files"], "readwrite");
        work(t.objectStore("campaigns"), t.objectStore("files"));
        await new Promise((done, failed) => { t.oncomplete = done; t.onerror = t.onabort = () => failed(t.error); });
    };
    // Tabs tell each other about a change. One that slept through it notices by the number, which goes up with every change.
    const tabs = "BroadcastChannel" in window ? new BroadcastChannel("campaign-loom") : null;
    let coming = new Map(), net = null, busy = false;
    const write = new TextEncoder(), read = new TextDecoder("utf-8", { ignoreBOM: true });
    const text = path => !path.startsWith("images/");
    const tell = slug => net?.invokeMethodAsync("Elsewhere", slug).catch(() => { });
    if (tabs) tabs.onmessage = e => tell(e.data);
    addEventListener("visibilitychange", () => { if (!document.hidden) tell(null); });
    addEventListener("focus", () => tell(null));
    addEventListener("beforeunload", e => { if (busy) e.preventDefault(); });
    return {
        watch: n => { net = n; },
        busy: on => { busy = on; },
        list: async () => JSON.stringify(await ask((await db).transaction("campaigns").objectStore("campaigns").getAll())),
        async texts(slug) {
            const files = (await db).transaction("files").objectStore("files");
            const [keys, bytes] = await Promise.all([ask(files.getAllKeys(all(slug))), ask(files.getAll(all(slug)))]);
            return JSON.stringify(Object.fromEntries(keys.map((k, n) => [k[1], bytes[n]]).filter(([path]) => text(path)).map(([path, b]) => [path, read.decode(b)])));
        },
        picture: async (slug, path) => await ask((await db).transaction("files").objectStore("files").get([slug, path])) ?? null,
        begin: () => { coming = new Map(); },
        add: (path, bytes) => { coming.set(path, bytes); },
        // All of it or nothing, so a phone that is switched off halfway still has the campaign as it was. A text that another tab changed
        // since this one read it stops all of it. Then the answer names those texts, and "*" for what is known about the campaign itself.
        async save(slug, json, rev, texts, gone) {
            const pictures = coming;
            coming = new Map();
            const t = (await db).transaction(["campaigns", "files"], "readwrite"), campaigns = t.objectStore("campaigns"), files = t.objectStore("files");
            const done = new Promise((ok, failed) => { t.oncomplete = ok; t.onerror = t.onabort = () => failed(t.error ?? new Error("The browser stopped saving.")); });
            done.catch(() => { });
            const [now, ...there] = await Promise.all([ask(campaigns.get(slug)), ...texts.map(x => ask(files.get([slug, x.path])))]);
            const clashes = texts.filter((x, n) => (there[n] ? read.decode(there[n]) : null) !== x.was).map(x => x.path);
            if (json ? (now?.rev ?? 0) !== rev : !now) clashes.push("*");
            if (clashes.length) { await done; return { rev, clashes }; }
            for (const x of texts) if (x.now === null) files.delete([slug, x.path]); else files.put(write.encode(x.now), [slug, x.path]);
            for (const path of gone) files.delete([slug, path]);
            for (const [path, bytes] of pictures) files.put(bytes, [slug, path]);
            const next = (now?.rev ?? 0) + 1;
            campaigns.put({ ...(json ? JSON.parse(json) : now), rev: next });
            await done;
            tabs?.postMessage(slug);
            return { rev: next, clashes };
        },
        // Asks the browser not to clear it when space runs low. It decides that itself, mostly without asking anyone.
        async persist() { try { return await navigator.storage.persist(); } catch { return false; } },
        async remove(slug) {
            await change((campaigns, files) => { campaigns.delete(slug); files.delete(all(slug)); });
            await folder.forget(slug);
            tabs?.postMessage(slug);
        },
        get: name => { try { return localStorage.getItem(name); } catch { return null; } },
        set: (name, value) => localStorage.setItem(name, value),
        download(name, bytes) {
            const link = Object.assign(document.createElement("a"), { href: URL.createObjectURL(new Blob([bytes], { type: "application/zip" })), download: name });
            link.click();
            setTimeout(() => URL.revokeObjectURL(link.href), 60000);
        },
        // Whether the app itself is on the device and opens without a connection.
        async ready() {
            if (!("serviceWorker" in navigator)) return false;
            return Boolean((await navigator.serviceWorker.getRegistration())?.active);
        },
    };
})();

// A folder that the GM chose for a campaign. The browser only lets some browsers on a PC do this, and can ask the GM again after a while.
// The handles have a database of their own, because pictures.js opens the other one by its version.
window.folder = (() => {
    const ask = r => new Promise((done, failed) => { r.onsuccess = () => done(r.result); r.onerror = () => failed(r.error); });
    const db = new Promise((done, failed) => {
        const r = indexedDB.open("campaign-loom-folders", 1);
        r.onupgradeneeded = () => r.result.createObjectStore("folders");
        r.onsuccess = () => done(r.result);
        r.onerror = () => failed(r.error);
    });
    db.catch(() => { });
    const store = async mode => (await db).transaction("folders", mode).objectStore("folders");
    const folders = new Map();
    const known = async slug => {
        if (!folders.has(slug)) folders.set(slug, await ask((await store("readonly")).get(slug)) ?? null);
        return folders.get(slug);
    };
    const inside = async (slug, path, create) => {
        const parts = path.split("/"), name = parts.pop();
        let at = await known(slug);
        for (const p of parts) at = await at.getDirectoryHandle(p, { create });
        return [at, name];
    };
    const missing = e => e.name === "NotFoundError";
    const here = async at => { const names = []; for await (const [name, h] of at.entries()) names.push([name, h]); return names; };
    let picked = null;
    return {
        can: () => "showDirectoryPicker" in window,
        // For a campaign that is here already, an empty folder is used as it is. In any other one it gets a folder of its own.
        async pick(slug) {
            let at;
            try { at = await showDirectoryPicker({ id: "campaign-loom", mode: "readwrite" }); }
            catch (e) { if (e.name === "AbortError") return { state: "cancelled" }; return { state: "refused" }; }
            let names = (await here(at)).map(n => n[0]);
            if (slug && !names.includes("campaign.md") && names.length) {
                try { at = await at.getDirectoryHandle(slug, { create: true }); } catch { return { state: "taken", name: `${at.name}/${slug}` }; }
                names = (await here(at)).map(n => n[0]);
            }
            const has = names.includes("campaign.md");
            if (slug && names.length) return { state: has ? "campaign" : "taken", name: at.name };
            if (!slug && !has) return { state: "none", name: at.name };
            for (const [other] of await this.all()) if (await at.isSameEntry(await known(other))) return { state: "used", name: other };
            picked = at;
            return { state: "ok", name: at.name };
        },
        async all() {
            const s = await store("readonly"), [keys, values] = await Promise.all([ask(s.getAllKeys()), ask(s.getAll())]);
            return keys.map((k, n) => [k, values[n]]);
        },
        async use(slug) { await ask((await store("readwrite")).put(picked, slug)); folders.set(slug, picked); },
        async forget(slug) { try { await ask((await store("readwrite")).delete(slug)); } catch { } folders.delete(slug); },
        // "granted", or "prompt" if the GM has to press something first.
        async state(slug, asking) {
            const at = await known(slug);
            if (!at) return "gone";
            const how = { mode: "readwrite" };
            try { return asking ? await at.requestPermission(how) : await at.queryPermission(how); } catch { return "prompt"; }
        },
        async list(slug, kinds) {
            const found = [], at = await known(slug);
            const add = async (h, path) => { const f = await h.getFile(); found.push({ path, stamp: `${f.lastModified} ${f.size}` }); };
            const jobs = [];
            for (const [name, h] of await here(at)) {
                if (h.kind === "file") jobs.push(add(h, name));
                else if (kinds.includes(name)) for (const [n, f] of await here(h)) if (f.kind === "file") jobs.push(add(f, `${name}/${n}`));
            }
            await Promise.all(jobs);
            return found;
        },
        async read(slug, path) {
            const [at, name] = await inside(slug, path);
            return new Uint8Array(await (await (await at.getFileHandle(name)).getFile()).arrayBuffer());
        },
        // Only if the file is still the one that was looked at. The stamp is null if there was none, or only an empty one: see FolderPlace.cs.
        async write(slug, path, bytes, stamp) {
            const [at, name] = await inside(slug, path, true);
            let now = null;
            try { const f = await (await at.getFileHandle(name)).getFile(); now = `${f.lastModified} ${f.size}`; } catch (e) { if (!missing(e)) throw e; }
            if (now !== stamp && !(stamp === null && now.endsWith(" 0"))) return null;
            if (!bytes) { if (now !== null) await at.removeEntry(name); return ""; }
            const h = await at.getFileHandle(name, { create: true }), to = await h.createWritable();
            // The browser puts it in place only once all of it is there.
            await to.write(bytes);
            await to.close();
            const f = await h.getFile();
            return `${f.lastModified} ${f.size}`;
        },
    };
})();

// What notes.js and the pages expect. On a PC, App.razor has it.
window.studio = {
    follow: (e, always) => { if (e && (always || e.getBoundingClientRect().top < innerHeight + 300)) e.scrollIntoView({ block: "nearest" }); },
    toEnd: e => { if (e) e.scrollTop = e.scrollHeight; },
    enterSends: e => { if (e.key === "Enter" && !e.shiftKey && e.target.tagName === "TEXTAREA") e.preventDefault(); },
    // There is no server to send a picture to, so the app itself takes it.
    async picture(slug, blob) {
        const { text, problem } = await studio.app.invokeMethodAsync("Picture", slug, new Uint8Array(await blob.arrayBuffer()));
        if (problem) throw new Error(problem);
        return text;
    },
    start(net) { studio.app = net; device.watch(net); },
};

// A new version downloads by itself, and starts when the GM says so or the app is opened the next time.
if ("serviceWorker" in navigator) (async () => {
    const r = await navigator.serviceWorker.register("service-worker.js", { updateViaCache: "none" });
    const offer = () => { if (r.waiting && navigator.serviceWorker.controller) document.getElementById("newer").hidden = false; };
    offer();
    r.addEventListener("updatefound", () => r.installing?.addEventListener("statechange", offer));
    document.getElementById("newer").querySelector("button").addEventListener("click", () => {
        navigator.serviceWorker.addEventListener("controllerchange", () => location.reload(), { once: true });
        r.waiting?.postMessage("start");
    });
})().catch(e => console.warn("This browser can't keep the app for use without internet.", e));

// The notes box belongs to the browser while the GM writes, so typing never waits for the server.
// Text goes to the file through .NET. Until that works it is also kept in this browser.
(() => {
    const open = new WeakMap();
    // The app's old name. Notes that aren't saved yet are kept under it.
    const store = key => `gm-studio:notes:${key}`;
    const read = key => { try { return JSON.parse(localStorage.getItem(store(key))); } catch { return null; } };
    const keep = s => { try { localStorage.setItem(store(s.key), JSON.stringify({ text: s.box.value, basis: s.saved })); } catch { } };
    const forget = key => { try { localStorage.removeItem(store(key)); } catch { } };

    function save(s) {
        clearTimeout(s.timer);
        // A journal entry is saved by its own button. Until then its text is only kept here.
        if (!s.net) return;
        // One at a time, so an older text can't land after a newer one.
        s.saving = (s.saving ?? Promise.resolve()).then(async () => {
            const text = s.box.value;
            if (text === s.saved) { forget(s.key); return; }
            try {
                if (!await s.net.invokeMethodAsync("Save", text)) return;
                s.saved = text;
                if (s.box.value === text) forget(s.key); else keep(s);
            } catch { /* The connection is gone. The kept text comes back when the page is next opened. */ }
        });
        return s.saving;
    }

    // Where the caret is on screen, measured with a hidden copy of the text before it.
    function caret(box, at) {
        const copy = document.createElement("div"), style = getComputedStyle(box);
        for (const p of ["font", "lineHeight", "letterSpacing", "padding", "border", "boxSizing", "tabSize"]) copy.style[p] = style[p];
        Object.assign(copy.style, { position: "absolute", visibility: "hidden", whiteSpace: "pre-wrap", overflowWrap: "break-word", width: `${box.offsetWidth}px`, top: 0 });
        copy.textContent = box.value.slice(0, at);
        const mark = copy.appendChild(document.createElement("span"));
        mark.textContent = "\u200b";
        box.parentNode.appendChild(copy);
        const spot = { left: mark.offsetLeft, top: mark.offsetTop + mark.offsetHeight - box.scrollTop };
        copy.remove();
        return spot;
    }

    // The names of existing pages in what is being written. Links are left out, because the GM meant those.
    function point(s) {
        const text = s.box.value.replace(/\[\[[^\]\n]*(\]\]|$)/gm, " "), found = new Map();
        if (s.find) for (const [hit] of text.matchAll(s.find)) {
            const n = s.known.get(hit.toLowerCase());
            if (n && (hit[0] !== hit[0].toLowerCase() || n.word[0] === n.word[0].toLowerCase())) found.set(n.page, n);
        }
        if (!found.size) { s.line?.remove(); s.line = null; return; }
        if (!s.line) {
            s.line = document.createElement("p");
            s.line.className = "mentions";
            s.line.setAttribute("role", "status");
            s.box.after(s.line);
        }
        const now = JSON.stringify([...found.values()]);
        if (s.line.dataset.now === now) return;
        s.line.dataset.now = now;
        s.line.replaceChildren("Names you're using: ", ...[...found.values()].flatMap(n => {
            const name = document.createElement("span");
            name.textContent = n.page;
            if (n.style) { name.className = "tinted"; name.style.cssText = n.style; }
            return [name, " "];
        }));
    }

    function learn(s, names) {
        s.names = names.links;
        s.known = new Map(names.words.map(n => [n.word.toLowerCase(), n]));
        const words = names.words.map(n => n.word.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")).sort((a, b) => b.length - a.length);
        s.find = words.length ? new RegExp(`(?<![\\p{L}\\p{N}_])(?:${words.join("|")})(?![\\p{L}\\p{N}_])`, "giu") : null;
        point(s);
    }

    function hide(s) {
        s.list?.remove();
        s.list = null;
        s.box.removeAttribute("aria-activedescendant");
    }

    function suggest(s) {
        const { box } = s, at = box.selectionStart;
        const typed = at === box.selectionEnd && box.value.slice(0, at).match(/\[\[([^\[\]|\n]*)$/);
        if (!typed) return hide(s);
        const q = typed[1].trim().toLowerCase();
        const rank = n => n === q ? 0 : n.startsWith(q) ? 1 : 2;
        s.found = s.names.filter(n => n.name.toLowerCase().includes(q))
            .sort((a, b) => rank(a.name.toLowerCase()) - rank(b.name.toLowerCase()) || a.name.localeCompare(b.name)).slice(0, 8);
        if (q && !s.names.some(n => n.name.toLowerCase() === q)) s.found.push({ name: typed[1].trim(), kind: "New page", link: `[[${typed[1].trim()}]]` });
        if (!s.found.length) return hide(s);
        s.from = at - typed[0].length;
        s.active = 0;
        if (!s.list) {
            s.list = document.createElement("ul");
            s.list.className = "suggest";
            s.list.id = "suggest";
            s.list.setAttribute("role", "listbox");
            s.list.setAttribute("aria-label", "Pages to link to");
            box.parentNode.appendChild(s.list);
        }
        s.list.replaceChildren(...s.found.map((n, i) => {
            const li = document.createElement("li"), kind = document.createElement("span");
            li.id = `suggest-${i}`;
            li.setAttribute("role", "option");
            const name = document.createElement("b");
            name.textContent = n.name;
            if (n.style) { name.className = "tinted"; name.style.cssText = n.style; }
            kind.textContent = n.kind;
            li.append(name, kind);
            li.onmousedown = e => { e.preventDefault(); pick(s, i); };
            return li;
        }));
        const spot = caret(box, s.from);
        s.list.style.top = `${spot.top + 4}px`;
        s.list.style.left = `${Math.max(0, Math.min(spot.left, box.offsetWidth - s.list.offsetWidth))}px`;
        mark(s);
    }

    function mark(s) {
        [...s.list.children].forEach((li, i) => li.setAttribute("aria-selected", i === s.active));
        s.list.children[s.active].scrollIntoView({ block: "nearest" });
        s.box.setAttribute("aria-activedescendant", `suggest-${s.active}`);
    }

    function pick(s, i) {
        const { box } = s, link = s.found[i].link;
        let end = box.selectionStart;
        if (box.value.startsWith("]]", end)) end += 2;
        box.setSelectionRange(s.from, end);
        // insertText keeps undo working.
        if (!document.execCommand("insertText", false, link)) {
            box.setRangeText(link, s.from, end, "end");
            box.dispatchEvent(new Event("input"));
        }
        hide(s);
    }

    window.notes = {
        hasDraft: key => !!read(key),
        open(box, net, key, text, names, quiet) {
            const draft = read(key);
            const s = { box, net, key, saved: draft?.basis ?? text };
            open.set(box, s);
            box.value = draft?.text ?? text;
            learn(s, names);
            box.setAttribute("aria-autocomplete", "list");
            box.addEventListener("input", () => {
                keep(s);
                suggest(s);
                point(s);
                clearTimeout(s.timer);
                s.timer = setTimeout(() => save(s), 600);
            });
            box.addEventListener("click", () => suggest(s));
            box.addEventListener("blur", () => { hide(s); save(s); });
            box.addEventListener("keydown", e => {
                if (!s.list) {
                    if (e.key === "Enter" && (e.ctrlKey || e.metaKey)) box.form?.requestSubmit();
                    return;
                }
                const step = { ArrowDown: 1, ArrowUp: -1 }[e.key];
                if (step) { s.active = (s.active + step + s.found.length) % s.found.length; mark(s); }
                else if (e.key === "Enter" || e.key === "Tab") pick(s, s.active);
                else if (e.key === "Escape") hide(s);
                else return;
                e.preventDefault();
            });
            if (!quiet) box.focus();
            return draft;
        },
        flush(box, always) {
            const s = open.get(box);
            if (!s) return;
            if (always) s.saved = null;
            return save(s);
        },
        names: (box, names) => { if (open.has(box)) learn(open.get(box), names); },
        follow(box, text) {
            const s = open.get(box);
            if (!s || box.value !== s.saved) return false;
            const at = box.selectionStart;
            box.value = s.saved = text;
            box.setSelectionRange(at, at);
            point(s);
            return true;
        },
        replace(box, text) {
            const s = open.get(box);
            if (!s) return;
            clearTimeout(s.timer);
            box.value = s.saved = text;
            forget(s.key);
            point(s);
        },
        // Something for the GM to check and correct. It counts as typed, so it isn't lost before it is saved.
        suggest(box, text) {
            box.value = text;
            box.dispatchEvent(new Event("input", { bubbles: true }));
        },
        text: box => box.value,
    };

    // Pictures go to the campaign's images folder, and the entry gets a link to the file.
    async function send(slug, blob) {
        const r = await fetch(`/image/${encodeURIComponent(slug)}`, { method: "POST", body: blob, headers: { "X-Gm-Studio": "1" } });
        const text = await r.text();
        if (!r.ok) throw new Error(text || "The picture wasn't saved.");
        return text;
    }
    async function picture(box, blob) {
        const s = open.get(box);
        if (!s) return;
        const slug = s.key.split("/")[0], editor = box.closest(".editor");
        editor.classList.add("busy");
        try {
            const text = await (window.studio.picture ?? send)(slug, blob);
            const at = box.selectionStart, before = at && box.value[at - 1] !== "\n" ? "\n\n" : "";
            box.setRangeText(`${before}${text}\n\n`, at, box.selectionEnd, "end");
            box.dispatchEvent(new Event("input"));
            box.focus();
        } catch (e) { alert(e.message); }
        finally { editor.classList.remove("busy"); }
    }
    const image = list => [...list ?? []].find(f => f.type.startsWith("image/"));
    addEventListener("paste", e => {
        const file = e.target.matches?.(".editor textarea") && image(e.clipboardData?.files);
        if (file) { e.preventDefault(); picture(e.target, file); }
    });
    addEventListener("dragover", e => { if (e.target.matches?.(".editor textarea") && e.dataTransfer.types.includes("Files")) e.preventDefault(); });
    addEventListener("drop", e => {
        const file = e.target.matches?.(".editor textarea") && image(e.dataTransfer?.files);
        if (file) { e.preventDefault(); picture(e.target, file); }
    });

    function draw(box) {
        const pad = document.createElement("dialog"), strokes = [];
        pad.className = "pad";
        pad.innerHTML = `<canvas width="1600" height="1000" aria-label="Drawing"></canvas><div><button type="button" data-do="undo">Undo</button><button type="button" data-do="cancel">Cancel</button><button type="button" class="go" data-do="add">Add to the entry</button></div>`;
        const canvas = pad.firstChild, pen = canvas.getContext("2d");
        const paint = () => {
            pen.fillStyle = "#f7f5ef"; pen.fillRect(0, 0, 1600, 1000);
            Object.assign(pen, { strokeStyle: "#1c2426", lineWidth: 5, lineCap: "round", lineJoin: "round" });
            for (const line of strokes) { pen.beginPath(); line.forEach(([x, y], i) => i ? pen.lineTo(x, y) : pen.moveTo(x, y)); if (line.length === 1) pen.lineTo(line[0][0] + .1, line[0][1]); pen.stroke(); }
        };
        const spot = e => { const r = canvas.getBoundingClientRect(); return [(e.clientX - r.left) * 1600 / r.width, (e.clientY - r.top) * 1000 / r.height]; };
        canvas.onpointerdown = e => { canvas.setPointerCapture(e.pointerId); strokes.push([spot(e)]); paint(); };
        canvas.onpointermove = e => { if (e.buttons && strokes.length) { strokes.at(-1).push(spot(e)); paint(); } };
        pad.onclick = e => {
            const what = e.target.dataset?.do;
            if (what === "undo") { strokes.pop(); paint(); }
            if (what === "cancel") pad.close();
            if (what === "add") { if (strokes.length) canvas.toBlob(b => picture(box, b)); pad.close(); }
        };
        pad.onclose = () => pad.remove();
        document.body.append(pad);
        paint();
        pad.showModal();
    }
    addEventListener("click", e => {
        const button = e.target.closest?.("[data-draw]");
        const box = button?.closest(".compose, .entry")?.querySelector("textarea");
        if (box) draw(box);
    });

    // Turns a selection on the page into its place in the entry's file. The server marks each piece of text with where it starts.
    const watched = new WeakMap();
    function selected() {
        const sel = getSelection();
        if (!sel.rangeCount || sel.isCollapsed) return null;
        const range = sel.getRangeAt(0);
        const entry = n => (n.nodeType === 1 ? n : n.parentElement)?.closest("[data-entry]");
        const home = entry(range.startContainer) ?? entry(range.endContainer);
        if (!home) return null;
        let start = -1, end = -1;
        for (const piece of home.querySelectorAll("[data-at]")) {
            if (!range.intersectsNode(piece)) continue;
            const at = +piece.dataset.at, len = +(piece.dataset.len ?? piece.textContent.length), text = piece.firstChild;
            // A link is taken whole.
            const whole = piece.dataset.len !== undefined;
            const from = !whole && range.startContainer === text ? range.startOffset : 0;
            const to = !whole && range.endContainer === text ? range.endOffset : len;
            if (to <= from) continue;
            if (start < 0) start = at + from;
            end = at + to;
        }
        return start < 0 ? null : { id: home.dataset.entry, start, end };
    }
    window.journal = {
        watch(root, net) {
            let timer, last = "";
            const changed = () => {
                clearTimeout(timer);
                timer = setTimeout(() => {
                    const s = selected();
                    if (s && !root.contains(document.querySelector(`[data-entry="${CSS.escape(s.id)}"]`))) return;
                    const now = JSON.stringify(s);
                    if (now === last) return;
                    last = now;
                    net.invokeMethodAsync("Selected", s?.id ?? null, s?.start ?? 0, s?.end ?? 0).catch(() => { });
                }, 200);
            };
            // Pressing a button must not lose the selection it is about.
            const hold = e => { if (e.target.closest("[data-promote]")) e.preventDefault(); };
            document.addEventListener("selectionchange", changed);
            root.addEventListener("mousedown", hold);
            watched.set(root, () => { root.arrowsWatch?.disconnect(); clearTimeout(timer); document.removeEventListener("selectionchange", changed); });
        },
        stop(root) { watched.get(root)?.(); },
        // Draws the line from "Now prep" down to the card of what it became. Only the first card under a text has a clear way up.
        arrows(root) {
            const place = () => root.querySelectorAll(".prose + .became-card").forEach(card => {
                const open = card.querySelector("a.open")?.getAttribute("href");
                const mark = [...card.previousElementSibling.querySelectorAll("a.became")].filter(a => a.getAttribute("href") === open).pop();
                if (!mark) { delete card.dataset.arrow; return; }
                const from = mark.getBoundingClientRect(), to = card.getBoundingClientRect();
                card.style.setProperty("--x", `${from.left + from.width / 2 - to.left - 7}px`);
                const words = document.createRange(), x = from.left + from.width / 2;
                words.selectNodeContents(card.previousElementSibling);
                const crossed = [...words.getClientRects()].some(r => r.top >= from.bottom - 4 && r.left < x + 4 && r.right > x - 4 && r.height < 40);
                card.style.setProperty("--h", `${crossed ? 11 : Math.max(9, to.top - from.bottom)}px`);
                card.dataset.arrow = "";
            });
            place();
            if (root.arrowsWatch) return;
            root.arrowsWatch = new ResizeObserver(place);
            root.arrowsWatch.observe(root);
        },
        show(id, flash = true) {
            const spot = document.getElementById(id);
            if (!spot) return;
            spot.scrollIntoView({ block: "nearest" });
            if (!flash) return;
            spot.classList.remove("shown");
            requestAnimationFrame(() => spot.classList.add("shown"));
        },
    };

    Object.assign(window.studio, {
        finder(net) { this.net = net; },
        find() { studio.net?.invokeMethodAsync("Open").catch(() => { }); },
        keepCaret(e) { if (["ArrowUp", "ArrowDown", "Enter"].includes(e.key)) e.preventDefault(); },
    });
    addEventListener("keydown", e => {
        if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") { e.preventDefault(); studio.find(); }
    });
    addEventListener("click", e => { if (e.target.closest?.("[data-find]")) studio.find(); });

    // Whether the GM hid the chat. Kept in this browser, for every page and campaign.
    const chatKey = "gm-studio:chat-hidden";
    const hideChat = hide => {
        document.documentElement.classList.toggle("chat-hidden", hide);
        try { if (hide) localStorage.setItem(chatKey, "1"); else localStorage.removeItem(chatKey); } catch { }
    };
    studio.showChat = () => hideChat(false);
    try { hideChat(localStorage.getItem(chatKey) !== null); } catch { }
    addEventListener("click", e => {
        const button = e.target.closest?.("[data-chat]");
        if (!button) return;
        const hide = button.dataset.chat === "hide";
        hideChat(hide);
        // The button just used is gone, so the keyboard goes on from the one that undoes it.
        button.parentNode.querySelector(`[data-chat=${hide ? "show" : "hide"}]`).focus();
        // On a phone the chat is below the page, and opens further down than the screen reaches.
        if (!hide) button.parentNode.scrollIntoView({ block: "nearest" });
    });
})();

// Small browser helpers: text measuring, the draggable border of the story column, the draft kept in this browser.
window.taskGraph = {
    // The document being edited lives only in this browser until it is saved elsewhere.
    loadDraft() {
        try {
            const text = localStorage.getItem("taskgraph.draft.v2");
            return text ? { text, name: localStorage.getItem("taskgraph.draftName.v2") || "" } : null;
        } catch { return null; }
    },

    saveDraft(text, name) {
        try {
            localStorage.setItem("taskgraph.draft.v2", text);
            localStorage.setItem("taskgraph.draftName.v2", name || "");
        } catch { }
    },

    clearDraft() {
        try { localStorage.removeItem("taskgraph.draft.v2"); localStorage.removeItem("taskgraph.draftName.v2"); } catch { }
    },

    // Widest of the given texts in the given CSS font, in pixels (after web fonts have loaded).
    async textWidth(texts, font) {
        await document.fonts.ready;
        const ctx = (this._canvas ??= document.createElement("canvas")).getContext("2d");
        ctx.font = font;
        return Math.max(0, ...texts.map(t => ctx.measureText(t).width));
    },

    savedLabelWidth() {
        try { return parseFloat(localStorage.getItem("taskgraph.labelWidth")) || 0; } catch { return 0; }
    },

    saveLabelWidth(width) {
        try { localStorage.setItem("taskgraph.labelWidth", String(width)); } catch { }
    },

    // Dragging the handle reports the new width to .NET once per animation frame.
    resizer(handle, dotnet, min, max) {
        let startX = 0, startW = 0, next = 0, frame = 0;
        handle.addEventListener("pointerdown", e => {
            startX = e.clientX;
            startW = next = parseFloat(handle.dataset.width);
            handle.setPointerCapture(e.pointerId);
            handle.classList.add("drag");
            e.preventDefault();
        });
        handle.addEventListener("pointermove", e => {
            if (!handle.hasPointerCapture(e.pointerId)) return;
            next = Math.round(Math.min(max, Math.max(min, startW + e.clientX - startX)));
            frame ||= requestAnimationFrame(() => { frame = 0; dotnet.invokeMethodAsync("OnLabelWidth", next); });
        });
        const end = e => {
            if (!handle.hasPointerCapture(e.pointerId)) return;
            handle.releasePointerCapture(e.pointerId);
            handle.classList.remove("drag");
            this.saveLabelWidth(next);
        };
        handle.addEventListener("pointerup", end);
        handle.addEventListener("pointercancel", end);
    }
};

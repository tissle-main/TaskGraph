// Small browser helpers for the diagram: text measuring and the draggable border of the story column.
window.taskGraph = {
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

// Tells Blazor the width of the diagram area, so columns can fill the screen.
window.taskGraph = {
    observeWidth(el, dotnet) {
        const ro = new ResizeObserver(entries => {
            dotnet.invokeMethodAsync("OnStageWidth", Math.floor(entries[0].contentRect.width));
        });
        ro.observe(el);
        el._taskGraphObserver = ro;
    },
    unobserve(el) {
        el?._taskGraphObserver?.disconnect();
    }
};

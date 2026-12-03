window.ragChatComposer = (() => {
    const handlers = new WeakMap();

    function initialize(textarea, dotNetRef) {
        if (!textarea || handlers.has(textarea)) {
            return;
        }

        const handler = event => {
            if (event.key === "Enter" && !event.shiftKey && !event.repeat) {
                event.preventDefault();
                dotNetRef.invokeMethodAsync("HandleComposerEnterAsync");
            }
        };

        textarea.addEventListener("keydown", handler);
        handlers.set(textarea, handler);
    }

    function dispose(textarea) {
        if (!textarea) {
            return;
        }

        const handler = handlers.get(textarea);
        if (!handler) {
            return;
        }

        textarea.removeEventListener("keydown", handler);
        handlers.delete(textarea);
    }

    function scrollToLatest(endElement, behavior) {
        if (!endElement) {
            return;
        }

        endElement.scrollIntoView({ behavior: behavior || "auto", block: "end" });
    }

    return {
        initialize,
        dispose,
        scrollToLatest
    };
})();

// the only js of the panel: the clipboard, the scrolling of the chat and the client the panel acts for

// copies a text to the clipboard
window.daraCopy = async (text) => {
    try {
        await navigator.clipboard.writeText(text);
        return true;
    } catch {
        return false;
    }
};

// a chat stays at its newest message while its content grows, until the user scrolls up to read
window.daraChat = {
    follow: (scroller, content) => {
        const nearEnd = 40;
        let atEnd = true;
        scroller.addEventListener("scroll", () => {
            atEnd = scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < nearEnd;
        });
        new ResizeObserver(() => {
            if (atEnd) {
                window.daraChat.toEnd(scroller);
            }
        }).observe(content);
    },
    toEnd: (scroller) => {
        scroller.scrollTop = scroller.scrollHeight;
    }
};

// the client the panel acts for, kept for this tab only
window.daraActing = {
    load: () => sessionStorage.getItem("dara.actingClient"),
    save: (clientId) => sessionStorage.setItem("dara.actingClient", clientId),
    forget: () => sessionStorage.removeItem("dara.actingClient")
};

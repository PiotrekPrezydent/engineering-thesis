// the only js of the panel: the clipboard, the end of the chat and the client the panel acts for

// copies a text to the clipboard
window.daraCopy = async (text) => {
    try {
        await navigator.clipboard.writeText(text);
        return true;
    } catch {
        return false;
    }
};

// shows the newest message of a chat
window.daraScrollToEnd = (element) => {
    if (element) {
        element.scrollTop = element.scrollHeight;
    }
};

// the client the panel acts for, kept for this tab only
window.daraActing = {
    load: () => sessionStorage.getItem("dara.actingClient"),
    save: (clientId) => sessionStorage.setItem("dara.actingClient", clientId),
    forget: () => sessionStorage.removeItem("dara.actingClient")
};

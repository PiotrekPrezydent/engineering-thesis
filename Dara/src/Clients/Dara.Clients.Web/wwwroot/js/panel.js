// the only js of the panel: the clipboard and the client the panel acts for

// copies a text to the clipboard
window.daraCopy = async (text) => {
    try {
        await navigator.clipboard.writeText(text);
        return true;
    } catch {
        return false;
    }
};

// the client the panel acts for, kept for this tab only
window.daraActing = {
    load: () => sessionStorage.getItem("dara.actingClient"),
    save: (clientId) => sessionStorage.setItem("dara.actingClient", clientId),
    forget: () => sessionStorage.removeItem("dara.actingClient")
};

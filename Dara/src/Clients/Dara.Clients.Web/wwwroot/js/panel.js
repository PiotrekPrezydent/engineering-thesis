// the only js of the panel: copy a text to the clipboard
window.daraCopy = async (text) => {
    try {
        await navigator.clipboard.writeText(text);
        return true;
    } catch {
        return false;
    }
};

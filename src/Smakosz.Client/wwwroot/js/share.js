window.shareLink = async function (title, url) {
    if (typeof navigator.share === 'function') {
        try {
            await navigator.share({ title, url });
            return 'shared';
        } catch (error) {
            if (error.name === 'AbortError') return 'cancelled';
        }
    }

    try {
        await navigator.clipboard.writeText(url);
        return 'copied';
    } catch {
        return 'manual';
    }
};

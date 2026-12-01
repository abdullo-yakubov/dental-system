window.dentalGlobalSearch = (function () {
    let dotnetRef = null;
    let listenerAttached = false;

    function onKeyDown(e) {
        const isShortcut = (e.ctrlKey || e.metaKey) && (e.key === 'k' || e.key === 'K');
        if (!isShortcut || !dotnetRef) return;

        e.preventDefault();
        dotnetRef.invokeMethodAsync('OnGlobalSearchShortcut');
    }

    return {
        start: function (ref) {
            dotnetRef = ref;
            if (!listenerAttached) {
                document.addEventListener('keydown', onKeyDown);
                listenerAttached = true;
            }
        },
        stop: function () {
            if (listenerAttached) {
                document.removeEventListener('keydown', onKeyDown);
                listenerAttached = false;
            }
            dotnetRef = null;
        }
    };
})();

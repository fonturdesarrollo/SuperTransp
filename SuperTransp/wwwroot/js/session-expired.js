// Opens the login when an AJAX request is rejected because the session expired (header set by RequireSessionFilter).
// Added to every view by MaintenanceWatcherTagHelperComponent.
(function () {
    var loginUrl = document.currentScript.dataset.loginUrl;
    var leaving = false;

    function openLogin() {
        if (leaving) return;
        leaving = true;

        alert('La sesión expiró. Inicie sesión nuevamente.');
        // The error alerts of the page and "Unsaved changes" must not hold the navigation
        window.alert = function () { };
        if (window.jQuery) window.jQuery(window).off('beforeunload');
        window.location.href = loginUrl;
    }

    if (window.jQuery) {
        window.jQuery.ajaxPrefilter(function (options, originalOptions, xhr) {
            xhr.fail(function () {
                if (xhr.getResponseHeader('X-Session-Expired') === '1') openLogin();
            });
        });
    }

    var previousFetch = window.fetch;
    window.fetch = function () {
        return previousFetch.apply(window, arguments).then(function (res) {
            if (res.headers.get('X-Session-Expired') === '1') openLogin();
            return res;
        });
    };
})();

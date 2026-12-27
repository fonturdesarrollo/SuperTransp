// Checks whether maintenance mode changed since this page was rendered and, if so, opens the page again: the server answers
// the same URL with the maintenance view or with the real page. Added to every view by MaintenanceWatcherTagHelperComponent.
(function () {
    // Pages loaded inside an iframe (downloads) are handled by the page that contains them
    if (window.top !== window.self) return;

    var VISIBLE_INTERVAL_MS = 1000;
    var HIDDEN_INTERVAL_MS = 15000;
    var REQUEST_TIMEOUT_MS = 5000;
    // Wait before trying again when the navigation did not happen (slow page, lost connection)
    var NAVIGATION_RETRY_MS = 30000;

    var settings = document.currentScript.dataset;
    var pageIsMaintenance = settings.active === 'true';
    var nativeFetch = window.fetch;
    var checking = false;
    var leavingSince = 0;
    var timer = null;

    // Always a plain GET: location.reload() would resubmit a posted form.
    function openCurrentPage() {
        var target = window.location.pathname + window.location.search;

        if (settings.returnToReferrer === 'true') {
            // This URL received a form or downloads a file: go back to the page that led to it.
            var cameFromHere = document.referrer.indexOf(window.location.origin + '/') === 0;
            target = cameFromHere ? document.referrer.split('#')[0] : settings.homeUrl;
        }

        window.location.replace(target);
    }

    // Automatic change of page: nothing on this one may stop it.
    function leave() {
        if (leavingSince && Date.now() - leavingSince < NAVIGATION_RETRY_MS) return;
        leavingSince = Date.now();

        // An error alert of a blocked request would hold the navigation until the user closes it
        window.alert = function () { };
        // "Unsaved changes" would ask the user for confirmation
        if (window.jQuery) window.jQuery(window).off('beforeunload');
        openCurrentPage();
    }

    function schedule() {
        clearTimeout(timer);
        timer = setTimeout(check, document.hidden ? HIDDEN_INTERVAL_MS : VISIBLE_INTERVAL_MS);
    }

    function check() {
        if (checking) return;
        checking = true;

        var controller = new AbortController();
        var timeout = setTimeout(function () { controller.abort(); }, REQUEST_TIMEOUT_MS);

        nativeFetch.call(window, settings.statusUrl, { cache: 'no-store', credentials: 'omit', signal: controller.signal })
            .then(function (res) {
                if (!res.ok) throw new Error('HTTP ' + res.status);
                return res.json();
            })
            .then(function (status) {
                if (status.active !== pageIsMaintenance) leave();
            })
            .catch(function () {
                // Server restarting or network down: try again on the next check.
            })
            .finally(function () {
                clearTimeout(timeout);
                checking = false;
                schedule();
            });
    }

    schedule();

    // Background tabs check less often, and Back can restore an old page.
    document.addEventListener('visibilitychange', function () {
        if (document.hidden) schedule();
        else check();
    });
    window.addEventListener('pageshow', function (e) {
        if (!e.persisted) return;
        leavingSince = 0;
        check();
    });

    // A request blocked by maintenance switches the page at once, without waiting for the next check.
    if (!pageIsMaintenance) {
        if (window.jQuery) {
            window.jQuery.ajaxPrefilter(function (options, originalOptions, xhr) {
                xhr.fail(function () {
                    if (xhr.getResponseHeader('X-Maintenance') === '1') leave();
                });
            });
        }

        window.fetch = function () {
            return nativeFetch.apply(window, arguments).then(function (res) {
                if (res.headers.get('X-Maintenance') === '1') leave();
                return res;
            });
        };
    }

    var retryButton = document.getElementById('maintenanceRetry');
    if (retryButton) retryButton.addEventListener('click', openCurrentPage);
})();

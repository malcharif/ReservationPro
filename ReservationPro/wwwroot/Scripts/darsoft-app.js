/*
 * Darsoft -- loader (ported from SecureDocs).
 * Shows a thin progress bar at once and a "loading" card if the work takes more than a moment:
 *   - opening another page (links) and sending a form  -> the card also blocks the page (no double submit)
 *   - AJAX calls (tables, delete buttons)               -> the card only informs, the page stays usable
 *   - fetch() calls (uploads)                           -> the bar only (those screens show their own progress)
 * Plain JavaScript, no dependency (it hooks jQuery's AJAX events only when jQuery exists).
 */
(function () {
    'use strict';

    var SHOW_CARD_AFTER_MS = 350;       // quick actions never flash a card
    var GIVE_UP_AFTER_MS = 45000;       // a page that never unloads (a downloaded file) must not stay locked
    var TEXT = 'جاري تحميل البيانات…';

    var root, card, textNode;
    var counts = { page: 0, ajax: 0, fetch: 0 };
    var cardTimer = null, giveUpTimer = null;

    function build() {
        if (root) return;
        root = document.createElement('div');
        root.id = 'ds-loader';
        root.hidden = true;
        root.setAttribute('role', 'status');
        root.setAttribute('aria-live', 'polite');
        root.innerHTML =
            '<div class="ds-loader-bar"></div>' +
            '<div class="ds-loader-backdrop"></div>' +
            '<div class="ds-loader-card"><span class="ds-spinner" aria-hidden="true"></span><span class="ds-loader-text"></span></div>';
        (document.body || document.documentElement).appendChild(root);
        card = root.querySelector('.ds-loader-card');
        textNode = root.querySelector('.ds-loader-text');
        textNode.textContent = TEXT;
    }

    function total() { return counts.page + counts.ajax + counts.fetch; }

    function refresh() {
        build();
        if (total() === 0) {
            root.hidden = true;
            root.classList.remove('ds-show-card', 'ds-block');
            clearTimeout(cardTimer); cardTimer = null;
            clearTimeout(giveUpTimer); giveUpTimer = null;
            return;
        }
        root.hidden = false;
        root.classList.toggle('ds-block', counts.page > 0);
        // fetch-only activity shows the bar without the card
        if (counts.page + counts.ajax > 0 && cardTimer === null) {
            cardTimer = setTimeout(function () {
                if (counts.page + counts.ajax > 0) root.classList.add('ds-show-card');
            }, SHOW_CARD_AFTER_MS);
        }
    }

    function start(kind) {
        counts[kind]++;
        refresh();
        if (kind === 'page') {
            clearTimeout(giveUpTimer);
            giveUpTimer = setTimeout(function () { counts.page = 0; refresh(); }, GIVE_UP_AFTER_MS);
        }
    }

    function stop(kind) {
        counts[kind] = Math.max(0, counts[kind] - 1);
        if (counts.page + counts.ajax === 0) { clearTimeout(cardTimer); cardTimer = null; if (root) root.classList.remove('ds-show-card'); }
        refresh();
    }

    function reset() { counts.page = 0; counts.ajax = 0; counts.fetch = 0; refresh(); }

    // ---- opening another page ------------------------------------------------
    document.addEventListener('click', function (e) {
        if (e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        var a = e.target.closest ? e.target.closest('a[href]') : null;
        if (!a) return;
        var href = a.getAttribute('href');
        if (!href || href.charAt(0) === '#' || /^(javascript|mailto|tel|data|blob):/i.test(href)) return;
        if (a.target && a.target !== '_self') return;
        if (a.hasAttribute('download') || a.hasAttribute('data-no-loader') || a.hasAttribute('data-toggle') || a.hasAttribute('data-dismiss')) return;
        if (a.origin && a.origin !== location.origin) return;
        if (a.pathname === location.pathname && a.search === location.search && a.hash) return; // in-page anchor
        start('page');
    }, false);

    // ---- sending a form ------------------------------------------------------
    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!form || form.hasAttribute('data-no-loader')) return;
        if (form.getAttribute('data-ajax') === 'true') return;            // unobtrusive AJAX: handled by the AJAX events
        if (e.submitter && e.submitter.hasAttribute && e.submitter.hasAttribute('data-no-loader')) return;   // e.g. a button that downloads a file
        if (form.target && form.target !== '_self') return;
        // wait one tick: form validation cancels the submit, and then nothing should be shown
        setTimeout(function () { if (!e.defaultPrevented) start('page'); }, 0);
    }, false);

    // coming back with the browser's Back button must not show a stale loader
    window.addEventListener('pageshow', function (e) { if (e.persisted) reset(); });
    window.addEventListener('load', reset);

    // ---- AJAX (jQuery) -------------------------------------------------------
    function hookJQuery() {
        if (!window.jQuery) return;
        var $doc = window.jQuery(document);
        $doc.ajaxSend(function (event, xhr, settings) {
            if (settings && settings.global === false) return;
            start('ajax');
        });
        $doc.ajaxComplete(function (event, xhr, settings) {
            if (settings && settings.global === false) return;
            stop('ajax');
        });
    }

    // ---- fetch ---------------------------------------------------------------
    if (window.fetch) {
        var nativeFetch = window.fetch;
        window.fetch = function (input, init) {
            // background polling (notifications) passes { silent: true }: no loader for it
            if (init && init.silent === true) return nativeFetch.apply(this, arguments);
            start('fetch');
            var done = function () { stop('fetch'); };
            var result;
            try { result = nativeFetch.apply(this, arguments); } catch (err) { done(); throw err; }
            result.then(done, done);
            return result;
        };
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function () { build(); hookJQuery(); });
    } else {
        build(); hookJQuery();
    }
})();

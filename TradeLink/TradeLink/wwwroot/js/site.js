// TradeLink interactive UI helpers (search bar, filter drawer, carousels, edit toggle, info popover)
(function () {
    'use strict';

    // Header search toggle
    var searchToggle = document.getElementById('tl-search-toggle');
    var headerSearch = document.getElementById('tl-header-search');
    if (searchToggle && headerSearch) {
        searchToggle.addEventListener('click', function () {
            var opening = headerSearch.hidden;
            headerSearch.hidden = !opening;
            searchToggle.setAttribute('aria-expanded', opening ? 'true' : 'false');
            if (opening) {
                var input = headerSearch.querySelector('input');
                if (input) input.focus();
            }
        });
    }

    // Mobile nav toggle
    var mobileBtn = document.getElementById('tl-mobile-menu-btn');
    var mainNav = document.getElementById('tl-main-nav');
    if (mobileBtn && mainNav) {
        mobileBtn.addEventListener('click', function () {
            var open = mainNav.classList.toggle('is-open');
            mobileBtn.setAttribute('aria-expanded', open ? 'true' : 'false');
        });
    }

    // Dismiss toast alerts
    document.querySelectorAll('.tl-toast-close').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var toast = btn.closest('.tl-toast');
            if (toast) toast.remove();
        });
    });

    // Slide-out filter drawer
    var drawer = document.getElementById('tl-filter-drawer');
    document.querySelectorAll('[data-filter-toggle]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            if (!drawer) return;
            var opening = drawer.hidden;
            drawer.hidden = !opening;
            btn.setAttribute('aria-expanded', opening ? 'true' : 'false');
        });
    });

    // Generic toggle buttons (edit profile, request modal, info popover)
    document.querySelectorAll('[data-toggle-target]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var selector = btn.getAttribute('data-toggle-target');
            var target = selector ? document.querySelector(selector) : null;
            if (!target) return;
            var opening = target.hidden;
            target.hidden = !opening;
            btn.setAttribute('aria-expanded', opening ? 'true' : 'false');
            if (btn.classList.contains('tl-info-btn')) {
                btn.classList.toggle('is-open', opening);
            }
        });
    });

    // Photo carousels
    document.querySelectorAll('[data-carousel]').forEach(function (root) {
        var slides = root.querySelectorAll('.tl-carousel-slide');
        var dots = root.querySelectorAll('.tl-carousel-dot');
        if (slides.length <= 1) return;

        var idx = 0;
        function show(next) {
            idx = (next + slides.length) % slides.length;
            slides.forEach(function (s, i) { s.classList.toggle('is-active', i === idx); });
            dots.forEach(function (d, i) { d.classList.toggle('is-active', i === idx); });
        }

        var prevBtn = root.querySelector('[data-carousel-prev]');
        var nextBtn = root.querySelector('[data-carousel-next]');
        if (prevBtn) prevBtn.addEventListener('click', function () { show(idx - 1); });
        if (nextBtn) nextBtn.addEventListener('click', function () { show(idx + 1); });
        dots.forEach(function (dot, i) {
            dot.addEventListener('click', function () { show(i); });
        });
    });

    // Message attachment filename preview
    var attachInput = document.getElementById('tl-msg-attachment');
    var attachPreview = document.getElementById('tl-msg-attach-name');
    if (attachInput && attachPreview) {
        attachInput.addEventListener('change', function () {
            attachPreview.textContent = attachInput.files && attachInput.files[0]
                ? attachInput.files[0].name
                : '';
        });
    }

    // Min/max budget and price range validation
    document.querySelectorAll('form[data-range-form]').forEach(function (form) {
        var minInput = form.querySelector('[data-range-min]');
        var maxInput = form.querySelector('[data-range-max]');
        var msgEl = form.querySelector('[data-range-msg]');
        var errText = form.getAttribute('data-range-error') || "Minimum value can't be higher than maximum value.";
        if (!minInput || !maxInput) return;

        function checkRange() {
            var minRaw = minInput.value.trim();
            var maxRaw = maxInput.value.trim();
            var invalid = false;
            if (minRaw !== '' && maxRaw !== '') {
                var minVal = parseFloat(minRaw);
                var maxVal = parseFloat(maxRaw);
                if (!isNaN(minVal) && !isNaN(maxVal) && minVal > maxVal) {
                    invalid = true;
                }
            }
            maxInput.setCustomValidity(invalid ? errText : '');
            if (msgEl) {
                msgEl.textContent = invalid ? errText : '';
                msgEl.hidden = !invalid;
            }
            return !invalid;
        }

        minInput.addEventListener('input', checkRange);
        minInput.addEventListener('change', checkRange);
        maxInput.addEventListener('input', checkRange);
        maxInput.addEventListener('change', checkRange);
        form.addEventListener('submit', function (e) {
            if (!checkRange()) {
                e.preventDefault();
                maxInput.reportValidity();
            }
        });
    });
})();

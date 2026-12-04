// "Type of User" accordion on the Sign up page.
// Choosing Tradesmen shows the trade checkboxes, choosing Customer hides them.
// The choice is stored in the hidden Role input so it posts with the form.
(function () {
    'use strict';

    var root = document.querySelector('[data-select]');
    if (!root) { return; }

    var toggle = root.querySelector('[data-select-toggle]');
    var panel = document.getElementById('user-type-panel');
    var tradesman = root.querySelector('[data-role="Tradesman"]');
    var customer = root.querySelector('[data-role="Customer"]');
    var tradeList = document.getElementById('trade-list');
    var roleInput = document.getElementById('Role');
    var nextBtn = document.getElementById('next-btn');

    function setOpen(button, target, open) {
        button.setAttribute('aria-expanded', open ? 'true' : 'false');
        target.hidden = !open;
    }

    function sync() {
        var role = roleInput.value;
        tradesman.classList.toggle('is-selected', role === 'Tradesman');
        customer.classList.toggle('is-selected', role === 'Customer');
        customer.setAttribute('aria-pressed', role === 'Customer' ? 'true' : 'false');
        nextBtn.hidden = !role;
    }

    toggle.addEventListener('click', function () {
        setOpen(toggle, panel, panel.hidden);
    });

    tradesman.addEventListener('click', function () {
        roleInput.value = 'Tradesman';
        setOpen(tradesman, tradeList, tradeList.hidden);
        sync();
    });

    customer.addEventListener('click', function () {
        roleInput.value = 'Customer';
        setOpen(tradesman, tradeList, false);
        var boxes = tradeList.querySelectorAll('input[type="checkbox"]');
        for (var i = 0; i < boxes.length; i++) { boxes[i].checked = false; }
        sync();
    });

    // restore the state when the page is shown again after a validation error
    if (roleInput.value) {
        setOpen(toggle, panel, true);
        if (roleInput.value === 'Tradesman') { setOpen(tradesman, tradeList, true); }
    }
    sync();
})();
function openModal(id) {
	var el = document.getElementById(id);
	if (el) el.classList.remove('hidden');
}
function closeModal(id) {
	var el = document.getElementById(id);
	if (el) el.classList.add('hidden');
}

// Simple input -> preview binding for reading value
function bindReadingCalc(electricInputId, waterInputId, totalOutId, unitPriceElec, unitPriceWater) {
	function update() {
		var e = parseInt(document.getElementById(electricInputId)?.value || '0', 10);
		var w = parseInt(document.getElementById(waterInputId)?.value || '0', 10);
		var total = (e * unitPriceElec) + (w * unitPriceWater);
		var out = document.getElementById(totalOutId);
		if (out) out.textContent = new Intl.NumberFormat('vi-VN').format(total) + 'đ';
	}
	document.getElementById(electricInputId)?.addEventListener('input', update);
	document.getElementById(waterInputId)?.addEventListener('input', update);
	update();
}

// Global UX niceties: ESC to close the currently open modal
document.addEventListener('keydown', function (e) {
	if (e.key === 'Escape') {
		var open = document.querySelector('.modal:not(.hidden)');
		if (open) open.classList.add('hidden');
	}
});

function initModalWiring() {
	// ensure hidden by default
	document.querySelectorAll('.modal').forEach(function (m) { m.classList.add('hidden'); });
	// event delegation for any future [data-close] elements
	document.addEventListener('click', function (e) {
		var target = e.target.closest('[data-close]');
		if (target) {
			var id = target.getAttribute('data-close');
			if (id) closeModal(id);
		}
	});
}

if (document.readyState === 'loading') {
	document.addEventListener('DOMContentLoaded', initModalWiring);
} else {
	initModalWiring();
}

// Generic confirm handler for delete buttons/links
document.addEventListener('click', function (e) {
    var el = e.target.closest('[data-confirm]');
    if (!el) return;
    var msg = el.getAttribute('data-confirm') || '';
    var href = el.getAttribute('href');

    // Use custom confirm modal instead of window.confirm
    var modal = document.getElementById('confirm-modal');
    var msgEl = document.getElementById('confirm-message');
    var acceptBtn = document.getElementById('confirm-accept');
    if (!modal || !msgEl || !acceptBtn) return;

    e.preventDefault();
    msgEl.textContent = msg;
    openModal('confirm-modal');

    var proceed = function () {
        closeModal('confirm-modal');
        // If it's a link, navigate; if it's a button inside form, submit the form
        if (href) {
            window.location.href = href;
        } else {
            var form = el.closest('form');
            if (form) form.submit();
        }
        cleanup();
    };
    var cleanup = function () {
        acceptBtn.removeEventListener('click', proceed);
    };
    acceptBtn.addEventListener('click', proceed);
});

// Toggle settings dropdown
document.addEventListener('click', function (e) {
    var btn = document.getElementById('settings-btn');
    var menu = document.getElementById('settings-menu');
    if (!btn || !menu) return;
    if (e.target === btn) {
        menu.classList.toggle('hidden');
        return;
    }
    // click outside -> close
    if (!menu.contains(e.target)) {
        menu.classList.add('hidden');
    }
});

// Upgrade details toggle (inline accordion)
document.addEventListener('click', function (e) {
    var trg = e.target.closest('[data-toggle]');
    if (!trg) return;
    var sel = trg.getAttribute('data-toggle');
    var block = document.querySelector(sel);
    if (!block) return;
    // Only toggle the clicked plan's detail; keep others as-is
    var card = trg.closest('.plan');
    block.classList.toggle('open');
    if (card) card.classList.toggle('open');
    // accessibility
    var expanded = trg.getAttribute('aria-expanded') === 'true';
    trg.setAttribute('aria-expanded', (!expanded).toString());
});

// Open upgrade options modal
document.addEventListener('click', function (e) {
    var trg = e.target.closest('[data-open="upgrade-options"]');
    if (!trg) return;
    var plan = trg.getAttribute('data-plan');
    var title = document.getElementById('opt-title');
    if (title) {
        if (plan === 'basic') title.textContent = 'Chọn gói nâng cấp - Cơ bản';
        if (plan === 'advanced') title.textContent = 'Chọn gói nâng cấp - Nâng cao';
        if (plan === 'pro') title.textContent = 'Chọn gói nâng cấp - Pro';
    }
    // reset state
    document.querySelectorAll('#upgrade-options .opt').forEach(function(btn){ btn.classList.remove('primary'); });
    document.getElementById('upgrade-actions').style.display = 'none';
    document.getElementById('upgrade-confirm').setAttribute('data-plan', plan);
    openModal('upgrade-options');
});

// Filter contracts by code
document.addEventListener('input', function(e){
    var input = e.target.closest('#contractSearch');
    if (!input) return;
    var q = input.value.trim().toLowerCase();
    var rows = document.querySelectorAll('#contractsTable tbody tr');
    rows.forEach(function(r){
        var code = r.querySelector('.code')?.textContent?.toLowerCase() || '';
        r.style.display = code.includes(q) ? '' : 'none';
    });
});

// Open rent modal from Rooms list
document.addEventListener('click', function(e){
  var btn = e.target.closest('[data-open="rent-modal"]');
  if(!btn) return;
  var id = btn.getAttribute('data-room-id');
  var price = btn.getAttribute('data-price');
  var code = btn.getAttribute('data-room-code') || '';
  var name = btn.getAttribute('data-room-name') || '';
  if(document.getElementById('rent-room-id')) document.getElementById('rent-room-id').value = id || '';
  if(document.getElementById('rent-price')) document.getElementById('rent-price').value = (Number(price||0)).toLocaleString('vi-VN') + '/tháng';
  if(document.getElementById('rent-room-code')) document.getElementById('rent-room-code').value = code;
  if(document.getElementById('rent-room-name')) document.getElementById('rent-room-name').value = name;
  openModal('rent-modal');
});

// choose duration -> show actions
document.addEventListener('click', function (e) {
    var opt = e.target.closest('#upgrade-options .opt');
    if (!opt) return;
    document.querySelectorAll('#upgrade-options .opt').forEach(function(btn){ btn.classList.remove('primary'); });
    opt.classList.add('primary');
    document.getElementById('upgrade-actions').style.display = 'flex';
    document.getElementById('upgrade-confirm').setAttribute('data-duration', opt.getAttribute('data-chosen'));
});

// Submit upgrade
document.addEventListener('click', async function(e){
    var btn = e.target.closest('#upgrade-confirm');
    if (!btn) return;
    var plan = btn.getAttribute('data-plan') || '';
    var duration = btn.getAttribute('data-duration') || '';
    try {
        await fetch('/Auth/UpgradeConfirm', {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
            body: `plan=${encodeURIComponent(plan)}&duration=${encodeURIComponent(duration)}`
        });
        closeModal('upgrade-options');
        // Reload để áp role mới ngay
        location.reload();
    } catch (_) {}
});

// Toggle edit mode for account row: enable role select + show password form
document.addEventListener('click', function(e){
  var btn = e.target.closest('[data-account-edit]');
  if (!btn) return;
  var id = btn.getAttribute('data-id');
  // Fill modal
  document.getElementById('acct-id').value = id;
  document.getElementById('pwd-id').value = id;
  document.getElementById('acct-username').value = btn.getAttribute('data-username') || '';
  document.getElementById('acct-email').value = btn.getAttribute('data-email') || '';
  document.getElementById('acct-phone').value = btn.getAttribute('data-phone') || '';
  var role = (btn.getAttribute('data-role') || 'Tenant').toLowerCase();
  // Pre-select radio according to current role
  document.querySelectorAll('#account-edit-modal input[name="role"]').forEach(function(r){
    r.checked = r.value.toLowerCase() === role;
  });
  openModal('account-edit-modal');
});

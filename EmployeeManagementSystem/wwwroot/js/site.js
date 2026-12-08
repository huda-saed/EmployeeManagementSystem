(function () {
    // Mobile sidebar toggle
    var menu = document.getElementById('menuBtn'), sb = document.getElementById('sidebar');
    if (menu) menu.addEventListener('click', function () { sb.classList.toggle('open'); });

    // Toasts
    document.querySelectorAll('.auto-toast').forEach(function (t) { new bootstrap.Toast(t, { delay: 5000 }).show(); });

    // Loading indicator on valid form submit
    document.querySelectorAll('form').forEach(function (f) {
        f.addEventListener('submit', function () {
            setTimeout(function () {
                if (window.jQuery && jQuery(f).valid && !jQuery(f).valid()) return;
                if (f.dataset.noLoader) return;
                document.getElementById('loader').classList.remove('d-none');
            }, 0);
        });
    });
    window.addEventListener('pageshow', function () { document.getElementById('loader').classList.add('d-none'); });

    // Shared delete-confirmation modal
    var dm = document.getElementById('deleteModal');
    if (dm) dm.addEventListener('show.bs.modal', function (e) {
        var b = e.relatedTarget;
        document.getElementById('deleteForm').action = b.dataset.action;
        document.getElementById('deleteName').textContent = b.dataset.name;
    });

    // "Now" helpers: fill time inputs / hidden local time from the browser clock
    function nowHHMM() { var d = new Date(); return ('0' + d.getHours()).slice(-2) + ':' + ('0' + d.getMinutes()).slice(-2); }
    document.querySelectorAll('[data-now-target]').forEach(function (b) {
        b.addEventListener('click', function () { document.getElementById(b.dataset.nowTarget).value = nowHHMM(); });
    });
    document.querySelectorAll('input[name=localTime]').forEach(function (i) { i.value = nowHHMM(); });
})();

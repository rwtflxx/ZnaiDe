// ZnaiDe color theme: no server cookies or database changes.
(() => {
    const toggle = document.querySelector('[data-theme-toggle]');
    if (!toggle) return;

    const updateButton = () => {
        const dark = document.documentElement.getAttribute('data-bs-theme') === 'dark';
        const next = dark ? 'Світла' : 'Темна';
        toggle.setAttribute('aria-label', `Увімкнути ${next.toLowerCase()} тему`);
        toggle.setAttribute('title', `Увімкнути ${next.toLowerCase()} тему`);
        toggle.setAttribute('aria-pressed', String(dark));
        const caption = toggle.querySelector('.theme-toggle-label');
        if (caption) caption.textContent = `${next} тема`;
        const meta = document.querySelector('meta[name="theme-color"]');
        if (meta) meta.setAttribute('content', dark ? '#101a2b' : '#f7f9fc');
    };

    updateButton();
    toggle.addEventListener('click', () => {
        const next = document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        document.documentElement.setAttribute('data-bs-theme', next);
        try { localStorage.setItem('znaide-theme', next); } catch (_) { /* Keep changing the theme in this tab. */ }
        updateButton();
    });
})();

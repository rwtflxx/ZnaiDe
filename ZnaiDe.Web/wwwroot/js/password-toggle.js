// Display-only control. The password remains in the input and is never transmitted by this script.
document.querySelectorAll('[data-password-toggle]').forEach((button) => {
    const field = document.getElementById(button.dataset.passwordToggle);
    if (!field) return;

    button.addEventListener('click', () => {
        const show = field.type === 'password';
        field.type = show ? 'text' : 'password';
        const label = show ? 'Приховати пароль' : 'Показати пароль';
        button.setAttribute('aria-label', label);
        button.setAttribute('title', label);
        button.setAttribute('aria-pressed', String(show));
        button.querySelector('[data-eye-slash]')?.classList.toggle('d-none', !show);
    });
});

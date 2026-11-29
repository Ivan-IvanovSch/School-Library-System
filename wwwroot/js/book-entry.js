document.querySelectorAll('[data-book-entry]').forEach(form => {
    const input = form.querySelector('[data-cover-input]');
    const image = form.querySelector('[data-cover-image]');
    const placeholder = form.querySelector('[data-cover-placeholder]');
    const error = form.querySelector('[data-cover-error]');
    const original = image.getAttribute('src');
    let preview;

    input.addEventListener('change', () => {
        if (preview) URL.revokeObjectURL(preview);
        preview = null;
        const file = input.files[0];
        const invalid = file && (!file.size || file.size > 5 * 1024 * 1024 ||
            (file.type && !['image/jpeg', 'image/png', 'image/webp'].includes(file.type)));
        error.textContent = invalid ? 'Choose a non-empty JPG, PNG or WebP image up to 5 MB.' : '';
        input.setCustomValidity(error.textContent);
        if (file && !invalid) preview = URL.createObjectURL(file);
        const source = preview || original;
        if (source) image.src = source;
        else image.removeAttribute('src');
        image.hidden = !source;
        placeholder.hidden = Boolean(source);
    });
});

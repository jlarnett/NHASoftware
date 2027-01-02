(() => {
    const input = document.getElementById('previewListSearch');
    const status = document.getElementById('previewListSearchStatus');
    const rows = Array.from(document.querySelectorAll('.genre-list-row'), element => ({
        element,
        title: element.querySelector('.js-genre-preview').textContent.trim().toLocaleLowerCase()
    }));

    const filter = () => {
        const term = input.value.trim().toLocaleLowerCase();
        let matches = 0;

        rows.forEach(row => {
            const isMatch = row.title.includes(term);
            row.element.classList.toggle('d-none', !isMatch);
            if (isMatch) matches++;
        });

        if (!term) {
            status.textContent = '';
        } else if (matches === 0) {
            status.textContent = 'No titles match your search.';
        } else {
            status.textContent = `Showing ${matches} of ${rows.length}`;
        }
    };

    input.addEventListener('input', filter);
    // Browsers can restore the typed value when navigating back
    window.addEventListener('pageshow', filter);
})();

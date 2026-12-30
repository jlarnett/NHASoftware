const activeGenrePreviews = new Set();
document.addEventListener('keydown', event => {
    if (event.key === 'Escape') {
        activeGenrePreviews.forEach(hide => hide());
    }
});

document.querySelectorAll('.js-genre-preview').forEach(link => {
    let overLink = false;
    let overPreview = false;
    let visible = false;
    const popover = new bootstrap.Popover(link, {
        trigger: 'manual',
        animation: false,
        placement: 'auto',
        offset: [0, 0],
        container: 'body',
        customClass: 'anime-preview-popover',
        template: '<div class="popover" role="dialog"><div class="popover-arrow"></div><h3 class="popover-header"></h3><div class="popover-body"></div></div>',
        html: true,
        title: () => {
            const title = document.createElement('a');
            title.href = link.href;
            title.className = 'link-primary';
            title.textContent = link.dataset.previewTitle;
            return title;
        },
        content: () => {
            const content = document.createElement('div');
            if (link.dataset.previewImage) {
                const image = document.createElement('img');
                image.src = link.dataset.previewImage;
                image.alt = '';
                image.className = 'anime-preview-image rounded mb-2';
                content.append(image);
            }
            const summary = document.createElement('p');
            summary.className = 'mb-2';
            summary.textContent = link.dataset.previewSummary;
            content.append(summary);

            const score = document.createElement('p');
            score.className = 'mb-2';
            const label = document.createElement('strong');
            label.textContent = link.dataset.previewScoreLabel + ': ';
            score.append(label, document.createTextNode(link.dataset.previewScore));
            content.append(score);

            if (link.dataset.previewEpisodes !== undefined) {
                const episodes = document.createElement('p');
                episodes.className = 'mb-2';
                const episodeLabel = document.createElement('strong');
                episodeLabel.textContent = 'Episodes: ';
                episodes.append(episodeLabel, document.createTextNode(link.dataset.previewEpisodes));
                content.append(episodes);
            }

            const votes = document.createElement('div');
            votes.className = 'd-flex gap-3';
            const voteLabel = document.createElement('strong');
            voteLabel.textContent = 'Community:';
            votes.append(voteLabel);
            [
                { count: link.dataset.previewUpvotes, label: 'upvotes', icon: 'bi-hand-thumbs-up-fill text-success' },
                { count: link.dataset.previewDownvotes, label: 'downvotes', icon: 'bi-hand-thumbs-down-fill text-danger' }
            ].forEach(vote => {
                const item = document.createElement('span');
                const icon = document.createElement('i');
                icon.className = `bi ${vote.icon} me-1`;
                icon.setAttribute('aria-hidden', 'true');
                item.setAttribute('aria-label', `${vote.count} ${vote.label}`);
                item.append(icon, document.createTextNode(vote.count));
                votes.append(item);
            });
            content.append(votes);

            const rowToggle = link.parentElement.querySelector(':scope > .my-list-toggle');
            if (rowToggle) {
                const previewToggle = rowToggle.cloneNode(true);
                previewToggle.classList.add('d-inline-block', 'mt-2');
                const status = previewToggle.querySelector('.my-list-toggle-status');
                status.textContent = '';
                status.classList.remove('mt-2');
                content.append(previewToggle);
            }
            return content;
        }
    });

    const hide = () => {
        const preview = popover.getTipElement();
        if (preview.contains(document.activeElement)) {
            link.focus();
        }
        overPreview = false;
        visible = false;
        activeGenrePreviews.delete(hide);
        popover.hide();
    };
    const show = () => {
        if (!visible) {
            popover.show();
            visible = true;
            activeGenrePreviews.add(hide);
        }
    };
    const hideIfInactive = focusTarget => {
        const preview = popover.getTipElement();
        if (!overLink && !overPreview && focusTarget !== link && !preview.contains(focusTarget)) {
            hide();
        }
    };
    link.addEventListener('inserted.bs.popover', () => {
        const preview = popover.getTipElement();
        preview.setAttribute('aria-label', `${link.dataset.previewType} preview`);
        link.after(preview);
        preview.onmouseenter = () => { overPreview = true; };
        preview.onmouseleave = event => {
            overPreview = false;
            overLink = event.relatedTarget === link;
            hideIfInactive(document.activeElement);
        };
        preview.onfocusout = event => hideIfInactive(event.relatedTarget);
    });
    link.addEventListener('mouseenter', () => { overLink = true; show(); });
    link.addEventListener('mouseleave', event => {
        overLink = false;
        overPreview = popover.getTipElement().contains(event.relatedTarget);
        hideIfInactive(document.activeElement);
    });
    link.addEventListener('focus', show);
    link.addEventListener('blur', event => hideIfInactive(event.relatedTarget));
});

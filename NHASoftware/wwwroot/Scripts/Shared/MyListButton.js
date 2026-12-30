function setMyListToggleState(element, isSaved) {
    element.attr('data-saved', String(isSaved));
    element.find('.my-list-toggle-button')
        .attr('aria-label', element.attr(isSaved ? 'data-remove-label' : 'data-add-label'))
        .toggleClass('bg-primary-subtle text-primary-emphasis border-primary-subtle', isSaved)
        .toggleClass('bg-success-subtle text-success-emphasis border-success-subtle', !isSaved);
    element.find('.my-list-toggle-label').text(element.attr(isSaved ? 'data-remove-text' : 'data-add-text'));
    element.find('.my-list-toggle-icon')
        .toggleClass('bi-dash-circle', isSaved)
        .toggleClass('bi-plus-circle', !isSaved);
}

$(document).on('click', '.my-list-toggle-button', function () {
    const container = $(this).closest('.my-list-toggle');
    if (container.attr('data-can-use-list') === 'false') {
        container.find('.my-list-toggle-status').removeClass('visually-hidden').addClass('mt-2').text('Please log in to add items to your list.');
        return;
    }
    const saved = container.attr('data-saved') === 'true';
    function matchingButtons() {
        return $('.my-list-toggle').filter(function () {
            return $(this).attr('data-list-type') === container.attr('data-list-type') &&
                $(this).attr('data-item-id') === container.attr('data-item-id');
        });
    }
    const matching = matchingButtons();
    const buttons = matching.find('.my-list-toggle-button');
    const data = { __RequestVerificationToken: container.find('input[name="__RequestVerificationToken"]').val() };
    data[container.attr('data-item-field')] = container.attr('data-item-id');

    function updateState(isSaved, message) {
        const current = matchingButtons();
        current.each(function () {
            setMyListToggleState($(this), isSaved);
        });
        const statusContainer = container[0].isConnected ? container : current.first();
        statusContainer.find('.my-list-toggle-status').addClass('visually-hidden').text(message);
        $(document).trigger('my-list:state', [container.attr('data-list-type'), container.attr('data-item-id'), isSaved]);
    }

    buttons.prop('disabled', true);
    $(document).trigger('my-list:pending', [container.attr('data-list-type'), container.attr('data-item-id'), true]);
    matching.find('.my-list-toggle-status').removeClass('mt-2').text('');
    $.ajax({
        url: container.attr(saved ? 'data-remove-url' : 'data-add-url'),
        type: 'POST',
        data: data,
        dataType: 'json'
    }).done(function () {
        const listName = container.attr('data-list-type') === 'Anime' ? 'Watchlist' : 'PlayList';
        const itemName = (container.attr('data-item-name') || '').trim();
        const message = `${saved ? 'Removed' : 'Added'}${itemName ? ` ${itemName}` : ''} ${saved ? 'from' : 'to'} your ${listName}.`;
        updateState(!saved, message);
        container.trigger('my-list:changed', [!saved]);
        SystemNotification.createNotification($('<div>').text(message).html());
    }).fail(function (response) {
        if (!saved && response.status === 409) {
            updateState(true, 'Already in your list.');
        } else {
            const statusContainer = container[0].isConnected ? container : matchingButtons().first();
            if (statusContainer.length) {
                statusContainer.find('.my-list-toggle-status').removeClass('visually-hidden').addClass('mt-2').text('Unable to update your list. Please try again.');
            } else {
                SystemNotification.createNotification('Unable to update your list. Please try again.');
            }
        }
    }).always(function () {
        matchingButtons().find('.my-list-toggle-button').prop('disabled', false);
        $(document).trigger('my-list:pending', [container.attr('data-list-type'), container.attr('data-item-id'), false]);
    });
});
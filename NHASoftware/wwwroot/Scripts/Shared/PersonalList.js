$(function () {
    $('.personal-list-table').DataTable({
        pageLength: 25,
        order: [],
        columnDefs: [{ targets: -1, orderable: false, searchable: false }]
    });

    $(document).on('my-list:changed', '.personal-list-table .my-list-toggle', function (event, isSaved) {
        if (isSaved) return;

        const tableElement = $(this).closest('.personal-list-table');
        const list = tableElement.closest('.personal-list');
        const table = tableElement.DataTable();
        table.row($(this).closest('tr')).remove().draw(false);
        const count = table.rows().count();
        list.find('.personal-list-count').text(count);
        if (count === 0) {
            tableElement.closest('.table-responsive').hide();
            list.find('.personal-list-empty').removeClass('d-none');
        }
    });
});
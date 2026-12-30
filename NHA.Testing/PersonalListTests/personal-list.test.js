const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const scripts = path.join(__dirname, '..', '..', 'NHASoftware', 'wwwroot', 'Scripts', 'Shared');

function setup(type, count, response, canUseList = true) {
    const document = {};
    const element = { isConnected: true };
    const button = {};
    const attrs = {
        'data-can-use-list': String(canUseList),
        'data-list-type': type,
        'data-item-id': '42',
        'data-item-name': 'Example',
        'data-item-field': type === 'Anime' ? 'animeId' : 'gameId',
        'data-saved': String(canUseList),
        'data-remove-url': '/remove',
        'data-add-text': 'Add',
        'data-remove-text': 'Remove',
        'data-add-label': 'Add',
        'data-remove-label': 'Remove'
    };
    const state = { count, removed: 0, hidden: false, emptyShown: false, status: '', notifications: [], events: [] };
    const handlers = {};
    const table = {
        row(row) {
            assert.equal(row.kind, 'row');
            return { remove() { state.removed++; state.count--; return { draw(reset) { assert.equal(reset, false); } }; } };
        },
        rows() { return { count() { return state.count; } }; }
    };

    function collection(kind) {
        return {
            kind,
            length: kind === 'empty' ? 0 : 1,
            0: element,
            closest(selector) {
                if (selector === '.my-list-toggle') return collection('container');
                if (selector === '.personal-list-table') return collection('table');
                if (selector === '.personal-list') return collection('list');
                if (selector === '.table-responsive') return collection('responsive');
                if (selector === 'tr') return collection('row');
                throw new Error(`Unexpected closest selector: ${selector}`);
            },
            find(selector) { return collection(selector.includes('status') ? 'status' : selector); },
            filter(callback) { return callback.call(element) ? this : collection('empty'); },
            each(callback) { if (kind !== 'empty') callback.call(element); return this; },
            first() { return this; },
            attr(name, value) {
                if (arguments.length === 2) { if (kind === 'container') attrs[name] = value; return this; }
                return attrs[name];
            },
            val() { return 'token'; },
            prop() { return this; },
            toggleClass() { return this; },
            addClass() { return this; },
            removeClass(name) { if (kind === '.personal-list-empty' && name === 'd-none') state.emptyShown = true; return this; },
            text(value) {
                if (kind === 'status') state.status = value;
                if (kind === '.personal-list-count') state.displayedCount = value;
                return this;
            },
            hide() { state.hidden = true; return this; },
            DataTable(options) { if (options) state.options = options; return table; },
            trigger(name, args) { if (handlers[name]) handlers[name].call(element, {}, ...args); return this; }
        };
    }

    function $(value) {
        if (typeof value === 'function') { value(); return; }
        if (value === document) return {
            on(name, selector, handler) { handlers[name] = handler; },
            trigger(name, args) { state.events.push({ name, args }); }
        };
        if (value === '<div>') return { text(value) { this.value = value; return this; }, html() { return this.value; } };
        if (value === '.personal-list-table') return collection('table');
        if (value === button) return collection('button');
        return collection('container');
    }
    $.ajax = function (options) {
        state.request = options;
        return {
            done(callback) { if (response === 'success') callback(); return this; },
            fail(callback) { if (response !== 'success') callback({ status: response }); return this; },
            always(callback) { callback(); return this; }
        };
    };
    const context = { $, document, SystemNotification: { createNotification(message) { state.notifications.push(message); } } };
    vm.runInNewContext(fs.readFileSync(path.join(scripts, 'MyListButton.js'), 'utf8'), context);
    vm.runInNewContext(fs.readFileSync(path.join(scripts, 'PersonalList.js'), 'utf8'), context);
    state.click = () => handlers.click.call(button);
    return state;
}

test('personal lists preserve server order and keep the action column unsortable', () => {
    const state = setup('Anime', 2, 'success');
    assert.equal(state.options.order.length, 0);
    assert.equal(state.options.columnDefs[0].targets, -1);
    assert.equal(state.options.columnDefs[0].orderable, false);
    assert.equal(state.options.columnDefs[0].searchable, false);
});

for (const type of ['Anime', 'Game']) {
    test(`${type} removal updates the table only after success`, () => {
        const state = setup(type, 2, 'success');
        state.click();
        assert.equal(state.request.url, '/remove');
        assert.equal(state.request.data[type === 'Anime' ? 'animeId' : 'gameId'], '42');
        assert.equal(state.removed, 1);
        assert.equal(state.displayedCount, 1);
        assert.equal(state.hidden, false);
        assert.equal(state.notifications.length, 1);
        assert.equal(state.events.filter(event => event.name === 'my-list:state')[0].args[2], false);
        assert.deepEqual(state.events.filter(event => event.name === 'my-list:pending').map(event => event.args[2]), [true, false]);
    });
}

test('removing the final entry shows the empty state', () => {
    const state = setup('Anime', 1, 'success');
    state.click();
    assert.equal(state.displayedCount, 0);
    assert.equal(state.hidden, true);
    assert.equal(state.emptyShown, true);
});

test('failed removal leaves the entry in the list and displays an error', () => {
    const state = setup('Game', 1, 500);
    state.click();
    assert.equal(state.removed, 0);
    assert.equal(state.hidden, false);
    assert.equal(state.status, 'Unable to update your list. Please try again.');
    assert.equal(state.notifications.length, 0);
});

for (const type of ['Anime', 'Game']) {
    test(`${type} guest click displays a login error without sending a request`, () => {
        const state = setup(type, 0, 'success', false);
        state.click();
        assert.equal(state.status, 'Please log in to add items to your list.');
        assert.equal(state.request, undefined);
        assert.equal(state.events.length, 0);
    });
}

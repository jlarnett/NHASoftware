const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const script = fs.readFileSync(path.join(__dirname, '..', '..', 'NHASoftware', 'wwwroot', 'Scripts', 'FriendSystem', 'Social_FriendList_UI.js'), 'utf8');
const layout = fs.readFileSync(path.join(__dirname, '..', '..', 'NHASoftware', 'Views', 'Shared', '_Layout.cshtml'), 'utf8');

test('friend-list script URL is versioned to avoid stale cached behavior', () => {
    assert.match(layout, /<script\s+src="~\/Scripts\/FriendSystem\/Social_FriendList_UI\.js"\s+asp-append-version="true"/);
});

function setup(names) {
    const friends = names.map(name => ({ hidden: false, getAttribute: () => name }));
    const search = { value: '', addEventListener(event, callback) { assert.equal(event, 'input'); this.input = callback; } };
    const status = { textContent: '' };
    const list = { querySelectorAll(selector) { assert.equal(selector, '[data-friend-name]'); return friends; } };
    const elements = { FriendListUI: list, 'friend-list-search': search, 'friend-list-search-status': status };
    const document = { getElementById(id) { return elements[id] || null; } };
    const window = {};
    function $(value) {
        if (typeof value === 'function') value();
        else if (value === window) return { on() {} };
    }
    vm.runInNewContext(script, { $, document, window });
    return { friends, search, status };
}

test('search filters names across online and offline friends and restores them when cleared', () => {
    const { friends, search, status } = setup(['Alice', 'Bob', 'ALICIA']);
    search.value = '  ali ';
    search.input();
    assert.deepEqual(friends.map(friend => friend.hidden), [false, true, false]);
    assert.equal(status.textContent, '');

    search.value = '';
    search.input();
    assert.deepEqual(friends.map(friend => friend.hidden), [false, false, false]);
    assert.equal(status.textContent, '');
});

test('search announces when no friends match and clears the message for a match', () => {
    const { friends, search, status } = setup(['Alice', 'Bob']);
    search.value = 'nobody';
    search.input();
    assert.deepEqual(friends.map(friend => friend.hidden), [true, true]);
    assert.equal(status.textContent, 'No friends found.');

    search.value = 'BOB';
    search.input();
    assert.deepEqual(friends.map(friend => friend.hidden), [true, false]);
    assert.equal(status.textContent, '');
});

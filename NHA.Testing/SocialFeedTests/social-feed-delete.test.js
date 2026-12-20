const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const script = fs.readFileSync(path.join(__dirname, '..', '..', 'NHASoftware', 'wwwroot', 'Scripts', 'Social_Feed', 'ContentFeed.js'), 'utf8');

function setup() {
    const handlers = {};
    const calls = [];
    const window = {};
    function $(element) {
        return {
            on(event, selector, handler) {
                if (element === window && event === 'load') selector();
                else if (element === '#ContentFeed' && handler) handlers[selector] = handler;
                return this;
            },
            attr(name) { return element.attributes[name]; }
        };
    }
    const context = {
        window, $, console,
        ContentFeedAjaxCalls: { DeletePost(id) { calls.push(['delete', id]); return Promise.resolve({ success: true }); } },
        ContentFeedUtility: {
            RemovePostFromContentFeedUI(id) { calls.push(['removePost', id]); },
            RemoveCommentFromContentFeedUI(id) { calls.push(['removeComment', id]); },
            DecrementPostCommentCounter(uuid) { calls.push(['decrement', uuid]); }
        },
        SystemNotification: { createNotification(message) { calls.push(['notification', message]); } }
    };
    vm.runInNewContext(script, context);
    return { handler: handlers['.delete-post-link'], calls };
}

test('deleting a post uses the menu item id when clicking its icon', async () => {
    const { handler, calls } = setup();
    const link = { attributes: { 'post-id': '42', 'is-comment': 'False', uuid: 'post-uuid' } };
    handler({ target: { attributes: {} }, currentTarget: link });
    await Promise.resolve();
    assert.deepEqual(calls, [
        ['delete', '42'],
        ['removePost', '42'],
        ['notification', 'Post successfully removed']
    ]);
});

test('deleting a comment uses the menu item metadata when clicking its text', async () => {
    const { handler, calls } = setup();
    const link = { attributes: { 'post-id': '73', 'is-comment': 'True', uuid: 'parent-uuid' } };
    handler({ target: { attributes: {} }, currentTarget: link });
    await Promise.resolve();
    assert.deepEqual(calls, [
        ['delete', '73'],
        ['removeComment', '73'],
        ['decrement', 'parent-uuid'],
        ['notification', 'Comment successfully removed']
    ]);
});

const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '..', '..', 'NHASoftware', 'wwwroot', 'Scripts', 'Shared', 'GenrePreview.js'), 'utf8');

function setup(type, signedIn) {
    const handlers = {};
    const toggle = {
        cloneNode() {
            return { classList: { add() {} }, querySelector() { return { textContent: '' }; } };
        }
    };
    const link = {
        href: '/details/1',
        dataset: { previewType: type, previewTitle: 'Title', previewImage: '/cover', previewSummary: 'Summary', previewScoreLabel: 'Score', previewScore: '5', previewUpvotes: '2', previewDownvotes: '1' },
        parentElement: { querySelector() { return signedIn ? toggle : null; } },
        addEventListener(name, callback) { handlers[name] = callback; },
        after() {}, focus() {}
    };
    if (type === 'Anime') link.dataset.previewEpisodes = '12';
    const document = {
        activeElement: null,
        querySelectorAll() { return [link]; },
        addEventListener(name, callback) { handlers[`document:${name}`] = callback; },
        createElement(tag) { return { tag, children: [], append(...children) { this.children.push(...children); }, setAttribute(name, value) { this[name] = value; } }; },
        createTextNode(value) { return { textContent: value }; }
    };
    const tip = { contains() { return false; }, setAttribute(name, value) { this[name] = value; } };
    let popover;
    class Popover {
        constructor(element, options) { this.options = options; popover = this; }
        show() { this.content = this.options.content(); handlers['inserted.bs.popover'](); this.visible = true; }
        hide() { this.visible = false; }
        getTipElement() { return tip; }
    }
    vm.runInNewContext(source, { document, bootstrap: { Popover }, Set });
    return { handlers, popover, tip };
}

for (const type of ['Anime', 'Game']) {
    test(`${type} hover preview includes the list button for signed-in users`, () => {
        const { handlers, popover, tip } = setup(type, true);
        handlers.mouseenter();
        assert.equal(popover.visible, true);
        assert.equal(tip['aria-label'], `${type} preview`);
        assert.equal(popover.content.children.at(-1).querySelector('.my-list-toggle-status').textContent, '');
        const labels = popover.content.children.flatMap(child => child.children || []).map(child => child.textContent);
        assert.equal(labels.includes('Episodes: '), type === 'Anime');
        handlers['document:keydown']({ key: 'Escape' });
        assert.equal(popover.visible, false);
    });
}

test('guest preview opens on focus without a list button', () => {
    const { handlers, popover } = setup('Game', false);
    handlers.focus();
    assert.equal(popover.visible, true);
    assert.equal(popover.content.children.some(child => typeof child.querySelector === 'function'), false);
});

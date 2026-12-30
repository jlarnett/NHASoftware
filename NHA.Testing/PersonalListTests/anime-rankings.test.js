const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const root = path.join(__dirname, '..', '..', 'NHASoftware');
const rankingView = fs.readFileSync(path.join(root, 'Views', 'Anime', 'AnimeRankingsPage.cshtml'), 'utf8');
const rankingScript = rankingView.match(/@section Scripts\s*\{\s*<script>([\s\S]*?)<\/script>/)[1];
const buttonScript = fs.readFileSync(path.join(root, 'wwwroot', 'Scripts', 'Shared', 'MyListButton.js'), 'utf8');

function setup() {
    const handlers = {};
    function node() {
        return {
            value: '', dataset: {}, textContent: '', listeners: {},
            classList: { toggle() {}, remove() {} },
            addEventListener(event, callback) { this.listeners[event] = callback; }
        };
    }
    function toggle() {
        return { attrs: { 'data-add-text': 'Add to Watchlist', 'data-remove-text': 'Remove from Watchlist' }, button: {}, label: {}, icon: {} };
    }
    const items = [
        { id: 1, title: 'A & <B>', isSaved: false, search: 'a', status: '', statusLabel: '', genres: [], genreTokens: [], jikan: 1, net: 0, hybrid: 2, episodeCount: 1, upvotes: 0, downvotes: 0 },
        { id: 2, title: 'Second', isSaved: true, search: 'second', status: '', statusLabel: '', genres: [], genreTokens: [], jikan: 2, net: 0, hybrid: 1, episodeCount: 1, upvotes: 0, downvotes: 0 }
    ];
    const elements = {};
    for (const id of ['rankingGrid', 'rankingData', 'rankingDetailBaseUrl', 'rankingGenreBaseUrl', 'animeRankingSearch', 'rankingGenre', 'rankingStatus', 'rankingSort', 'rankingResetButton', 'rankingResultsText', 'rankingEmptyState', 'rankingLoadMoreContainer', 'rankingLoadMoreButton']) elements[id] = node();
    elements.rankingData.textContent = JSON.stringify(items);
    elements.rankingDetailBaseUrl.textContent = '"/Anime/AnimePageDetails"';
    elements.rankingGenreBaseUrl.textContent = '"/Anime/GenreIndex"';
    elements.rankingSort.value = 'hybrid';
    elements.rankingGrid.dataset.initialRenderCount = '1';
    Object.defineProperty(elements.rankingGrid, 'innerHTML', {
        set(html) {
            this.html = html;
            this.placeholders = Array.from(html.matchAll(/class="js-ranking-list-button" data-item-id="(\d+)"/g), match => ({ dataset: { itemId: match[1] }, append(element) { this.toggle = element; } }));
        }
    });
    elements.rankingGrid.querySelectorAll = () => elements.rankingGrid.placeholders;
    elements.rankingListButtonTemplate = { content: { firstElementChild: { cloneNode: toggle } } };
    const document = {
        getElementById(id) { return elements[id] || null; },
        querySelectorAll() { return []; },
        addEventListener(event, callback) { if (event === 'DOMContentLoaded') this.ready = callback; }
    };
    function $(value) {
        if (value === document) return {
            on(name, selector, callback) { handlers[name] = callback || selector; },
            trigger(name, args) { if (handlers[name]) handlers[name]({}, ...args); }
        };
        return {
            attr(name, value) { if (arguments.length === 2) { this.element.attrs[name] = value; return this; } return this.element.attrs[name]; },
            element: value,
            find(selector) {
                const target = selector.includes('button') ? value.button : selector.includes('label') ? value.label : value.icon;
                return {
                    attr(name, value) { target[name] = value; return this; },
                    toggleClass() { return this; },
                    text(value) { target.text = value; return this; },
                    prop(name, value) { target[name] = value; return this; }
                };
            }
        };
    }
    const context = { document, $, window: { clearTimeout, setTimeout }, Intl, Map };
    vm.runInNewContext(buttonScript, context);
    vm.runInNewContext(rankingScript, context);
    document.ready();
    return { document, elements, $ };
}

test('ranking buttons survive load more, state changes, and pending re-renders', () => {
    const { document, elements, $ } = setup();
    let first = elements.rankingGrid.placeholders[0].toggle;
    assert.equal(first.attrs['data-item-name'], 'A & <B>');
    assert.equal(first.attrs['data-saved'], 'false');
    assert.match(elements.rankingGrid.html, /A &amp; &lt;B&gt;/);
    assert.match(elements.rankingGrid.html, /\/Anime\/AnimePageDetails\?id=1/);
    assert.ok(elements.rankingGrid.html.indexOf('js-ranking-list-button') < elements.rankingGrid.html.indexOf('ranking-card__footer'));
    assert.match(elements.rankingGrid.html, /bi-hand-thumbs-up-fill[\s\S]*bi-hand-thumbs-down-fill/);

    $(document).trigger('my-list:pending', ['Anime', '1', true]);
    elements.rankingLoadMoreButton.listeners.click();
    first = elements.rankingGrid.placeholders[0].toggle;
    assert.equal(first.button.disabled, true);
    assert.equal(elements.rankingGrid.placeholders[1].toggle.attrs['data-saved'], 'true');

    $(document).trigger('my-list:state', ['Anime', '1', true]);
    $(document).trigger('my-list:pending', ['Anime', '1', false]);
    elements.rankingSort.listeners.change();
    first = elements.rankingGrid.placeholders[0].toggle;
    assert.equal(first.attrs['data-saved'], 'true');
    assert.equal(first.label.text, 'Remove from Watchlist');
    assert.equal(first.button.disabled, false);
});

test('leaderboard renders list buttons from the template', () => {
    const { elements } = setup();
    assert.equal(elements.rankingGrid.placeholders.length, 1);
    assert.ok(elements.rankingGrid.placeholders[0].toggle);
    assert.match(elements.rankingGrid.html, /\/Anime\/AnimePageDetails\?id=1/);
});

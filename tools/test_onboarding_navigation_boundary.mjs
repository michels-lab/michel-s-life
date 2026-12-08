import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const frontend = readFileSync(new URL('../src/MichelsLife/frontend/index.html', import.meta.url), 'utf8');
const modalSelector = '#mlv200Onboarding:not([hidden])';
const routes = ['v30167-hard-nav-adventure-script', 'v30168-modern-settings-real-dragons-script'];

for (const id of routes) {
  test(`${id} leaves onboarding interaction to the modal`, () => {
    const handlers = new Map();
    const settings = {
      dataset: { tab: 'settings' },
      getBoundingClientRect: () => ({ left: 290, right: 400, top: 740, bottom: 800 }),
    };
    let modalOpen = true;
    const state = { activeTab: 'dashboard' };
    const document = {
      querySelector(selector) {
        if (selector === modalSelector) return modalOpen ? {} : null;
        return selector === '#tabs [data-tab="settings"]' ? settings : null;
      },
      querySelectorAll: () => [],
      getElementById: () => null,
    };
    const window = { addEventListener: (type, handler) => handlers.set(type, handler) };
    const source = frontend.split(`<script id="${id}">`)[1].split('</script>')[0];
    vm.runInNewContext(source, {
      state, document, window, console: { info() {} },
      MutationObserver: class { observe() {} },
      setTimeout() {},
    });

    function dispatch(type, target) {
      let intercepted = false;
      handlers.get(type)({
        target, clientX: 340, clientY: 770, key: 'Enter',
        preventDefault() { intercepted = true; },
        stopPropagation() { intercepted = true; },
        stopImmediatePropagation() { intercepted = true; },
      });
      return intercepted;
    }

    const onboardingButton = { closest: () => null };
    for (const type of ['pointerdown', 'mousedown', 'click']) {
      assert.equal(dispatch(type, onboardingButton), false, `${type} consumed the modal button`);
    }
    assert.equal(dispatch('keydown', { closest: () => settings }), false);
    assert.equal(state.activeTab, 'dashboard');

    modalOpen = false;
    assert.equal(dispatch('pointerdown', onboardingButton), true, 'coordinate fallback is usable after closing');
    assert.equal(state.activeTab, 'settings');
  });
}

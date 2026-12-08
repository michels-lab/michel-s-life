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

function createOnboardingFixture() {
  const handlers = new Map();
  let root;
  const document = {
    body: { appendChild(element) { root = element; } },
    getElementById(id) { return id === 'mlv200Onboarding' ? root : null; },
    createElement() {
      return {
        set innerHTML(value) {
          this.html = value;
          this.name = value.includes('id="mlv200Name"') ? { value: '' } : null;
          this.themes = [...value.matchAll(/class="mlv200-theme ([^"]*)" data-mlv200-theme="([^"]+)"/g)]
            .map(([, active, theme]) => ({
              dataset: { mlv200Theme: theme },
              classList: new Set(active ? ['active'] : []),
            }));
          this.themes.forEach(theme => {
            theme.classList.toggle = (token, enabled) => {
              if (enabled) theme.classList.add(token);
              else theme.classList.delete(token);
            };
          });
          this.button = modalTarget('onboard', value.includes('data-mlv200-onboard="finish"') ? 'finish' : 'next');
        },
        dataset: {},
        querySelector(selector) { return selector === '#mlv200Name' ? this.name : null; },
        querySelectorAll(selector) { return selector === '[data-mlv200-theme]' ? this.themes : []; },
      };
    },
    addEventListener(type, handler) {
      const listeners = handlers.get(type) || [];
      listeners.push(handler);
      handlers.set(type, listeners);
    },
  };
  const window = {};
  const id = 'mlv-v30200-finish-system-script';
  const source = frontend.split(`<script id="${id}">`)[1].split('</script>')[0];
  const storage = new Map();
  vm.runInNewContext(source, {
    state: { settings: { onboardingRequired: true } }, document, window,
    localStorage: { getItem: key => storage.get(key), setItem: (key, value) => storage.set(key, value) },
    MutationObserver: class { observe() {} },
    setTimeout() {},
  });

  function dispatch(type, target) {
    for (const handler of handlers.get(type)) {
      handler({ target, preventDefault() {}, stopPropagation() {} });
    }
  }
  const { mountOnboarding } = window.MLV200FinishSystem;
  mountOnboarding();
  return { root, mountOnboarding, dispatch };
}

function modalTarget(kind, value) {
  const target = { dataset: { [kind === 'theme' ? 'mlv200Theme' : 'mlv200Onboard']: value } };
  target.closest = selector => selector === `[data-mlv200-${kind}]` ? target : null;
  return target;
}

test('background rendering keeps the active onboarding control after a category change', () => {
  const { root, mountOnboarding, dispatch } = createOnboardingFixture();
  dispatch('click', root.button);
  assert.match(root.html, /Choose your focus/);
  dispatch('change', { dataset: { mlv200Cat: 'academic' }, checked: true });
  const pressed = root.button;
  mountOnboarding();
  assert.equal(root.button, pressed, 'an unrelated render replaced Continue during the gesture');
  dispatch('click', pressed);
  assert.match(root.html, /Build your starting system/);

  dispatch('click', modalTarget('onboard', 'back'));
  assert.match(root.html, /data-mlv200-cat="academic" checked/, 'Back should still show the newly selected category');
});

test('changing the starting world keeps the typed name and updates the selected tile', () => {
  const { root, dispatch } = createOnboardingFixture();
  const name = root.name;
  const initial = root.themes.find(tile => tile.classList.has('active'));
  const other = root.themes.find(tile => tile !== initial);
  name.value = 'Test player';

  dispatch('click', modalTarget('theme', other.dataset.mlv200Theme));

  assert.equal(root.name, name, 'selecting a world replaced the name field');
  assert.equal(name.value, 'Test player');
  assert.equal(initial.classList.has('active'), false);
  assert.equal(other.classList.has('active'), true);
});

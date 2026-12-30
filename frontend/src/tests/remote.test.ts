import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { findNext, startRemote } from '../services/remote';

let stop: () => void;
const back = vi.fn(() => true);

const place = (id: string, left: number, top: number, tag = 'button', parent: Element = document.querySelector('main')!) => {
  const element = document.createElement(tag);
  element.id = id;
  element.getBoundingClientRect = () => ({ left, top, right: left + 100, bottom: top + 50, width: 100, height: 50 }) as DOMRect;
  parent.appendChild(element);
  return element;
};
const press = (key: string, keyCode = 0) =>
  (document.activeElement || document.body).dispatchEvent(new KeyboardEvent('keydown', { key, keyCode, bubbles: true, cancelable: true }));

beforeEach(() => {
  document.body.innerHTML = '<nav></nav><main></main>';
  Element.prototype.scrollIntoView = () => {};
  place('menu', 0, 200, 'button', document.querySelector('nav')!);
  place('a', 200, 0);
  place('b', 320, 0);
  place('c', 200, 100);
  stop = startRemote(back);
});
afterEach(() => {
  stop();
  back.mockClear();
});

test('arrows move to the nearest control in that direction', () => {
  document.getElementById('a')!.focus();
  press('ArrowRight');
  expect(document.activeElement!.id).toBe('b');
  press('ArrowDown');
  expect(document.activeElement!.id).toBe('c');
  press('ArrowLeft');
  expect(document.activeElement!.id).toBe('menu');
});

test('up and down stay out of the fixed menu', () => {
  expect(findNext(document.getElementById('c')!, 'down')).toBeNull();
});

test('the first arrow press lands on a control', () => {
  press('ArrowDown');
  expect(document.activeElement!.id).toBe('a');
});

test('left and right stay with a text box', () => {
  place('text', 200, 200, 'input').focus();
  press('ArrowLeft');
  expect(document.activeElement!.id).toBe('text');
  press('ArrowUp');
  expect(document.activeElement!.id).toBe('c');
});

test('the LG remote Back button and Escape go back', () => {
  press('Unidentified', 461);
  press('Escape');
  expect(back).toHaveBeenCalledTimes(2);
});


test('LG numeric arrow key codes work when key is Unidentified', () => {
  document.getElementById('a')!.focus();
  press('Unidentified', 39);
  expect(document.activeElement!.id).toBe('b');
  press('Unidentified', 40);
  expect(document.activeElement!.id).toBe('c');
});

test('the focus ring is enabled as soon as remote input is received', () => {
  press('Unidentified', 40);
  expect(document.documentElement.classList.contains('keys')).toBe(true);
  expect(document.activeElement!.id).toBe('a');
});

test('Back on the first screen is left for the browser', () => {
  back.mockReturnValueOnce(false);
  const event = new KeyboardEvent('keydown', { key: 'GoBack', cancelable: true });
  window.dispatchEvent(event);
  expect(event.defaultPrevented).toBe(false);
});

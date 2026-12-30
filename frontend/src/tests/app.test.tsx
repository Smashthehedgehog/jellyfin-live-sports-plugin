import { act, cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { App } from '../App';
import { attach } from '../player/engine';
import type { SportsEvent } from '../services/api';

vi.mock('../player/engine', () => ({ attach: vi.fn(() => () => {}) }));

const soon = new Date(Date.now() + 3 * 3600000).toISOString();
const game = (id: string, over: Partial<SportsEvent>): SportsEvent => ({
  id, title: '', sport: 'Basketball', league: 'Test League', category: 'Basketball', homeTeam: `Home ${id}`, awayTeam: `Away ${id}`,
  startTime: soon, status: 'upcoming', sourceName: 'Primary', ...over,
});
const EVENTS = [
  game('one', { status: 'live', score: '51-48', startTime: new Date(Date.now() - 3600000).toISOString() }),
  game('two', {}),
  game('three', { category: 'Soccer', sport: 'Soccer', homeTeam: 'River FC', awayTeam: 'Lake FC' }),
];
let replies: Record<string, () => { status?: number; body?: unknown }>;

beforeEach(() => {
  window.scrollTo = () => {};
  Element.prototype.scrollIntoView = () => {};
  localStorage.clear();
  localStorage.setItem('sportscenter.token', 'own');
  location.hash = '#/';
  replies = {
    events: () => ({ body: { refreshedAt: soon, events: EVENTS } }),
    'events/one/playback': () => ({ body: { playbackAvailable: true, streamType: 'hls', playbackUrl: 'https://s.test/1.m3u8', source: 'Primary' } }),
    sources: () => ({ body: [{ name: 'Primary', active: false, lastError: 'The site answered HTTP 503.' }, { name: 'Fallback 1', active: true }] }),
    refresh: () => ({ status: 429 }),
  };
  vi.stubGlobal('fetch', vi.fn(async (url: string, init: RequestInit) => {
    const auth = (init.headers as Record<string, string>).Authorization;
    const reply = auth.includes('Token="bad"') ? { status: 401 } : (replies[url.split('api/sports/')[1]] || (() => ({ status: 404 })))();
    return new Response(reply.status === 204 ? null : JSON.stringify(reply.body ?? {}), { status: reply.status ?? 200 });
  }));
});
afterEach(() => {
  cleanup();
  vi.mocked(attach).mockClear();
});

const go = (hash: string) => act(async () => {
  location.hash = hash;
  window.dispatchEvent(new HashChangeEvent('hashchange'));
});
const section = async (name: string) => within((await screen.findByRole('heading', { name })).closest('section')!);

test('home puts games in the right rows and lists only sports that have games', async () => {
  render(<App />);
  expect((await section('Live now')).getByText('Home one')).toBeTruthy();
  expect((await section('Upcoming games')).getByText('River FC')).toBeTruthy();
  expect((await section('Upcoming games')).queryByText('Home one')).toBeNull();
  expect(Array.from(document.querySelectorAll('.chip')).map((c) => c.textContent)).toEqual(['Basketball', 'Soccer']);
});

test('search filters by any word and offers a check when nothing matches', async () => {
  render(<App />);
  await go('#/search');
  const box = await screen.findByLabelText('Search games');
  fireEvent.change(box, { target: { value: 'soccer lake' } });
  expect(document.querySelectorAll('.card')).toHaveLength(1);
  fireEvent.change(box, { target: { value: 'nothing' } });
  expect(screen.getByText('Check for new games')).toBeTruthy();
});

test('a sport page shows only that sport', async () => {
  render(<App />);
  await go('#/sports/Soccer');
  await waitFor(() => expect(document.querySelectorAll('.card')).toHaveLength(1));
});

test('choosing a live game starts the player, and an error can be retried', async () => {
  render(<App />);
  await go('#/game/one');
  await waitFor(() => expect(attach).toHaveBeenCalledTimes(1));
  const [, stream, fail] = vi.mocked(attach).mock.calls[0];
  expect(stream.playbackUrl).toBe('https://s.test/1.m3u8');
  act(() => fail('It broke.'));
  expect(screen.getByRole('alert').textContent).toContain('It broke.');
  fireEvent.click(screen.getByText('Try again'));
  expect(attach).toHaveBeenCalledTimes(2);
});

test('embedded streams are sandboxed and cannot open popups or navigate the Jellyfin app', async () => {
  replies['events/one/playback'] = () => ({ body: {
    playbackAvailable: true,
    streamType: 'embed',
    playbackUrl: 'https://s.test/embed/1',
    source: 'Primary',
  } });
  render(<App />);
  await go('#/game/one');
  const frame = await screen.findByTitle('Away one at Home one') as HTMLIFrameElement;
  expect(frame.getAttribute('sandbox')).toBe('allow-scripts allow-same-origin allow-forms allow-presentation');
  expect(frame.getAttribute('sandbox')).not.toContain('allow-popups');
  expect(frame.getAttribute('sandbox')).not.toContain('allow-top-navigation');
});

test('an unavailable stream shows the reason, and an upcoming game does not ask for a stream', async () => {
  replies['events/one/playback'] = () => ({ body: { playbackAvailable: false, reason: 'No stream published yet.', source: 'Primary' } });
  render(<App />);
  await go('#/game/one');
  expect(await screen.findByText('No stream published yet.')).toBeTruthy();
  await go('#/game/two');
  expect(await screen.findByText(/^Starts/)).toBeTruthy();
  expect(attach).not.toHaveBeenCalled();
});

test('following a team fills Favorites and is remembered', async () => {
  render(<App />);
  await go('#/game/three');
  fireEvent.click(await screen.findByRole('button', { name: /Follow Lake FC/ }));
  await go('#/favorites');
  expect(document.querySelectorAll('.card')).toHaveLength(1);
  expect(localStorage.getItem('sportscenter.favorites')).toBe('["Lake FC"]');
});

test('settings shows source health and explains the refresh limit', async () => {
  render(<App />);
  await go('#/settings');
  expect(await screen.findByText('The site answered HTTP 503.')).toBeTruthy();
  fireEvent.click(screen.getByText('Refresh games'));
  expect(await screen.findByText(/moments ago/)).toBeTruthy();
});

test('a rejected token leads to sign-in, unless Jellyfin web has a session', async () => {
  localStorage.setItem('sportscenter.token', 'bad');
  render(<App />);
  expect(await screen.findByLabelText('Password')).toBeTruthy();
  cleanup();
  localStorage.setItem('sportscenter.token', 'bad');
  localStorage.setItem('jellyfin_credentials', JSON.stringify({ Servers: [{ AccessToken: 'web' }] }));
  render(<App />);
  expect(await screen.findByRole('heading', { name: 'Live now' })).toBeTruthy();
});

test('games stay on screen when the server stops answering', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true });
  render(<App />);
  await screen.findByRole('heading', { name: 'Live now' });
  replies.events = () => ({ status: 500 });
  await act(() => vi.advanceTimersByTimeAsync(31000));
  expect(screen.getByText(/may be out of date/)).toBeTruthy();
  expect(screen.getByRole('heading', { name: 'Live now' })).toBeTruthy();
  vi.useRealTimers();
});

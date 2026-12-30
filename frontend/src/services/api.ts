export type Status = 'upcoming' | 'live' | 'halftime' | 'paused' | 'finished' | 'unknown';

export interface SportsEvent {
  id: string;
  title: string;
  sport: string;
  league: string;
  category: string;
  homeTeam: string;
  awayTeam: string;
  homeLogo?: string;
  awayLogo?: string;
  startTime?: string;
  status: Status;
  score?: string;
  eventUrl?: string;
  sourceName: string;
}

export interface Listing {
  refreshedAt?: string;
  events: SportsEvent[];
}

export interface Playback {
  playbackAvailable: boolean;
  streamType?: 'hls' | 'dash' | 'video' | 'embed';
  playbackUrl?: string;
  source: string;
  reason?: string;
}

export interface Source {
  name: string;
  active: boolean;
  lastSuccess?: string;
  lastError?: string;
}

export class SignedOutError extends Error {}

/** Some TV browsers throw on storage access, so a lost preference must never break the page. */
export const storage = {
  get(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  },
  set(key: string, value: string | null) {
    try {
      if (value === null) localStorage.removeItem(key);
      else localStorage.setItem(key, value);
    } catch {
      /* not remembered */
    }
  },
};

const TOKEN = 'sportscenter.token';
const DEVICE = 'sportscenter.device';
const root = new URL('..', location.href.split('#')[0]).href;

/** The session of Jellyfin's own web app, which is readable when this page is served by the same server. */
function jellyfinToken(): string | null {
  try {
    const saved = JSON.parse(storage.get('jellyfin_credentials') || '{}');
    const server = (saved.Servers || []).find((s: { AccessToken?: string }) => s.AccessToken);
    return server ? server.AccessToken : null;
  } catch {
    return null;
  }
}

export const hasOwnSession = () => storage.get(TOKEN) !== null;

export const signOut = () => storage.set(TOKEN, null);

function authHeader(token: string | null): string {
  let device = storage.get(DEVICE);
  if (!device) {
    device = Math.random().toString(36).slice(2) + Date.now().toString(36);
    storage.set(DEVICE, device);
  }
  const base = `MediaBrowser Client="Sports Center", Device="Browser", DeviceId="${device}", Version="1.0.0"`;
  return token ? `${base}, Token="${token}"` : base;
}

async function request(path: string, method = 'GET'): Promise<Response> {
  const own = storage.get(TOKEN);
  const token = own || jellyfinToken();
  if (!token) throw new SignedOutError();
  const response = await fetch(`${root}api/sports/${path}`, { method, headers: { Authorization: authHeader(token) } });
  if (response.status === 401 || response.status === 403) {
    if (own) {
      signOut();
      return request(path, method);
    }
    throw new SignedOutError();
  }
  return response;
}

async function getJson<T>(path: string): Promise<T> {
  const response = await request(path);
  if (!response.ok) throw new Error(`The server answered ${response.status}.`);
  return response.json();
}

export const getListing = () => getJson<Listing>('events');
export const getPlayback = (id: string) => getJson<Playback>(`events/${encodeURIComponent(id)}/playback`);
export const getSources = () => getJson<Source[]>('sources');

/** False means a refresh ran moments ago, so the listing is already current. */
export const refresh = async () => (await request('refresh', 'POST')).status !== 429;

export async function signIn(username: string, password: string): Promise<void> {
  const response = await fetch(`${root}Users/AuthenticateByName`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: authHeader(null) },
    body: JSON.stringify({ Username: username, Pw: password }),
  });
  if (response.status === 401) throw new Error('That username and password did not match a Jellyfin account.');
  if (!response.ok) throw new Error('Jellyfin could not be reached. Check that the server is running and try again.');
  storage.set(TOKEN, (await response.json()).AccessToken);
}

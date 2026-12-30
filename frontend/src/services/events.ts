import { storage, type SportsEvent, type Status } from './api';

const LABELS: Record<Status, string> = {
  live: 'Live',
  halftime: 'Halftime',
  paused: 'Paused',
  upcoming: 'Upcoming',
  finished: 'Final',
  unknown: 'Not confirmed live',
};

export const statusLabel = (event: SportsEvent) => LABELS[event.status];
export const inPlay = (event: SportsEvent) => event.status === 'live' || event.status === 'halftime' || event.status === 'paused';
export const hasTeams = (event: SportsEvent) => Boolean(event.homeTeam && event.awayTeam);

export function matches(event: SportsEvent, query: string): boolean {
  const text = [event.title, event.homeTeam, event.awayTeam, event.league, event.sport, event.category].join(' ').toLowerCase();
  return query.toLowerCase().split(/\s+/).every((word) => text.includes(word));
}

export function startLabel(event: SportsEvent, now = new Date()): string {
  if (!event.startTime) return 'Time to be announced';
  const start = new Date(event.startTime);
  const time = start.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
  const midnight = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
  const days = Math.round((midnight(start) - midnight(now)) / 86400000);
  if (days === 0) return `Today, ${time}`;
  if (days === 1) return `Tomorrow, ${time}`;
  return `${start.toLocaleDateString([], { weekday: 'short', month: 'short', day: 'numeric' })}, ${time}`;
}

const FAVORITES = 'sportscenter.favorites';

export function loadFavorites(): string[] {
  try {
    const saved = JSON.parse(storage.get(FAVORITES) || '[]');
    return Array.isArray(saved) ? saved : [];
  } catch {
    return [];
  }
}

export const saveFavorites = (names: string[]) => storage.set(FAVORITES, JSON.stringify(names));

/** What can be followed: both teams, or the league for events without teams such as a fight card. */
export const followable = (event: SportsEvent) => (hasTeams(event) ? [event.awayTeam, event.homeTeam] : event.league ? [event.league] : []);

export const isFavorite = (event: SportsEvent, favorites: string[]) =>
  [event.homeTeam, event.awayTeam, event.league].some((name) => name && favorites.includes(name));

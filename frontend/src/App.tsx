import { useCallback, useEffect, useRef, useState } from 'react';
import { Section } from './components/EventCard';
import { Icon, type IconName } from './components/Icon';
import { Game } from './pages/Game';
import { CategoryLinks, Home } from './pages/Home';
import { Settings } from './pages/Settings';
import { SignIn } from './pages/SignIn';
import { getListing, refresh, SignedOutError, signOut, type Listing } from './services/api';
import { inPlay, isFavorite, loadFavorites, matches, saveFavorites } from './services/events';
import { focusFirst, isShown, moveTo, startRemote, usingKeys } from './services/remote';

const POLL_MS = 30000;
const MENU: [string, string, IconName][] = [
  ['', 'Home', 'home'],
  ['live', 'Live now', 'live'],
  ['upcoming', 'Upcoming', 'upcoming'],
  ['search', 'Search', 'search'],
  ['sports', 'Sports', 'sports'],
  ['favorites', 'Favorites', 'favorites'],
  ['settings', 'Settings', 'settings'],
];

const readRoute = () => location.hash.replace(/^#\/?/, '');

const goBack = () => {
  if (readRoute() === '') return false;
  if (history.length > 1) history.back();
  else location.hash = '#/';
  return true;
};

export function App() {
  const [route, setRoute] = useState(readRoute);
  const [listing, setListing] = useState<Listing>();
  const [signedOut, setSignedOut] = useState(false);
  const [offline, setOffline] = useState(false);
  const [favorites, setFavorites] = useState(loadFavorites);
  const [query, setQuery] = useState('');
  const lastFocus = useRef<Record<string, string>>({});

  const load = useCallback(async () => {
    try {
      setListing(await getListing());
      setSignedOut(false);
      setOffline(false);
    } catch (reason) {
      if (reason instanceof SignedOutError) setSignedOut(true);
      else setOffline(true);
    }
  }, []);

  const refreshNow = useCallback(async () => {
    const ran = await refresh();
    await load();
    return ran;
  }, [load]);

  useEffect(() => {
    void load();
    const timer = setInterval(load, POLL_MS);
    const onHash = () => setRoute(readRoute());
    window.addEventListener('hashchange', onHash);
    const stopRemote = startRemote(goBack);
    return () => {
      clearInterval(timer);
      window.removeEventListener('hashchange', onHash);
      stopRemote();
    };
  }, [load]);

  // With a remote there is no pointer, so each screen starts on a control, or where the viewer left it.
  const ready = Boolean(listing) || signedOut;
  useEffect(() => {
    window.scrollTo(0, 0);
    if (!ready || !usingKeys() || !isShown()) return;
    const href = lastFocus.current[route];
    const previous = href && document.querySelector<HTMLElement>(`main a[href="${href}"]`);
    if (previous) moveTo(previous);
    else focusFirst();
  }, [route, ready, signedOut]);

  if (signedOut) return <SignIn onDone={load} />;

  const follow = (name: string) => {
    const next = favorites.includes(name) ? favorites.filter((f) => f !== name) : [...favorites, name];
    setFavorites(next);
    saveFavorites(next);
  };

  const events = listing?.events || [];
  const [page, ...rest] = route.split('/');
  const argument = decodeURIComponent(rest.join('/'));

  const content = () => {
    if (!listing) return <p className="empty">{offline ? 'Sports Center could not be reached. Trying again shortly.' : 'Loading games…'}</p>;
    if (page === 'settings') return <Settings refreshedAt={listing.refreshedAt} onRefresh={refreshNow} onSignOut={() => (signOut(), setListing(undefined), void load())} />;
    if (page === 'game') {
      const event = events.find((e) => e.id === argument);
      return event ? (
        <Game key={event.id} event={event} favorites={favorites} onFollow={follow} onBack={goBack} />
      ) : (
        <p className="empty">
          This game is no longer listed. <a href="#/">See all games</a>
        </p>
      );
    }
    if (page === 'search') {
      const text = query.trim();
      const found = text ? events.filter((e) => matches(e, text)) : [];
      return (
        <>
          <h1>Search</h1>
          <input className="search" type="search" value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Team, league or sport" aria-label="Search games" data-autofocus />
          {text && !found.length && (
            <p className="empty">
              No listed game matches “{text}”.{' '}
              <button className="button button-quiet" onClick={() => void refreshNow().catch(() => setOffline(true))}>
                Check for new games
              </button>
            </p>
          )}
          <Section title="Results" events={found} />
        </>
      );
    }
    if (page === 'live') {
      const live = events.filter(inPlay);
      return live.length ? <Section title="Live now" events={live} /> : <Empty title="Live now" text="No game is confirmed live right now." />;
    }
    if (page === 'upcoming') {
      const upcoming = events.filter((e) => e.status === 'upcoming');
      return upcoming.length ? <Section title="Upcoming games" events={upcoming} /> : <Empty title="Upcoming games" text="No upcoming games are listed." />;
    }
    if (page === 'favorites') {
      const followed = events.filter((e) => isFavorite(e, favorites));
      return followed.length ? (
        <Section title="Favorites" events={followed} />
      ) : (
        <Empty title="Favorites" text={favorites.length ? 'None of the teams you follow have a game listed.' : 'Open a game and choose Follow to see that team’s games here.'} />
      );
    }
    if (!events.length) return <Empty title="No games listed" text="Check the sources in Settings. New games appear here on their own." />;
    if (page === 'sports') {
      return (
        <>
          <h1>{argument || 'Sports'}</h1>
          <CategoryLinks events={events} />
          <Section title="Games" events={events.filter((e) => !argument || e.category === argument)} />
        </>
      );
    }
    return <Home events={events} />;
  };

  return (
    <>
      <nav aria-label="Main">
        {MENU.map(([target, label, icon]) => (
          <a key={target} href={`#/${target}`} aria-current={page === target ? 'page' : undefined}>
            <Icon name={icon} />
            <span>{label}</span>
          </a>
        ))}
      </nav>
      <main
        className={page === 'game' ? 'watching' : undefined}
        onFocus={(e) => {
          const href = e.target.getAttribute('href');
          if (href) lastFocus.current[route] = href;
        }}
      >
        {offline && listing && <p className="offline" role="status">Sports Center is not answering. These games may be out of date.</p>}
        {content()}
      </main>
    </>
  );
}

const Empty = ({ title, text }: { title: string; text: string }) => (
  <>
    <h1>{title}</h1>
    <p className="empty">{text}</p>
  </>
);

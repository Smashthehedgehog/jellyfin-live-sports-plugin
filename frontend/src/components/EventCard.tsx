import { useState } from 'react';
import type { SportsEvent } from '../services/api';
import { hasTeams, inPlay, startLabel, statusLabel } from '../services/events';
import { Venue } from './Venue';

function Crest({ name, logo }: { name: string; logo?: string }) {
  const [broken, setBroken] = useState(false);
  if (logo && !broken) return <img className="crest" src={logo} alt="" referrerPolicy="no-referrer" onError={() => setBroken(true)} />;
  const initials = name.split(/\s+/).map((word) => word[0]).join('').slice(0, 3).toUpperCase();
  return <span className="crest crest-initials">{initials}</span>;
}

export const Badge = ({ event }: { event: SportsEvent }) => <span className={`badge badge-${event.status}`}>{statusLabel(event)}</span>;

export function Matchup({ event }: { event: SportsEvent }) {
  if (!hasTeams(event)) return null;
  return (
    <span className="matchup" aria-hidden="true">
      <Crest name={event.awayTeam} logo={event.awayLogo} />
      <span className="matchup-middle">{event.score || 'at'}</span>
      <Crest name={event.homeTeam} logo={event.homeLogo} />
    </span>
  );
}

export function EventCard({ event }: { event: SportsEvent }) {
  return (
    <a className="card" href={`#/game/${event.id}`}>
      <span className="card-art">
        <Venue category={event.category} />
        <Matchup event={event} />
        <Badge event={event} />
      </span>
      <span className="card-name">
        {hasTeams(event) ? (
          <>
            <span>{event.awayTeam}</span>
            <span>{event.homeTeam}</span>
          </>
        ) : (
          <span>{event.title}</span>
        )}
      </span>
      <span className="card-meta">
        {[event.league || event.category, !inPlay(event) && startLabel(event)].filter(Boolean).join(' · ')}
      </span>
    </a>
  );
}

export function Section({ title, events, row }: { title: string; events: SportsEvent[]; row?: boolean }) {
  if (!events.length) return null;
  return (
    <section>
      <h2>{title}</h2>
      <div className={row ? 'cards cards-row' : 'cards'}>
        {events.map((event) => (
          <EventCard key={event.id} event={event} />
        ))}
      </div>
    </section>
  );
}

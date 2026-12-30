import { Badge, Matchup, Section } from '../components/EventCard';
import { Venue } from '../components/Venue';
import type { SportsEvent } from '../services/api';
import { hasTeams, inPlay, startLabel } from '../services/events';

export const categoriesOf = (events: SportsEvent[]) => Array.from(new Set(events.map((e) => e.category))).sort();

export const CategoryLinks = ({ events }: { events: SportsEvent[] }) => (
  <div className="chips">
    {categoriesOf(events).map((name) => (
      <a key={name} className="chip" href={`#/sports/${encodeURIComponent(name)}`}>
        {name}
      </a>
    ))}
  </div>
);

export function Home({ events }: { events: SportsEvent[] }) {
  const live = events.filter(inPlay);
  const upcoming = events.filter((e) => e.status === 'upcoming');
  const lead = live[0] || upcoming[0];
  return (
    <>
      {lead && (
        <section className="lead">
          <Venue category={lead.category} />
          <div className="lead-text">
            <p className="lead-meta">
              <Badge event={lead} /> {lead.league || lead.category}
            </p>
            <h1>{hasTeams(lead) ? `${lead.awayTeam} at ${lead.homeTeam}` : lead.title}</h1>
            {!inPlay(lead) && <p>{startLabel(lead)}</p>}
            <a className="button" href={`#/game/${lead.id}`} data-autofocus>
              {inPlay(lead) ? 'Watch now' : 'Game details'}
            </a>
          </div>
          <Matchup event={lead} />
        </section>
      )}
      <CategoryLinks events={events} />
      <Section row title="Live now" events={live} />
      <Section row title="Upcoming games" events={upcoming} />
      <Section row title="Started, not confirmed live" events={events.filter((e) => e.status === 'unknown')} />
      <Section row title="Finished" events={events.filter((e) => e.status === 'finished')} />
    </>
  );
}

import { useEffect, useState } from 'react';
import { Badge, Matchup } from '../components/EventCard';
import { Icon } from '../components/Icon';
import { Venue } from '../components/Venue';
import { Player } from '../player/Player';
import { getPlayback, type Playback, type SportsEvent } from '../services/api';
import { followable, hasTeams, inPlay, startLabel } from '../services/events';

interface Props {
  event: SportsEvent;
  favorites: string[];
  onFollow: (name: string) => void;
  onBack: () => void;
}

export function Game({ event, favorites, onFollow, onBack }: Props) {
  const [playback, setPlayback] = useState<Playback>();
  const [failed, setFailed] = useState(false);
  const waitingToStart = event.status === 'upcoming';
  const over = event.status === 'finished';

  useEffect(() => {
    if (waitingToStart || over) return;
    let current = true;
    setFailed(false);
    getPlayback(event.id).then(
      (result) => current && setPlayback(result),
      () => current && setFailed(true),
    );
    return () => {
      current = false;
    };
  }, [event.id, waitingToStart, over]);

  const name = hasTeams(event) ? `${event.awayTeam} at ${event.homeTeam}` : event.title;
  // An open stream keeps playing even if the listing marks the game finished.
  const playing = playback?.playbackAvailable ? playback : null;
  let message = 'Finding the stream…';
  if (waitingToStart) message = `Starts ${startLabel(event).replace(/^T/, 't')}. Come back then to watch.`;
  else if (over) message = 'This game has finished.';
  else if (failed) message = 'Sports Center could not be reached. Check your connection, then open the game again.';
  else if (playback?.reason) message = playback.reason;

  return (
    <>
      {playing ? (
        <Player stream={playing} title={name} onBack={onBack} />
      ) : (
        <div className="player player-idle">
          <Venue category={event.category} />
          <Matchup event={event} />
          <p role="status">{message}</p>
          <button className="control embed-back" onClick={onBack} data-autofocus>
            <Icon name="back" />
            <span>Games</span>
          </button>
        </div>
      )}
      <section className="details">
        <h1>{name}</h1>
        <p>
          <Badge event={event} /> {[event.league, event.category !== event.league && event.category].filter(Boolean).join(' · ')}
          {event.score && inPlay(event) ? ` · ${event.score}` : ''}
        </p>
        <p className="quiet">
          {startLabel(event)} · Listed by {event.sourceName}
        </p>
        <div className="chips">
          {followable(event).map((item) => (
            <button key={item} className="chip" aria-pressed={favorites.includes(item)} onClick={() => onFollow(item)}>
              <Icon name="favorites" filled={favorites.includes(item)} />
              <span>
                {favorites.includes(item) ? 'Following' : 'Follow'} {item}
              </span>
            </button>
          ))}
          {event.eventUrl && (
            <a className="chip" href={event.eventUrl} target="_blank" rel="noopener noreferrer">
              Open on the source site
            </a>
          )}
        </div>
      </section>
    </>
  );
}

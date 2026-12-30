import { useEffect, useRef, useState } from 'react';
import { Icon } from '../components/Icon';
import type { Playback } from '../services/api';
import { attach } from './engine';

const START_TIMEOUT = 25000;

export function Player({ stream, title, onBack }: { stream: Playback; title: string; onBack: () => void }) {
  return stream.streamType === 'embed' ? <Embed stream={stream} title={title} onBack={onBack} /> : <Video stream={stream} title={title} onBack={onBack} />;
}

/** Third-party embeds are sandboxed so they cannot open popups or navigate the parent Jellyfin app. */
function Embed({ stream, title, onBack }: { stream: Playback; title: string; onBack: () => void }) {
  return (
    <div className="player">
      <iframe
        src={stream.playbackUrl}
        title={title}
        allow="autoplay; fullscreen; encrypted-media; picture-in-picture"
        allowFullScreen
        referrerPolicy="strict-origin-when-cross-origin"
        sandbox="allow-scripts allow-same-origin allow-forms allow-presentation"
      />
      <button className="control embed-back" onClick={onBack} data-autofocus>
        <Icon name="back" />
        <span>Games</span>
      </button>
    </div>
  );
}

function Video({ stream, title, onBack }: { stream: Playback; title: string; onBack: () => void }) {
  const box = useRef<HTMLDivElement>(null);
  const video = useRef<HTMLVideoElement>(null);
  const [attempt, setAttempt] = useState(0);
  const [error, setError] = useState('');
  const [waiting, setWaiting] = useState(true);
  const [paused, setPaused] = useState(true);
  const [volume, setVolume] = useState(1);
  const [awake, setAwake] = useState(true);

  useEffect(() => {
    const element = video.current!;
    setError('');
    setWaiting(true);
    const detach = attach(element, stream, setError);
    const timer = setTimeout(() => {
      if (element.readyState < 2) setError('The stream did not start in time. It may not have begun yet.');
    }, START_TIMEOUT);
    return () => {
      clearTimeout(timer);
      detach();
    };
  }, [stream, attempt]);

  // Controls fade while the game is playing and return on any input.
  useEffect(() => {
    if (!awake || paused || error) return;
    const timer = setTimeout(() => setAwake(false), 4000);
    return () => clearTimeout(timer);
  }, [awake, paused, error]);

  const shown = awake || paused || Boolean(error);
  const wake = () => setAwake(true);
  const toggle = () => {
    const element = video.current!;
    if (element.paused) void element.play()?.catch(() => {});
    else element.pause();
  };
  const changeVolume = (value: number) => {
    const element = video.current!;
    element.volume = value;
    element.muted = value === 0;
  };
  const fullscreen = () => {
    const element = video.current as HTMLVideoElement & { webkitEnterFullscreen?: () => void };
    if (document.fullscreenElement) void document.exitFullscreen();
    else if ('requestFullscreen' in box.current!) void box.current!.requestFullscreen().catch(() => {});
    else element.webkitEnterFullscreen?.(); // iPhone
  };

  return (
    <div
      className={shown ? 'player' : 'player asleep'}
      ref={box}
      onMouseMove={wake}
      onTouchStart={wake}
      onKeyDownCapture={(event) => {
        // The first press on a hidden control only reveals it.
        if (!shown && (event.key === 'Enter' || event.key.startsWith('Arrow'))) {
          event.preventDefault();
          event.stopPropagation();
        }
        wake();
      }}
    >
      <video
        ref={video}
        playsInline
        aria-label={title}
        onClick={toggle}
        onPlay={() => setPaused(false)}
        onPause={() => setPaused(true)}
        onPlaying={() => setWaiting(false)}
        onCanPlay={() => setWaiting(false)}
        onWaiting={() => setWaiting(true)}
        onVolumeChange={(event) => setVolume(event.currentTarget.muted ? 0 : event.currentTarget.volume)}
      />
      {waiting && !error && <div className="spinner" role="status" aria-label="Loading the stream" />}
      {error && (
        <div className="player-message" role="alert">
          <p>{error}</p>
          <button className="button" onClick={() => setAttempt(attempt + 1)} data-autofocus>
            Try again
          </button>
        </div>
      )}
      <div className="controls">
        <button className="control" onClick={onBack}>
          <Icon name="back" />
        <span>Games</span>
        </button>
        <button className="control" onClick={toggle} disabled={Boolean(error)} data-autofocus={error ? undefined : true} aria-label={paused ? 'Play' : 'Pause'}>
          <Icon name={paused ? 'play' : 'pause'} />
        </button>
        <button className="control" onClick={() => changeVolume(volume ? 0 : 1)} aria-label={volume ? 'Mute' : 'Unmute'}>
          <Icon name={volume ? 'volume' : 'muted'} />
        </button>
        <input type="range" min="0" max="1" step="0.05" value={volume} aria-label="Volume" onChange={(event) => changeVolume(Number(event.target.value))} />
        <span className="controls-title">{title}</span>
        <button className="control" onClick={fullscreen} aria-label="Fullscreen">
          <Icon name="fullscreen" />
        </button>
      </div>
    </div>
  );
}

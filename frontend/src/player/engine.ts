import type { Playback } from '../services/api';

/** Starts a stream on a video element. Calls fail once if it cannot play. Returns a cleanup function. */
export function attach(video: HTMLVideoElement, stream: Playback, fail: (message: string) => void): () => void {
  const url = stream.playbackUrl!;
  let closed = false;
  let release = () => {};

  const failOnce = (message: string) => {
    if (closed) return;
    closed = true;
    fail(message);
  };
  const generic = 'The stream could not be loaded. It may have ended, or the source may be having trouble.';

  const native = (onError: () => void) => {
    video.addEventListener('error', onError);
    video.src = url;
    release = () => video.removeEventListener('error', onError);
    start();
  };
  // Browsers may refuse to start with sound until someone presses a button; the Play control covers that.
  const start = () => void video.play()?.catch(() => {});

  const withHlsJs = async () => {
    release();
    const { default: Hls } = await import('hls.js');
    if (closed) return;
    if (!Hls.isSupported()) return failOnce('This browser cannot play this stream format.');
    const hls = new Hls();
    release = () => hls.destroy();
    let recovered = false;
    hls.on(Hls.Events.ERROR, (_, data) => {
      if (!data.fatal) return;
      if (data.type === Hls.ErrorTypes.MEDIA_ERROR && !recovered) {
        recovered = true;
        hls.recoverMediaError();
      } else {
        failOnce(generic);
      }
    });
    hls.on(Hls.Events.MANIFEST_PARSED, start);
    hls.loadSource(url);
    hls.attachMedia(video);
  };

  const withDash = async () => {
    if (!('MediaSource' in window)) return failOnce('This browser cannot play this stream format.');
    const { MediaPlayer } = await import('dashjs');
    if (closed) return;
    const player = MediaPlayer().create();
    release = () => player.destroy();
    player.on(MediaPlayer.events.ERROR, () => failOnce(generic));
    player.initialize(video, url, true);
  };

  const load = async () => {
    if (stream.streamType === 'dash') await withDash();
    else if (stream.streamType === 'video') native(() => failOnce(generic));
    // The TV's and phone's own HLS player uses the hardware decoder, so it goes first.
    else if (video.canPlayType('application/vnd.apple.mpegurl')) native(() => void withHlsJs().catch(() => failOnce(generic)));
    else await withHlsJs();
  };
  load().catch(() => failOnce(generic));

  return () => {
    closed = true;
    release();
    video.removeAttribute('src');
    video.load();
  };
}

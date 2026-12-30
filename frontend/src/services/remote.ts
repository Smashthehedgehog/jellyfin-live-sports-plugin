/** Arrow-key movement between controls, for TV remotes and keyboards. */
type Direction = 'left' | 'right' | 'up' | 'down';

const ARROWS: Record<string, Direction> = { ArrowLeft: 'left', ArrowRight: 'right', ArrowUp: 'up', ArrowDown: 'down' };
const ARROW_CODES: Record<number, Direction> = { 37: 'left', 38: 'up', 39: 'right', 40: 'down' };
const FOCUSABLE = 'a[href], button:not(:disabled), input:not(:disabled), select:not(:disabled), textarea:not(:disabled), iframe, [tabindex]:not([tabindex="-1"])';
const WEBOS_BACK_CODES = new Set([461, 10009]);

export const isTv = /web0s|webos|smart-?tv|android tv|\baft[a-z]/i.test(navigator.userAgent);
// The Jellyfin Custom Tabs page hosts this app in an iframe. Some webOS builds
// mask the TV user-agent, so embedded mode must also enable remote navigation.
export const isEmbedded = window.self !== window.top;
/** False while this app sits in a Jellyfin tab that is not open. Taking focus then would lock the remote out of Jellyfin. */
export const isShown = () => !window.frameElement || window.frameElement.getBoundingClientRect().width > 0;

function gap(from: DOMRect, to: DOMRect, direction: Direction): number {
  const horizontal = direction === 'left' || direction === 'right';
  const ahead = {
    left: from.left - to.right,
    right: to.left - from.right,
    up: from.top - to.bottom,
    down: to.top - from.bottom,
  }[direction];
  if (ahead < -4) return Infinity;
  const aside = horizontal
    ? Math.max(0, to.top - from.bottom, from.top - to.bottom)
    : Math.max(0, to.left - from.right, from.left - to.right);
  const offCentre = horizontal ? Math.abs(from.top - to.top) : Math.abs(from.left - to.left);
  return Math.max(0, ahead) + aside * 3 + offCentre * 0.1;
}

export function findNext(from: Element, direction: Direction): HTMLElement | null {
  const origin = from.getBoundingClientRect();
  const inMenu = Boolean(from.closest('nav'));
  const sideways = direction === 'left' || direction === 'right';
  let best: HTMLElement | null = null;
  let bestGap = Infinity;
  document.querySelectorAll<HTMLElement>(FOCUSABLE).forEach((candidate) => {
    const box = candidate.getBoundingClientRect();
    if (candidate === from || box.width === 0) return;
    // The menu stays put while the page scrolls, so up and down must not cross into or out of it.
    if (!sideways && Boolean(candidate.closest('nav')) !== inMenu) return;
    const distance = gap(origin, box, direction);
    if (distance < bestGap) {
      best = candidate;
      bestGap = distance;
    }
  });
  return best;
}

export function moveTo(element: HTMLElement) {
  element.focus({ preventScroll: true });
  element.scrollIntoView({ block: 'center', inline: 'center', behavior: isTv ? 'auto' : 'smooth' });
}

export function focusFirst() {
  const target = document.querySelector<HTMLElement>('main [data-autofocus]')
    || document.querySelector<HTMLElement>('main a[href], main button:not(:disabled), main input:not(:disabled), main [tabindex]:not([tabindex="-1"])')
    || document.querySelector<HTMLElement>('nav a[href]');
  if (target) moveTo(target);
}

export const usingKeys = () => isTv || isEmbedded || document.documentElement.classList.contains('keys');

/** What had focus in Jellyfin before this tab opened, usually the tab's own button. */
let returnTo: HTMLElement | null = null;

/** Runs each time the tab around this app is opened. */
function enter() {
  const frame = window.frameElement as HTMLElement | null; // null when the surrounding page is on another origin
  if (frame) {
    const outside = window.parent.document.activeElement;
    if (outside !== frame) returnTo = outside as HTMLElement | null;
    // Header heights differ between Jellyfin's layouts, so measure instead of assuming one.
    frame.style.height = `${window.parent.innerHeight - Math.max(0, frame.getBoundingClientRect().top)}px`;
  }
  window.focus();
  if (!document.activeElement || document.activeElement === document.body) focusFirst();
}

/** Hands the remote back to Jellyfin. False when there is nothing there to focus. */
function leave(): boolean {
  if (!isEmbedded || !returnTo || !returnTo.offsetParent) return false;
  returnTo.focus();
  return true;
}

/** goBack returns false when the app is already on its first screen. */
export function startRemote(goBack: () => boolean): () => void {
  const root = document.documentElement;
  if (isTv) root.classList.add('tv');
  if (isEmbedded) root.classList.add('embedded');

  const onKey = (event: KeyboardEvent) => {
    root.classList.add('keys');
    if (event.defaultPrevented) return;
    if (WEBOS_BACK_CODES.has(event.keyCode) || event.key === 'GoBack' || event.key === 'Back' || (event.key === 'Escape' && !document.fullscreenElement)) {
      if (goBack() || leave()) event.preventDefault();
      else if (isEmbedded) window.parent.history.back();
      return;
    }
    // Some webOS releases report only keyCode (37-40), with key='Unidentified'.
    const direction = ARROWS[event.key] || ARROW_CODES[event.keyCode];
    if (!direction || event.altKey || event.ctrlKey || event.metaKey) return;
    const current = document.activeElement;
    // Left and right belong to the caret or slider while an input has focus.
    if (current instanceof HTMLInputElement && (direction === 'left' || direction === 'right')) return;
    if (!current || current === document.body) {
      event.preventDefault();
      focusFirst();
      return;
    }
    const next = findNext(current, direction);
    if (next) {
      event.preventDefault();
      moveTo(next);
    } else if (direction === 'up' && leave()) {
      event.preventDefault();
    }
  };
  const onPointer = () => root.classList.remove('keys');
  // Capture before page widgets can swallow remote events. This listener lives
  // inside the Sports Center document, so the parent iframe must receive focus.
  window.addEventListener('keydown', onKey, true);
  window.addEventListener('mousedown', onPointer);
  const shown = isEmbedded ? new IntersectionObserver((entries) => entries.some((entry) => entry.isIntersecting) && enter()) : null;
  shown?.observe(document.documentElement);
  return () => {
    shown?.disconnect();
    window.removeEventListener('keydown', onKey, true);
    window.removeEventListener('mousedown', onPointer);
  };
}

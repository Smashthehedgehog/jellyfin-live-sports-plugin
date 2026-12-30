import type { ReactNode } from 'react';

/** Playing-surface line art behind a matchup, drawn in a 320 by 180 box and tinted per sport. */
const pitch = (
  <>
    <path d="M160 0v180M0 40h46v100H0M320 40h-46v100h46M0 68h18v44H0M320 68h-18v44h18" />
    <circle cx="160" cy="90" r="34" />
  </>
);
const court = (
  <>
    <path d="M160 0v180M0 62h74v56H0M320 62h-74v56h74M0 14h34a78 78 0 010 152H0M320 14h-34a78 78 0 000 152h34" />
    <circle cx="160" cy="90" r="24" />
  </>
);
const gridiron = (
  <path d="M20 0v180M60 0v180M100 0v180M140 0v180M180 0v180M220 0v180M260 0v180M300 0v180M34 62h12M74 62h12M114 62h12M154 62h12M194 62h12M234 62h12M274 62h12M34 118h12M74 118h12M114 118h12M154 118h12M194 118h12M234 118h12M274 118h12" />
);
const rink = (
  <>
    <path d="M160 0v180M112 0v180M208 0v180M26 0v180M294 0v180" />
    <circle cx="160" cy="90" r="26" />
    <circle cx="68" cy="42" r="20" />
    <circle cx="68" cy="138" r="20" />
    <circle cx="252" cy="42" r="20" />
    <circle cx="252" cy="138" r="20" />
  </>
);
const diamond = <path d="M160 168L60 68M160 168L260 68M160 168l-46-46 46-46 46 46zM40 76a150 150 0 01240 0M96 104a78 78 0 01128 0" />;
const tennis = <path d="M30 20h260v140H30zM30 40h260M30 140h260M160 8v164M95 40v100M225 40v100M95 90h130" />;
const ring = <path d="M112 -10h96l68 68v64l-68 68h-96l-68-68V58zM126 20h68l48 48v44l-48 48h-68l-48-48V68z" />;
const track = <path d="M-10 130C60 130 70 40 150 40s60 90 190 60M-10 158C80 158 90 70 150 70s70 90 190 60" />;

const VENUES: [RegExp, string, ReactNode][] = [
  [/basketball|nba/i, '#8a552b', court],
  [/hockey|nhl/i, '#3d6480', rink],
  [/baseball|mlb|softball/i, '#7c4a2c', diamond],
  [/tennis/i, '#2f5f8f', tennis],
  [/mma|boxing|ufc|fight|wrestling/i, '#74303a', ring],
  [/racing|formula|nascar|motor/i, '#4b4f58', track],
  [/soccer|association|rugby/i, '#23654a', pitch],
  [/nfl|football/i, '#2e5a37', gridiron],
];

export function Venue({ category }: { category: string }) {
  const [, tint, lines] = VENUES.find(([pattern]) => pattern.test(category)) || [null, '#4a4d63', pitch];
  return (
    <svg className="venue" viewBox="0 0 320 180" preserveAspectRatio="xMidYMid slice" aria-hidden="true" style={{ background: tint }}>
      <g fill="none" stroke="#fff" strokeOpacity="0.22" strokeWidth="1.5">
        {lines}
      </g>
    </svg>
  );
}

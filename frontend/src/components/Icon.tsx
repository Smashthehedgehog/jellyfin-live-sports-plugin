const PATHS = {
  home: 'M4 11l8-7 8 7v9h-5v-6H9v6H4z',
  live: 'M12 10a2 2 0 100 4 2 2 0 000-4M7.8 7.8a6 6 0 000 8.4M16.2 7.8a6 6 0 010 8.4M5 5a10 10 0 000 14M19 5a10 10 0 010 14',
  upcoming: 'M5 6h14v14H5zM5 10h14M9 3v4M15 3v4',
  search: 'M10.5 4a6.5 6.5 0 100 13 6.5 6.5 0 000-13M15.5 15.5L20 20',
  sports: 'M8 4h8v5a4 4 0 01-8 0zM8 6H4c0 3 1.500 5 4 5M16 6h4c0 3-1.500 5-4 5M12 13v4M8 20h8M9.500 20c0-2 1-3 2.500-3s2.500 1 2.500 3',
  favorites: 'M12 4l2.500 5.200 5.500.800-4 4 1 5.700-5-2.700-5 2.700 1-5.700-4-4 5.500-.800z',
  settings: 'M4 7h9M17 7h3M15 5v4M4 12h3M11 12h9M9 10v4M4 17h9M17 17h3M15 15v4',
  back: 'M14 6l-6 6 6 6',
  play: 'M8 5l11 7-11 7z',
  pause: 'M8 5v14M16 5v14',
  volume: 'M4 9v6h4l5 4V5L8 9zM16.500 9a4 4 0 010 6',
  muted: 'M4 9v6h4l5 4V5L8 9zM17 10l4 4M21 10l-4 4',
  fullscreen: 'M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5',
};

export type IconName = keyof typeof PATHS;

export const Icon = ({ name, filled }: { name: IconName; filled?: boolean }) => (
  <svg className="icon" viewBox="0 0 24 24" aria-hidden="true" fill={filled ? 'currentColor' : 'none'} stroke="currentColor" strokeWidth="1.8" strokeLinejoin="round" strokeLinecap="round">
    <path d={PATHS[name]} />
  </svg>
);

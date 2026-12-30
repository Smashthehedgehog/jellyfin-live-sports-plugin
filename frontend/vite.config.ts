import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react()],
  // Relative links let the same build work inside Jellyfin, behind a base URL, and in the standalone container.
  base: './',
  build: {
    // 2020 LG TVs run webOS 5, whose browser engine is Chromium 68.
    target: ['chrome68', 'safari13'],
    // Vite's preload helper needs Promise.allSettled, which Chromium 68 does not have.
    modulePreload: false,
    chunkSizeWarningLimit: 1200,
  },
  server: { proxy: { '/api': 'http://localhost:8080', '/Users': 'http://localhost:8096' } },
  test: { environment: 'jsdom', globals: true },
});

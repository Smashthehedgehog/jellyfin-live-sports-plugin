# Contributing

Bug reports, fixes and new sources are welcome.

- **Adding a source?** Follow [Add your own source](docs/adding-a-source.md). It has a complete example.
- **Changing anything else?** For a larger change, open an issue first so nobody's work is wasted.

## Before you open a pull request

```
dotnet test tests/backend
cd frontend && npm ci && npm test && npm run build
```

Changes to the TV remote or the Jellyfin tab should also pass `tests/integration/navigation.py`; see the README, "Build and test".
Say which devices you tried. Reports from real LG, Android TV, Fire TV, iPhone and Firefox setups are especially useful, because those have not
been tested.

## What will not be merged

- Sources that are not allowed to show the games, or that restream other broadcasters without permission.
- Anything that gets around logins, paywalls, DRM, ads or bot checks.
- Passwords, API keys, cookies, HAR files, or copyrighted logos and video.

Keep changes small and focused, and add a test for new behavior. Contributions are licensed under GPL-3.0, like the project.

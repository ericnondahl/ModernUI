# Notes for agents

How to build, run and test the mod is in [docs/DEVELOPING.md](docs/DEVELOPING.md).

## Quit the game when you're done testing

If you start the game (`scripts/dev.sh restart`, `scripts/smoke.sh`, `scripts/demo.sh`,
or Borea), run `scripts/dev.sh quit` once you've finished with it, before you hand back.
Also quit it if your work stops partway through.

A test game left running:

- sits always on top of the user's screen;
- keeps the display awake (`restart` runs `caffeinate` for as long as the game runs);
- uses the GPU;
- holds the mod's DLL, so the next build can't replace it.

Quit only the game you started. `dev.sh quit` stops the KSA process Borea recorded and
nothing else. Never quit the game with `pkill` or `killall`.

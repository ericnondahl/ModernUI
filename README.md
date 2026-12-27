# ModernUI

A complete, minimalist replacement for the flight HUD in [Kitten Space Agency](https://ksa.ahwoo.com).
It replaces every stock flight gauge, controls included, with a modern, minimal one: thin
lines and big numbers, no boxes or frames. It stays at the edges of the screen and folds
away when nothing needs you, so the game's visuals come first.

![ModernUI in flight](images/flight-v5.jpg)

![A kitten on the Moon beside its capsule, with Earth over the horizon](images/moon-eva-v2.jpg)

![A capsule in orbit around Saturn, the rings behind it](images/saturn-v2.jpg)

![Morning in Hellas Planitia on Mars](images/mars-v2.jpg)

| | |
|---|---|
| ![Ascent in CLEAN mode](images/clean.jpg) | ![Autopilot in orbit](images/autopilot-v2.jpg) |

## What's on screen

| Where | What |
|---|---|
| Bottom left | Speed and altitude rings (speed fills towards orbital speed; altitude towards the top of the atmosphere, then round heights); apoapsis and periapsis, time to each, warp to each |
| Bottom centre | A line-drawn navball with every marker; heading, pitch, roll and their rates; speed in the navball's frame; the frame (STAR SURF ORBT OVEL TGT BURN); COMMS, the signal home (LINK, RELAY or NO SIGNAL, and LOSING 5 minutes before it is lost; hover it for the station, relay or reason, what control is left, the command delay, and when the signal next changes), while the save's Require Signal rule is on |
| Bottom right | Delta-v, TWR, next stage; IGNITE, SHUTDOWN, STAGE, RCS (on EVA: DIRECT, VIEW, RCS, MANUAL, RATE); throttle, propellant and ELECTRICITY (battery) bars, each resource with how fast it is draining or filling (KG/S, W) |
| Top centre | T+ from liftoff, universal time, warp; a near crew deadline and BACK TO the vessel you switched from, only when they apply |
| Top left | Staging: each stage's delta-v, TWR, Isp, burn time, ATM/VAC, and what it fires (engines with their fuel, decouplers, parachutes; hover one to light its parts, and what a decoupler will drop in yellow). Drag an action to another stage, or a stage by its name to reorder; a long list scrolls. Crew as wireframe cats (they blink; they squint when unwell), doses, EVA and MOVE; electricity, life support, radiation; every vessel's next crew deadline |
| Top right | Autopilot: every mode, hold, target, thrust mode, profile and roll. When they apply: the next burn, the target, and in map view the burn editor |

![Staging: hover an action to see it on the rocket, drag it to another stage, drag a stage to reorder](images/staging.jpg)

![COMMS: a link home, no signal with the crew still flying, and no signal or control](images/comms.jpg)

Every control does what the stock button does, through the same game code, and is lit and
greyed by the same rules.

A part's window (click a part, then **Open Details**) and the menu a click on a part opens
are drawn in the HUD's style too: a black panel, the part's name in capitals, Barlow,
outlined buttons, and tank contents as thin bars like the propellant bars. What's in them
is the game's own, unchanged.

![A part's window and click menu in the HUD's style](images/part-window.jpg)

## Modes

Press **P** to cycle them, or pick one in **Mods → ModernUI → Mode** in the game's menu bar.

- **CLEAN**: the bare minimum. Rings, navball, throttle, propellant and electricity bars (without their rates), T+. No controls.
- **FLIGHT** (default): everything; staging, crew and autopilot are short headers that
  open on a click (closed, staging still shows what the next stage fires), and the burn and target cards appear only when they apply.
- **FULL**: everything, every panel open.

## Options

Everything is under **Mods → ModernUI** in the game's menu bar:

- **Enabled**: untick it to turn the HUD off (the stock gauges come back). F2, the game's
  hide-UI key, hides it too.
- **Mode**: CLEAN, FLIGHT or FULL (see above).
- **Colour**: the whole HUD in amber, orange, cyan, green or pink instead of white.
- **Scale**: the HUD's size, 70% to 150%. The game's interface and gauge scales don't
  change it. Sizes above 100% need a window wider than 16:9 (an ultrawide), so the bottom
  row still fits; on a 16:9 screen they are greyed out.
- **Hide stock gauges**: untick it to keep the stock gauges alongside the HUD.
- **Section icons**: the small icons before each section's label (speed, staging, crew,
  autopilot...).
- **Resource colours**: tick it to draw the propellant, electricity and tank bars in the game's colour for
  each resource (hydrogen blue, NTO red, MMH orange, electricity yellow...) instead of the HUD's colour.
- **Signal colours**: untick it to draw the COMMS light in the HUD's colour instead of green,
  yellow and red: a filled dot with a signal, a ring without one.
- **Style part windows**: untick it to have the part window and part menu drawn as the
  game draws them.

![The HUD in each colour: white, amber, orange, cyan, green, pink](images/colours-v2.jpg)

## Install

ModernUI is a code mod: it needs the [StarMap](https://github.com/StarMapLoader/StarMap)
mod loader.

**With [Borea](https://github.com/KSAModding/Borea)** (the community mod manager): find
ModernUI in Discover and install it. Borea installs StarMap for you.

**By hand:**

1. Download `ModernUI.zip` from the [latest release](../../releases/latest).
2. Unzip it into your mods folder, so that you have `mods/ModernUI/ModernUI.dll`:
   `Documents/My Games/Kitten Space Agency/mods/` (on Windows and Linux), or the `mods`
   folder of your Borea instance.
3. Enable it: add this to `manifest.toml` in the folder above `mods`, or enable it in Borea
   ("Not managed by Borea").
   ```toml
   [[mods]]
   id = "ModernUI"
   enabled = true
   ```
4. Start the game through StarMap (or Borea's Play). Starting the game directly skips the
   loader.

Your choices (mode, open panels) are saved in `ModernUI/settings.json` in the game's
profile folder, so updating the mod keeps them.

## Compatibility

- Built for KSA **2026.12.16.6121** with StarMap **0.5.4**. KSA is in pre-alpha and code
  mods reach into the game's internals, so a game update can break ModernUI until it is
  updated. If one does, ModernUI switches itself off and the stock HUD comes back; the
  Mods menu says so, and `logs/console.log` has the details (please report them).
- Tested on **Windows** and **macOS** (the [Mac port](https://github.com/renancamm/ksa-macos-port)).
  Linux is untested; reports are welcome.
- Other mods that replace or hide the stock HUD (CompactHUD, ReGUI) will overlap with it.

## Known limitations

- The game's own windows (Resource Groups, the map view panel) take clicks over the HUD
  where they overlap it.
- MOVE (moving a kitten to another seat) is untested on vessels with free seats.

## Development

See [docs/DEVELOPING.md](docs/DEVELOPING.md): how it works, building, and the dev tools
(a test bridge that drives the game for screenshots, a smoke test, the demo recorder).

## Credits and license

ModernUI is MIT-licensed (see [LICENSE](LICENSE)). It uses the
[Barlow](https://github.com/jpt/barlow) typeface (SIL Open Font License), follows
[KSA-ReGUI](https://github.com/wide-frog/KSA-ReGUI) for some flight values, and its
development tools adapt parts of the
[Kitten Space Agency Mac port](https://github.com/renancamm/ksa-macos-port); see
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

ModernUI is a fan-made mod, not affiliated with RocketWerkz. Kitten Space Agency is
developed by [RocketWerkz](https://www.rocketwerkz.com).

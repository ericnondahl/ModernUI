# Developing ModernUI

## How it works

- **Loader:** [StarMap](https://github.com/StarMapLoader/StarMap), the community code-mod
  loader. KSA has no official modding API yet. StarMap calls methods marked
  `[StarMapAfterGui]` every frame, after the game's own UI.
- **Drawing:** the game's UI is Dear ImGui, through RocketWerkz's
  [BRUTAL](https://github.com/ahwootech/BRUTAL) bindings (`Brutal.ImGuiApi`). Gauges are
  drawn on ImGui's background draw list (`PathArcTo`, `AddText`), with no window frames,
  so the game's menus and windows draw over them.
- **Data:** `Telemetry.cs` reads the flight's game state; its speed calculations follow
  [KSA-ReGUI](https://github.com/wide-frog/KSA-ReGUI)'s `FlightData.cs`. The values the
  stock gauges show are read where the game computes them (`Program`'s gauge update), and
  every control goes through the stock button's path (input buffers, `Vehicle.SetEnum`).
- **Layout:** `Canvas.cs` works in design units for a 1080-pixel-high screen and scales
  with the real height. A screen narrower than the bottom row (`Hud.MinWidth`, 1900 units:
  about 16:9) scales with its width instead, so a 4:3 or half-ultrawide window gets a
  smaller HUD rather than an overlapping one. The player's scale (Mods → ModernUI → Scale,
  `Settings.Scale`) multiplies that, but never past the width fit, so the bottom row
  always fits. The game runs ImGui with multiple viewports, so ImGui coordinates
  are the desktop's: the game window's top left is the main viewport's position, (0, 0)
  only when the game fills the primary monitor. `Canvas` adds it to every point (`Px`)
  and takes it off the mouse (`Units`); sizes go through `PxSize`. The Mac port always
  says (0, 0), so check windowed-mode placement with `/windowpos` (below). Text is measured and laid out a character at a time: tabular
  digits (numbers don't jitter), tracking for small capitals, caps centred vertically.
- **Stock gauges:** a Harmony prefix on `GaugeCanvas.OnDrawUi` skips their drawing while
  the HUD shows. Their enabled flags and saved HUD layouts are untouched.
- **Part window:** `PartWindow.cs` restyles the part window in flight (Open Details) and
  the click menu (Mods → ModernUI → Style part windows), and leaves what's in them
  to the game. While a part draws its window (a prefix and finalizer on
  `Part.OnDrawUi`), `ConsoleStyle`'s colours (its `*U32` properties, set by reflection) are
  ours, its widget style gets our colours and Barlow pushed on top, our title and close mark
  are drawn over its title bar, and `ImGuiHelper.ColoredFillBar`, `Draw2ColumnTextWidget`
  and `DrawCheckbox` (outside a table, the game's draws the box a line below its label) draw
  in the HUD's style. The click menu gets the same, with the popup's colours pushed before
  the game begins it, and a transpiler on `Part.OnDrawUi` that swaps the menu title's grey
  and mixed-case name for our ink and capitals (left alone if the code has changed). Nothing else uses our style: other windows stay stock. The finalizer puts the game's colours back even if the part's
  drawing throws.
- **Fonts:** Barlow (SIL OFL 1.1, `ModernUI/Assets/Fonts`), added to the game's font
  manager after each font rebuild, since the game only scans its own `Content` folder.
- **Game updates:** ModernUI patches and calls the game's internals, which a new build can
  rename or remove. `Failsafe.cs` keeps that from breaking the game: each Harmony patch
  class is applied on its own (a missing target loses only that patch); an error in the
  per-frame HUD that a game update causes (a missing method, field or type), even a
  failure to compile `Mod.Frame` against the new game, switches the HUD off for the
  session and brings the stock HUD back; any other error skips the frame (60 in a row
  switch it off); a patch whose own work throws stops doing it. The patches and the
  failsafe read `HudState`, which holds no game types, so they work even if `Hud` can't load. All of it goes to `logs/console.log` (`ModernUI:` lines), and the Mods
  menu says so. Code that touches the game from a patch goes in a separate
  `[MethodImpl(NoInlining)]` method called inside the `try`, so a missing member is caught.
- **Settings:** `ModernUI/settings.json` in the profile folder (the Borea instance's,
  or My Games/Kitten Space Agency), not the mod folder, which updates replace.
- **Build:** [KSAModTools](https://github.com/AMPW-german/KSAModTools) (the `tooling/`
  submodule) resolves the game's DLLs, writes `mod.toml` and copies the build into the
  game's mods folder. `Directory.Build.props` points it at the Mac app.

## Building

The project builds with the .NET 10 SDK against a local copy of the game and StarMap.
`tooling/` is a submodule ([KSAModTools](https://github.com/AMPW-german/KSAModTools)):
clone with `git clone --recursive`, or run `git submodule update --init`.

On Windows, KSAModTools finds the game in `C:/Program Files/Kitten Space Agency` and the
mods folder in `Documents/My Games/Kitten Space Agency/mods`; override them with the
`KSA_DIR` and `KSA_MODS_DIR` environment variables. `dotnet build -c Release` builds
`Release/ModernUI/` and copies it into the mods folder; `scripts/release.sh` makes the
release zip.

## Setup on a Mac (the Mac port and Borea)

1. Game: download the **Linux** build from https://ksa.ahwoo.com into `~/Downloads`, then
   run `./port.sh` in `~/ksa-macos-port` (the port's release zip, unzipped; keep it out of
   Downloads). That makes `~/Applications/Kitten Space Agency.app`.
2. Mod loader: install [Borea](https://github.com/KSAModding/Borea), create an instance,
   and install StarMap in it.
3. Paths: copy `Directory.Build.local.props.example` to `Directory.Build.local.props`
   and fill in the instance ID (a folder name under
   `~/Library/Application Support/Borea/Instances/`) and the StarMap version (under
   `.../Borea/Loaders/StarMap/`). The file is gitignored.
4. Build: `dotnet build -c Release`. The build copies the mod into the instance's `mods`
   folder.
5. The first time only, enable it: `/Applications/Borea.app/Contents/MacOS/borea enable ModernUI`.
6. Run it: `/Applications/Borea.app/Contents/MacOS/borea launch <instance name>`, or
   press Play in Borea. Starting the app directly skips StarMap.

Each start's log is in the instance's `logs/console.log`. Look for
`Loaded mod: ModernUI`. Quit the game before rebuilding, because the game keeps
the DLL loaded.

## Dev loop (DevBridge)

`DevBridge/` is a second mod, for development only. It runs an HTTP server on
`127.0.0.1:7878` inside the game, so scripts can drive it. Enable it only in a test
instance. `scripts/dev.sh` wraps it:

```sh
scripts/dev.sh restart                    # quit, build both mods, start the test instance (~5 s warm, ~1 min cold)
scripts/dev.sh flight 12000 800           # the start rocket to 12 km, climbing at 800 m/s
scripts/dev.sh flight 300000              # ...or into a 300 km orbit
KSA_VEHICLE=Hunter scripts/dev.sh flight  # new game, the Hunter on the pad (KSA_SITE, default "CCSFS LC-39A")
scripts/dev.sh shot hud                   # PNG of the next frame, UI included -> screenshots/hud-<time>.png
scripts/dev.sh gallery v3                 # the same four states every time: orbit, 45 km, 12 km, pad
scripts/dev.sh call status                # flight state, altitude, speed
scripts/smoke.sh                          # a real launch through the HUD's buttons: stage, ignite, climb, shutdown
scripts/burst.sh tumble 32                # 32 quick shots of the navball, tiled into one contact sheet
scripts/dev.sh call vehicles              # vehicles to launch (yours and the defaults)
scripts/dev.sh call click --data-urlencode button=STAGE   # click a HUD button through ImGui
scripts/dev.sh call drag --data-urlencode "from=STAGE 2 ITEM 0" --data-urlencode "to=STAGE 3 ROW"
                                          # drag one HUD control onto another (at=top|middle|bottom of it;
                                          # via=<id>&hold=<s> stops over a control on the way)
scripts/dev.sh call wheel --data-urlencode "button=STAGE 3 ROW" --data-urlencode dy=1   # mouse wheel over a control
scripts/dev.sh call hover --data-urlencode "button=STAGE 1 ITEM 1"   # hold the mouse over a control
scripts/dev.sh call point --data-urlencode x=268 --data-urlencode y=13 --data-urlencode click=1
                                          # click a point on screen (the game's menu bar: Mods); seconds=<s> holds it there
scripts/dev.sh call burn --data-urlencode dv=100          # a test burn at the next apoapsis
scripts/dev.sh call camera --data-urlencode mode=Map      # map view (Orbit: back to flight)
scripts/dev.sh call target --data-urlencode id=Gemini7    # set a target (empty id clears it)
scripts/dev.sh call key --data-urlencode name=P           # press a key through ImGui (P: next mode)
scripts/dev.sh call windowpos --data-urlencode x=300 --data-urlencode y=200
                                          # pretend the window is at (300, 200) on the desktop, as on
                                          # Windows in windowed mode: drawing and clicks (not drags); 0 0 undoes it
scripts/dev.sh call partwindow --data-urlencode part=3    # open a part's window (Open Details; menu=1: its click menu); no part: list them
scripts/dev.sh call fault --data-urlencode at=button   # make ModernUI throw once mid-frame (draw, button, glitch; reset: back on)
scripts/dev.sh console simspeed 10        # any game console command, with its log output
scripts/dev.sh call set --data-urlencode enum=FlightComputerAttitudeTrackTarget --data-urlencode value=Prograde
                                          # flight computer settings, as the stock buttons set them
```

**Hero shots:** the lighting comes from the clock. `KSA_TIME=<s>` starts the new game
(`flight` with `KSA_VEHICLE`) at that time: about 6700 s is dusk at the Cape, and an orbit
flown from there (`flight 220000`) reaches the sunset over the limb at about 7060 s. A
given start time gives the same frame every time. The commands below do it without the
console's log line showing on screen:

```sh
scripts/dev.sh call photo --data-urlencode menubar=0 --data-urlencode labels=0  # no menu bar, no place names
scripts/dev.sh call hud --data-urlencode color=Amber   # the HUD's colour for this run (not saved): the colours shot
scripts/dev.sh call simspeed --data-urlencode x=0     # pause to set up a shot (x=1 again to shoot:
                                                      # paused, the game shows "Simulation paused")
scripts/dev.sh call orbitcam --data-urlencode az=3.95 --data-urlencode el=-0.12 --data-urlencode dist=2.4
                                          # the camera around the vehicle: radians, and distancePower
                                          # (zoom eases in over a few running frames); fov=<deg>
                                          # narrows the lens (default 50). On a surface, dist is
                                          # roughly metres: 8-20, not 2-3
scripts/dev.sh call land --data-urlencode body=Luna --data-urlencode lat=-64 --data-urlencode lon=-51.5
                                          # the controlled vehicle on another body's surface
scripts/dev.sh call spot --data-urlencode body=Luna --data-urlencode lat=-64 --data-urlencode sunel=6 --data-urlencode look=Earth
                                          # where on that latitude the sun stands 6° high, and how
                                          # high Earth stands there: pick a spot for /land
scripts/dev.sh call orbit --data-urlencode body=Saturn --data-urlencode alt=300000000 --data-urlencode lat=-25 --data-urlencode phase=35
                                          # a circular orbit round any body; phase: degrees from
                                          # the point under the sun; lat: above or below the rings
```

The game ships one rocket (`Rocket`; `Gemini7` is the same design) and EVA kittens
(`Hunter`, `Banjo`, `Polaris`). For other shapes, stage the rocket down in orbit (STAGE,
then SHUTDOWN, until `nextStage` is 4: the capsule alone; `scripts/photo.sh capsule <t>`
does it). A kitten steps out with the
HUD's `EVA Test Kitten 1` button; a `/land` a few metres from the capsule
(lat ± 0.00005°) puts it on its feet beside it. Moon shots: an Earth that isn't a thin
crescent needs a start time near new moon (`KSA_TIME=1354400`).

A 1600x900 window (`KSA_WINDOW=1600x900 scripts/dev.sh restart`) gives 3200x1784 shots;
crop to 3172x1784 for 16:9.

`scripts/photo.sh` wraps the steps above: `clean` (no menu bar or labels), `mode Flight`,
`advance <t>` (run the clock to t, then pause), `shoot <name>` (a screenshot without the
"paused" overlay), `sweep` (several camera angles and a contact sheet to choose from),
`capsule <t>`, and `export <png> <jpg>` (the 16:9 crop at 2560x1440). Run it with no
arguments for the details. For example, a Saturn shot:

```sh
KSA_WINDOW=1600x900 scripts/dev.sh restart
scripts/photo.sh capsule 80000
scripts/dev.sh call orbit --data-urlencode body=Saturn --data-urlencode alt=300000000 --data-urlencode lat=-25 --data-urlencode phase=35
FOV=40 scripts/photo.sh sweep saturn 3 "- 0.5 0.1 2" "- 2.4 -0.2 2.2" "- 4 0.3 2.6"
scripts/photo.sh export screenshots/saturn-1-<time>.png images/saturn-v2.jpg
scripts/dev.sh quit
```

- **Screenshots** use the Mac port's driver (`ksaMtlScreenshot`): the frame as presented,
  HUD included. Each one gets a new file name. Takes about 0.2 s.
- **World commands** (`newgame`, `launch`, `fly`) are adapted from the port's benchmark
  (MIT). They run on the game's thread, after `Program.OnFrame`.
- **Console** runs the game's own console commands (`[TerminalAction]`s: `simspeed`,
  `refill`, `control`, `loadvehicle`, `exit`, ...) and returns what they logged.
- **The test instance's settings**, which `restart` sets: a half-size, always-on-top window
  at the bottom right of the main screen; no CONFIGURATION screen, changelog or update
  check at start, so the game goes straight to its start situation (a Testing game, a
  rocket in orbit). Your own game's settings don't change.
- **Why the window:** macOS gives a window nobody can see almost no frames, so a
  full-screen game in another Space stalls, and so does a game behind a **locked screen
  or a sleeping display**. `restart` keeps the display awake while the game runs.

**Demo video:** `scripts/demo.sh` flies a mission through the HUD (pad, liftoff, ascent in
CLEAN mode, upper atmosphere, orbit with the autopilot, a burn planned in map view, a
target, an EVA), records each phase from the screen (ffmpeg, avfoundation) with title
cards between them, and writes `demo/ModernUI-demo.mp4` (1080p30). It needs Screen
Recording permission and the screen unlocked; keep the mouse off the game window.

**Staging video:** `scripts/staging-demo.sh` records the staging list the same way: the
chips and hover on the pad, fuel draining after liftoff, an action dragged to another
stage and a stage reordered in flight. It writes `demo/ModernUI-staging.mp4`.

**Navball test:** set `"DebugNavballTumble": true` in the profile's
`ModernUI/settings.json` and restart: the navball turns through every orientation
over time, so `scripts/burst.sh` covers hundreds of attitudes in a few seconds.

## Testing a new game build

KSA is in pre-alpha, and each build can rename or move what ModernUI reads. For each new
build (a daily scheduled check reports one):

1. **Get it running:** download the Linux build from https://ksa.ahwoo.com into
   `~/Downloads`; run `./port.sh --update` in `~/ksa-macos-port` (once a port release
   names the build). Then `scripts/dev.sh restart` must build and start cleanly.
2. **What changed:** each build ships its changelog (the text posted in the Discord
   `#version-history` channel) as `Content/Versions/v<year>.<month>.X.<build>.json`, with
   one entry per commit. Read it from the tarball, or the same path under
   `~/Applications/"Kitten Space Agency.app"/Contents/Resources/` once installed:

   ```sh
   tar -xzOf ~/Downloads/ksa_linux_v<version>.tar.gz './Content/Versions/v*.<build>.json' \
     | python3 -I -c "import json,sys; [print(c['rev'], l) for c in json.load(sys.stdin)['commits'] for l in c['lines']]"
   ```

   Each file covers only its own build, so read one per build since the last tested one.
   Look for anything ModernUI reads or draws over: UI and ImGui, the HUD, gauges, the
   navball, staging and sequences, parts and modules, input, and modding.
3. **The failsafe:** `logs/console.log` should have no `ModernUI:` failsafe lines (a
   missing patch target, the HUD switched off).
4. **A flight:** `scripts/smoke.sh` (stage, ignite, climb, shutdown through the HUD), and
   `scripts/dev.sh gallery <build>` to compare the screens with the last build's.
5. **Staging parts:** the staging chips come from the game's part data, which changes as
   parts are added.
   - Run `scripts/staged-parts.py | diff docs/staged-parts.txt -`. Every difference is a part
     added, removed or changed. Check that each one's chips and caption name make sense.
     A `?` is a stageable part with no icon: add it in `Staging.cs` (`KindOf`, `DrawIcon`).
     Then save the new list over `docs/staged-parts.txt`.
   - Whether the game has a new kind of stageable module: today they are
     `EngineController`, `Decoupler`, `ParachuteDeploy` and `ParachuteCut`. List them with
     `DOTNET_ROOT=~/.dotnet ilspycmd ~/Applications/"Kitten Space Agency.app"/Contents/Resources/KSA.dll | grep -E "class \w+ .*\bISequenced\b"`
     (about a minute). A new one needs an icon in `Staging.cs` and its part-data element in
     `scripts/staged-parts.py`.
   - If the build changes the stock staging panel (`KSA.SequenceList`): `Staging.cs`
     mirrors its `BuildSequenceActions`, `GetActionIcon` and drag operations
     (`InputEvents.SequenceOp`); compare them. `scripts/staging-demo.sh` shows staging
     working end to end.
6. **Our versions:** update the "Built for KSA" line in the README, the version in
   `docs/publishing/forum-post.md`, and `game_min` in `docs/publishing/ModernUI.toml`.

## References

- KSA Modding Wiki: https://modding.kittenspaceagency.wiki/
- ImGui Editor (design windows in a browser, get StarMap C#):
  https://safeshows.github.io/imgui-editor/

# Draft: forums update for 0.6.0

A reply in the ModernUI thread (Mod Releases). Upload `images/flight-v4.jpg` into the post.

Then edit the first post so it stays current: the title (ModernUI 0.6.0 – a
minimalist replacement for the flight HUD), Version: 0.6.0, and "power" in the crew line
becomes "electricity".

---

ModernUI 0.6.0 is out.

Resource rates, from player feedback. Each bar at the bottom right now shows how fast
it is draining or filling, just before its percentage: KG/S for propellants, W for
electricity. The game doesn't report flows, so the HUD measures each amount's change over
the last second. Rates hold steady in time warp, freeze while paused, and staging or
docking doesn't read as a drain. CLEAN mode hides them.

An ELECTRICITY bar. A craft with batteries gets a bar for them under the propellants
(yellow with Resource colours on). The crew card's POWER reading is now ELECTRICITY to
match, the game's own name for it.

[flight-v4.jpg]

Download: https://github.com/ericnondahl/ModernUI/releases/tag/v0.6.0, or update in Borea.
Built for KSA 2026.11.25.5949, StarMap 0.5.4 or later.

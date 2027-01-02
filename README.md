# Gold Fever — Android

The mining game from `..\GoldFever` (the C#/WPF desktop build) running on a phone. It is the same
game: the same fifteen sprite sheets (and the two loose decoration pictures, the hitched horses and
the covered wagon), the same 180 × 544 tile mine, the same day cycle, the same
balance numbers, and — for most of the code — the same source files.

## What runs on the phone

* **The full simulation.** Walking, crawling, jumping, swimming and climbing; the pickaxe with its
  per-depth hardness; ore, gems and the twelve epic treasures; the backpack with its stacking rules;
  boulders that wiggle and fall; TNT with its fuse and blast radius; water that pours, levels out,
  runs straight down a ladder and drowns the careless; the lantern, the oil and the breath meter;
  ladders that settle, planks that
  carry you, pumps that drain, elevator shafts with a rideable cage; roof rock that creaks and comes
  down once a working is wider than it can arch over, and the timber posts that hold it up; the
  trading post, the shelter, the day cycle, the three save slots and the fog-of-war map.
* **Weather and the day.** The clock runs a full twenty-four hours: the sky palette turns over from
  dawn to day to dusk to night, the sun and the moon cross it, the stars come out, and after dark the
  open claim itself goes dim so the lantern lights the ground round the miner. Over that, the sky
  rolls through four kinds of weather in three-hour blocks — clear, overcast, rain and storm — with
  cloud drifting across it, rain streaking past and bursting on the grass, and lightning flashing
  with a roll of thunder. **Rain falls into the mine:** what lands on the open claim runs off the
  grass and pours in at every hole left in the surface — the starter shaft and anything dug down
  from above — and the ordinary water simulation carries it down the shaft and levels it out on the
  cavern floor below, so a storm left unroofed floods the workings from the top down.
* **The same renderer.** Sky, ridges, prairie, camp props, homesteads, storefront, shelter tiers,
  mine head, tiles, water shelves and waves, the lantern's fall-off into blackness, explosions,
  particles, the miner's animation clips and the build wheel are all painted by the desktop code,
  unchanged (see *How the port works*).
* **Touch controls** (below) instead of keyboard, mouse and gamepad.
* **Synthesized sound** — the desktop's sound bank is mixed into an Android `AudioTrack`, and the
  pickaxe tells by ear what it went into: soft ground thuds, stone chips, timber knocks, an ore vein
  rings (coal low, gold high) and a gem chimes — with soil collapsing, timber cracking and gems
  shattering when the cell finally breaks.
* **Haptic feedback** — the heavy moments are felt as well as heard, on the phone's vibration motor:
  a boulder that has started to give way ticks a warning, a boulder hitting the floor thuds, the
  pickaxe ringing off a hard boulder is a sharp double knock, a long fall lands with a deep bump and
  a stick of TNT is the hardest pulse the motor has. How hard the phone buzzes follows the cue's own
  gain, so the same events are a jolt under the miner's feet and a lighter thump from the far side
  of the screen — see *Haptics* below. The pause card carries a **VIB ON/OFF** switch beside the
  sound one.
* **Saves in private app storage**, with the same gzip format and the same three-slot panel.

## How the port works

The desktop game is written against a small slice of WPF — `Point`, `Rect`, `Color`, brushes,
gradients, geometries, `BitmapSource`, `FormattedText` and `DrawingContext`. Android does not have
those namespaces, so this project adds **a mini-WPF layer over `Android.Graphics`**
(`Platform/WpfBase.cs`, `Platform/WpfImages.cs`, `Platform/WpfDrawing.cs`): every brush becomes an
Android `Paint`, every gradient a `Shader`, every `DrawingContext` call a `Canvas` call, and every
`BitmapSource` a lazily created `Bitmap`.

With that in place the game's own files compile and run as they are:

| shared verbatim with `..\GoldFever` | purpose |
| --- | --- |
| `World/World.cs`, `Tiles.cs`, `Items.cs`, `Catalog.cs`, `WaterFlow.cs` | the mine, its tiles, the loot catalogue, inventory and water |
| `Gameplay/Game.*.cs`, `Miner.cs`, `Effects.cs` | the whole simulation |
| `Core/C.cs`, `AnimClip.cs`, `AtlasData.cs` | tuning constants, animation clips, the sprite atlas data |
| `Rendering/WorldArt.cs`, `WorldView.Sky/Props/Entities/Buildings/Elevators/PostFx/Palette`, `Minimap.cs` | the renderer |

Five files differ from the desktop build, each for a phone-shaped reason:

| file | change |
| --- | --- |
| `Rendering/WorldView.cs` | rewritten: the WPF `FrameworkElement`, its mouse handling and its `OnRender` become a plain viewport plus the on-screen joystick, driven by the Android view |
| `Rendering/WorldView.Render.cs` | `OnRender` is a normal method instead of an override, and it calls the weather pass (`DrawWeatherSky`, `DrawWeather`, `DrawWeatherOverlay`) |
| `Rendering/WorldView.PostFx.cs` | the lantern's darkness also carries the night (and the gloom of thick cloud) over the open claim — see *Weather and the day* below |
| `Rendering/WorldView.Palette.cs` | the night curve comes from `World/DayCycle.cs`, so the sky, the ground light and the HUD share one clock |
| `Core/GameFont.cs` | the WPF-control builder (`CreateText`) is dropped; the HUD draws the gold glyphs straight onto the canvas |
| `Core/SpriteAtlas.cs` | the sheet-name map is private here (the desktop's asset viewer lists the sheets by name), and after the atlas is built the sheets' pixel buffers are released (except sheet 3, which the gold font samples), because a phone heap is much smaller |
| `Gameplay/SaveGame.cs` | the save folder defaults to the app's private storage |

The weather is new in this build and not yet mirrored into `..\GoldFever`:

| file | purpose |
| --- | --- |
| `World/DayCycle.cs` | the 24-hour clock: `NightFactor`, `Phase` (Dawn / Day / Dusk / Night) |
| `World/Weather.cs` | the weather model (a pure function of seed, day and clock), its tuning constants, and what counts as a hole the rain can get in through |
| `Gameplay/Game.Weather.cs` | mirrors the sky onto the game and pours the rain into the mine; lightning and thunder |
| `Rendering/WorldView.Weather.cs` | the cloud deck and sky veil, the rain and the splashes, the lightning flash |
| `Audio/SfxCue.cs`, `Audio/SoundBank.cs` | one new cue, `Thunder`, appended to the bank |

Three files differ only in the brush plumbing: the phone's mini-WPF can move a frozen
`RadialGradientBrush` onto a light with `MoveTo`, so the lantern, the sky, the vignette, the glows
and the artifact halos are pooled here where the desktop builds a fresh brush per light per frame.
`Core/C.cs` also keys its shared-brush cache with `Color.ToArgb()`, which only the mini-WPF colour
has. The camp layout, the two decoration sheets, the surface props and the material sound cues are
shared with the desktop build verbatim.

Everything Android-specific is new code:

| file | purpose |
| --- | --- |
| `Platform/*.cs` | the mini-WPF layer, and `AppStorage` (unpacks the artwork into app storage on first run) |
| `Platform/Haptics.cs` | the vibration motor: `HapticCue` patterns over `Vibrator` / `VibratorManager` |
| `Input/TouchInput.cs` | touch controls → `InputState` (the struct the game already consumes) |
| `Input/ControlsSettings.cs` | the handedness preference (left-handed controls), kept with the other settings |
| `GameView.cs` | the `View`: frame loop, `Canvas`, multi-touch |
| `GoldFeverGame*.cs` | the game host: HUD, action buttons, title screen, pause, help, death card, trading post, shelter, save slots |
| `Audio/AudioEngine.cs` | the mixer, over `AudioTrack` instead of `winmm` |

## Haptics

The simulation knows nothing about the motor, exactly as it knows nothing about the sound card: it
raises a cue with a gain and the host decides what to do with it. `GoldFeverGame.OnGameSound` hands
every cue to the mixer and feels the heavy ones:

| cue | felt as | when |
| --- | --- | --- |
| `Rumble` | `HapticCue.BoulderRumble` | a boulder has started to give way, within about twelve tiles of the camera |
| `BoulderLand` | `HapticCue.BoulderLand` | a boulder hit the floor, within about sixteen tiles |
| `PickClang` | `HapticCue.PickClang` | the pick rang off a `BoulderHard` it cannot bite — always, it happens in the miner's hands |
| `Land` | `HapticCue.HardLanding` | a fall of about three tiles or more; a hop down a tile raises neither the sound nor a buzz |
| `Explosion` | `HapticCue.Explosion` | TNT, within about thirteen tiles |
| `CaveCreak` | `HapticCue.BoulderRumble` | a roof that has started to give way, within about twenty tiles |
| `CaveIn` | `HapticCue.CaveIn` | a roof coming down, within about sixteen tiles |

The strength comes from the cue's own gain, which already carries how near the camera the thing was
(and, for a landing, how fast the miner hit the floor), so a boulder coming down beside him is a jolt
and one across the screen is a lighter thump. `HapticEngine` turns a strength into a pulse pattern
(on/off durations plus an amplitude per pulse), keeps the same cue from retriggering faster than its
minimum gap — a hail of falling boulders reads as a rumble, not a buzz — and is a no-op on a phone
with no motor or no `VIBRATE` permission, so the game never depends on the feedback being there. The
switch is kept with the sound settings in `files/settings/sound.json`.

## Controls

| Touch | Action |
| --- | --- |
| Left thumbstick | walk · climb ladders (release to hang on) · push down on solid ground to crawl · swim |
| **DIG** (hold) | swing the pick; the stick aims it — up = ceiling, down = floor, sideways = wall, neutral = the cell in front |
| **JUMP** | jump · hold to swim upward · tap to hop off a ladder |
| **Gold prompt** | the gold button over the thumb names what is in reach — *Rest at the shelter*, *Enter the trading post* — and a tap on it does that |
| **USE** (hold) | open the item wheel, slide the stick to choose (ladder, ceiling support, plank, elevator shaft, TNT, hand pump, lamp oil, bread roll), release to use — a roll is eaten (+40 energy), a bottle of oil tops the lantern up, everything else is placed |
| **II** | pause: save, load, help, sound on/off, vibration on/off, left-handed switch, volume, quit to title |
| Trading post | drag the list up or down to scroll · tap BUY / SELL to trade |
| Back gesture | pause first, then leave the game |

**Left-handed play.** The pause card carries a **RIGHT-HANDED / LEFT-HANDED** switch that mirrors the
whole thumb layout into the other corner: the stick moves to the bottom-right and DIG, JUMP and USE
to the bottom-left, at the same distances in from the edges, and the stick is let go of as it moves
so the layout never changes under a finger that is still holding it. The choice belongs to the player
rather than the shift, so it is kept in `files/settings/controls.json` and survives a restart, and it
can be flipped at any time — the running shift does not care.

The HUD carries the health, energy and lamp-oil bars, the breath meter (only when his head is under
water), day, clock and the sky, depth and best dig, cash, the backpack strip, the fog-of-war map and
the gold prompt, which is a button as well as a label: it names whatever the miner is standing by.


## Cave-ins and timber

**What holds a roof up.** Rock arches over a working up to `C.RoofSafeSpan` tiles wide (six). A
*roof cell* is solid rock with open ground directly underneath it — open air, a pool or the rungs of a
ladder — and timber is not roof rock: a post carries the ceiling, it is not part of the span. A *span*
is a row of loose roof cells: the run of them either side of a tile, up to the first wall, the first
post and the first step in the ceiling. A span wider than `C.RoofSafeSpan` is unstable, and the only
thing that holds it is a **timber post** in the column under it, within `C.RoofPostReach` rows of the
ceiling (three — a post standing on the floor of a two or three tile high working reaches the rock
above it). A post breaks the span in two at its own column, so a working is held by a post every six
tiles or so (`World/Roofs.cs`).

**When it comes down.** Rock never falls on its own: a roof has to be *undermined* first, which is to
say the miner digs out (or blows out) the cell the roof was resting on — `BreakCell` and `Explode`
both hand the cell they have just opened to `DisturbRoof`. The rock directly above that cell is the
ceiling that has just been loosened; if the span it belongs to is wider than the safe width and no
post is carrying it, it **creaks** for `C.CaveInWarnTime` seconds (2.4). That is the whole warning:
the rock trembles harder as its time runs out, dust trickles out of the ceiling, the mine groans
(`SfxCue.CaveCreak`) and the toast says *The roof is giving way — prop it with timber!* (or *— run!*
when the pack holds no timber at all). A miner who steps out from under it, or who drives a timber post
in under the sagging rock — or who simply cuts the sagging rock itself out of the span, which shortens
it — keeps his roof: the creak stops, the toast says *The timber takes the weight — the roof holds*,
and nothing falls. The timber that does it is the same **Ceiling Support** the build wheel has always
carried.

**The fall.** If he does neither, the columns of the span let go `C.CaveInStagger` seconds apart,
working outwards from the cell that was undermined: the rock drops to the floor of the working and
lies there as rubble — the same ground it was, so it has to be dug out again — while the rock that
was above it becomes the new, taller ceiling. Whoever is standing in a column that drops takes
`C.CaveInDamage` (16) off his health — twice over if he straddles two of them — and is knocked up
onto the rubble instead of being left standing inside it. A seam (ore, a gem, an artifact) that was
part of the roof comes down with it and lands as loot on the pile. A span wider than the sag itself
(a pre-generated cavern roof that a tunnel has just broken into) drops only the
`C.CaveInReach` tiles (four) either side of the undermined cell: the fall is local to the working.

**What that means underground.** A tunnel driven more than six tiles needs a post; a cavern widened
past six tiles starts to creak on the next swing; cutting ore out of a ceiling brings the rock over it
down; a shaft sunk straight down never creaks (its roof is one tile wide), and the floor of a tall
cavern is safe to dig because it was holding nothing up. The starter cavern's roof is five tiles
either side of the shaft, so it is stable as it stands and the first creak is one the miner causes
himself. The stock constants are at the top of `Core/C.cs` (`RoofSafeSpan`, `RoofPostReach`,
`CaveInReach`, `CaveInWarnTime`, `CaveInStagger`, `CaveInDamage`); a creak belongs to the moment, like
a boulder's wiggle, and is not written to a save.

The cave-in is new in this build and not yet mirrored into `..\GoldFever`:

| file | purpose |
| --- | --- |
| `World/Roofs.cs` | the roof geometry: roof cells, timber support, ceiling over a cell, span of a roof |
| `Gameplay/Game.CaveIn.cs` | the creak, the fall, the rubble and what it does to the miner |
| `Audio/SfxCue.cs`, `Audio/SoundBank.cs` | two new cues, `CaveCreak` and `CaveIn`, appended to the bank |
| `Platform/Haptics.cs` | `HapticCue.CaveIn` — the longest, heaviest buzz short of TNT |

Hooks in the shared files: `Game.Digging.cs` (`BreakCell`) and `Game.Tnt.cs` (`Explode`) report the
cells they open, `Game.Update.cs` runs `UpdateCaveIns` and `Game.cs` / `Game.Save.cs` clear the creak
state with the boulder wiggles, `Rendering/WorldArt.cs` shakes the rock that is creaking, and
`World/Items.cs` spells out the safe width on the Ceiling Support's label. Placing a post needs no new
hook: it is the same **Ceiling Support** `Game.Actions.TryPlaceTimber` has always placed, and the
creak is let go of by itself on the frame the rock above it is carried.


## Weather and the day

**The day.** `World/DayCycle.cs` owns the clock. Night falls between 04:36 and 06:36 and comes on
again from 18:12 to 20:24, and the HUD reads the phase from it (`Day 3 · 21:40 · Night · Rain`). The
sky palette, the sun and moon and the stars already followed that curve; what is new is that the
*ground* does too: `WorldView.DrawLighting` now carries the night as a veil over the open claim —
and the gloom of thick cloud with it in daylight — easing off over the first few tiles of depth, and
the lantern's pool is cut out of that veil exactly as it is cut out of the dark of the mine, so a
lamp carried about at night lights the grass round the miner.

**The weather.** Nothing about the sky is saved: `World.Weather.Sample(seed, day, clockMinutes)` is a
pure function like the shape of the mine, so a slot, a reload and the same day lived twice all see
the same weather, and the sky can never drift out of step with the clock on the HUD. The clock is cut
into three-hour blocks (two minutes of play); each block rolls clear, overcast, rain or storm from the
shift's seed, and the first half hour of a block blends the cloud cover and the rain over from the
block before, so a shower rolls in across twenty seconds instead of snapping on.

**Rain falls into the mine.** What lands on the open claim runs off the grass and into every hole the
miner has left in the surface — the ladder row of the starter shaft, and any cell dug out of the
grass row — and `Game.UpdateWeather` pours it in at the top of that column. From there the ordinary
`WaterFlow` simulation does the rest: it drops down the shaft, runs through the ladder rungs and
levels out along the cavern floor below. A storm is two minutes long and pours about forty tiles of
water down one open column, enough to fill the starter shaft and cave it in solid; a shower is about
two thirds of that. The ways out are the ones the mine already has — dig a channel for it to run
into, roof the mouth with a bridge plank, or put the pump down there. The constants live at the top
of `World/Weather.cs` (`BlockMinutes`, `BlendMinutes`, `RainTilesPerSecond`, `NightSurfaceDim`,
`CloudGloom`).

**On the screen.** `WorldView.Weather.cs` lays a grey veil over the sky (hiding sun, moon and stars
behind the cloud), drifts a deck of soft clouds east across the whole width of the claim, draws the
rain as slanted streaks over the open sky, down every column that is open to the sky (so the storm can
be seen pouring into the shaft) and as a spray of little rings bursting on solid ground, and throws a
blue-white flash across the whole screen when a storm lets a bolt go — with a synthesized roll of
thunder (`SfxCue.Thunder`) that is dulled and pitched down with depth.


## Build

Requirements:

* .NET SDK **10** with the **android** workload (`dotnet workload list` should show `android`)
* JDK 17
* Android SDK with platform 36 (`ANDROID_HOME` set)

```
dotnet build -c Debug
```

The APK lands in `bin/Debug/net10.0-android/com.goldfever.mobile-Signed.apk`
(`EmbedAssembliesIntoApk` is on, so it installs standalone — no fast-deployment push needed):

```
adb install -r bin/Debug/net10.0-android/com.goldfever.mobile-Signed.apk
adb shell am start -n com.goldfever.mobile/crc642ca597a06981584e.MainActivity
```

`tools/Capture.ps1 -Name shot` grabs a screenshot from the connected device into `out/`.

**Minimum Android 8.0 (API 26)**, landscape, full-screen immersive.

> On the machine this port was written on, the *machine-wide* Android workload was inconsistent
> (manifests at 36.1.118, packs at 36.1.69), so the build uses a user-local SDK at
> `C:\projects\AI\.dotnet10` (`dotnet-install.ps1`, then `dotnet workload install android`);
> `global.json` pins 10.0.405. With a healthy workload installed system-wide, plain `dotnet build`
> from any SDK 10 install works, and `global.json` can go.

## Notes

* The artwork lives in `Assets/` (copied from `..\GoldFever\assets`) and is packed into the APK. On
  the first launch it is unpacked into the app's files folder, because the atlas loader wants real
  files; bump `AppStorage.AssetVersion` after changing a sheet to force a re-unpack.
* `Assets/Horses.jpeg` and `Assets/Wagon.jpeg` are single pictures rather than sprite strips, so the
  atlas reads them as sheets 16 and 17 with one region each (`deco_horses`, `deco_wagon`): the
  covered wagon is parked on the far left of the claim, out on the ten tiles of prairie the camp's
  slide left empty (the camp, the mine head, the homesteads and every Sheet14 set-piece stand ten
  tiles further east — see `Core/C.cs`), its tailgate lantern
  throwing the same warm, flickering light as the camp fire, and the hitched horses stand on the
  claim beside the far homestead. They are scenery only — nothing to knock on, no label. Both the
  regions and the slide are shared with `..\GoldFever` now, as are the material cues below.
* A shift saved before that slide carries the old shaft and the old camp in its mine, so it no
  longer matches the world this build generates: drop those saves (`adb shell pm clear
  com.goldfever.mobile`, or uninstall the app) rather than carry them over.
* Saves and sound settings live in the app's private storage (`files/GoldFever/saves`,
  `files/settings/sound.json`, `files/settings/controls.json`), so uninstalling removes them.
* A new shift opens with two bread rolls and five ladders in the pack: the first shaft is dug
  straight down, and climbing back out of it should not cost a trip to the trading post.
* The slots card only offers SAVE while the shift has moved on since its slot was written (something
  dug, bought or sold, or simply time spent back in the world). Tapping it writes the slot, the
  button gives way to a green **SAVED** chip and the card's day, clock, cash, depth and pack are read
  back from the fresh save; go and play again and the button returns.
* Once a shift has been written to a slot, the sleep does the saving: sleeping at the shelter — and
  waking up after a bad day — writes that slot again, so the card always holds the morning the miner
  wakes up to, and the toast says which slot was written (`Day 4 — rested and ready · saved to slot
  1`). A shift that has never been saved has no slot to keep up to date, so sleeping writes nothing
  until the player saves it once; a failed write says so (`Autosave failed: …`) rather than being
  swallowed.
* The desktop build's developer aids (test cash, level inspector, asset viewer, self tests) are not
  part of the phone build; the `--shot` capture flags are replaced by `tools/Capture.ps1`.
* A swing that comes down on open air costs nothing: the pick's energy is only spent when the bit
  lands on rock (a hopeless clang off a hard boulder costs a fraction of a bite). The coarse-aim
  retarget is kept for a miner who is not steering the pick at all — once the stick pushes a
  direction the swing goes where it was aimed, so a miss is a free whiff instead of a swing paid for
  on the cell beside it.
* The trading post stocks elevator shafts once the miner has worked 500 ft down (100 tiles); a
  placed shaft sinks 250 ft of open shaft from where it is dropped.
* `Audio/SfxCue.cs`, `Audio/SoundBank.cs` and `Gameplay/Game.Digging.cs` carry the material cues
  (`PickDirt`, `PickWood`, `PickOre`, `PickGem`, `PickWhiff`, `DirtBreak`, `WoodBreak`, `GemBreak`);
  both builds share them verbatim. The desktop's mixer keeps its own per-cue gaps, which mirror the
  ones here. The rest of the simulation is still shared verbatim.

| `Audio/SoundBank.cs`, `SfxCue.cs` | the synthesized sound effects |

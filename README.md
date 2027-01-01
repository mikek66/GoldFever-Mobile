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
  carry you, pumps that drain, elevator shafts with a rideable cage; the trading post, the shelter,
  the day cycle, the three save slots and the fog-of-war map.
* **The same renderer.** Sky, ridges, prairie, camp props, homesteads, storefront, shelter tiers,
  mine head, tiles, water shelves and waves, the lantern's fall-off into blackness, explosions,
  particles, the miner's animation clips and the build wheel are all painted by the desktop code,
  unchanged (see *How the port works*).
* **Touch controls** (below) instead of keyboard, mouse and gamepad.
* **Synthesized sound** — the desktop's sound bank is mixed into an Android `AudioTrack`, and the
  pickaxe tells by ear what it went into: soft ground thuds, stone chips, timber knocks, an ore vein
  rings (coal low, gold high) and a gem chimes — with soil collapsing, timber cracking and gems
  shattering when the cell finally breaks.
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
| `Rendering/WorldView.Render.cs` | `OnRender` is a normal method instead of an override |
| `Core/GameFont.cs` | the WPF-control builder (`CreateText`) is dropped; the HUD draws the gold glyphs straight onto the canvas |
| `Core/SpriteAtlas.cs` | the sheet-name map is private here (the desktop's asset viewer lists the sheets by name), and after the atlas is built the sheets' pixel buffers are released (except sheet 3, which the gold font samples), because a phone heap is much smaller |
| `Gameplay/SaveGame.cs` | the save folder defaults to the app's private storage |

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
| `Input/TouchInput.cs` | touch controls → `InputState` (the struct the game already consumes) |
| `GameView.cs` | the `View`: frame loop, `Canvas`, multi-touch |
| `GoldFeverGame*.cs` | the game host: HUD, action buttons, title screen, pause, help, death card, trading post, shelter, save slots |
| `Audio/AudioEngine.cs` | the mixer, over `AudioTrack` instead of `winmm` |

## Controls

| Touch | Action |
| --- | --- |
| Left thumbstick | walk · climb ladders (release to hang on) · push down on solid ground to crawl · swim |
| **DIG** (hold) | swing the pick; the stick aims it — up = ceiling, down = floor, sideways = wall, neutral = the cell in front |
| **JUMP** | jump · hold to swim upward · tap to hop off a ladder |
| **Gold prompt** | the gold button over the thumb names what is in reach — *Rest at the shelter*, *Enter the trading post* — and a tap on it does that |
| **USE** (hold) | open the item wheel, slide the stick to choose (ladder, ceiling support, plank, elevator shaft, TNT, hand pump, lamp oil, bread roll), release to use — a roll is eaten (+40 energy), a bottle of oil tops the lantern up, everything else is placed |
| **II** | pause: save, load, help, sound on/off, volume, quit to title |
| Trading post | drag the list up or down to scroll · tap BUY / SELL to trade |
| Back gesture | pause first, then leave the game |

The HUD carries the health, energy and lamp-oil bars, the breath meter (only when his head is under
water), day and clock, depth and best dig, cash, the backpack strip, the fog-of-war map and the gold
prompt, which is a button as well as a label: it names whatever the miner is standing by.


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
  `files/settings/sound.json`), so uninstalling removes them.
* A new shift opens with two bread rolls and five ladders in the pack: the first shaft is dug
  straight down, and climbing back out of it should not cost a trip to the trading post.
* The slots card only offers SAVE while the shift has moved on since its slot was written (something
  dug, bought or sold, or simply time spent back in the world). Tapping it writes the slot, the
  button gives way to a green **SAVED** chip and the card's day, clock, cash, depth and pack are read
  back from the fresh save; go and play again and the button returns.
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

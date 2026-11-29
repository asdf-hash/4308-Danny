# Milestone 1c: what to test by eye and on devices

## 0. Before building
- Unity Hub → Installs → 6000.6.7f1 → **Add modules → WebGL Build Support** (it is not installed yet).
- Open the project. The builders make `Boot`, `Map` and `Gear Up` (Console: `BOOT_BUILDER ok`, `MAP_BUILDER ok`, `GEARUP_BUILDER ok`, `BUILD_SCENES ok: Boot, Map, Gear Up, ...`).
- **Ski Safe > Build WebGL (itch.io)** → `Builds/WebGL/` and `Builds/SkiSafe-WebGL.zip` (Console: `WEBGL_BUILD ok`).

## 1. In the editor (Play starts at Boot)
- **Boot layout**: title, the three language buttons (English / Français / 中文), "Who's skiing?", the avatar discs and +, LET'S GO!, Grown-ups, and Pip in the bottom-left corner. Check it in a portrait and a landscape Game view.
- **First player**: tap +. The parent gate asks you to **create a PIN** (type it twice). Then pick an animal, colour and age group, and tap ADD PLAYER. Taken colours are greyed out.
- **Map layout**: the title, six spots on a dotted path (only Gear Up is green; the rest say "Soon"), stars under Gear Up, your avatar and Pip next to spot 1, Switch player, Grown-ups. Resize the Game view: the path should switch between running down (portrait) and across (landscape).
- **Gear Up, instructor placement**: the adult `skier_2` stands just right of the racks, between the racks and the skier, facing the camera. It must not hide cards, the skier or the drop targets. When it points (Little tier, after a wrong pick), is the arm aimed at the card? Spot: `Instructor Spot` in `GearUpSceneBuilder` (yaw station+20°, 3.9 m from the camera). Tell me where to move it.
- **Big tier** (Grown-ups → Age → Big): it should behave exactly as before. All 16 cards are on the racks, there is a pop or buzzer per drop, red herrings get "(-50)" toasts, DONE becomes FINISH ANYWAY, and you see a score with stars. The instructor speaks the intro and explains each wrong drop.
- **Little tier pairs** (Grown-ups → Age → Little): jacket, boots, socks, hand warmers, skis and poles are already worn. Five rounds, each with one good and one bad card:
  - helmet / wool hat
  - goggles / sunglasses
  - ski gloves / knit mittens
  - snow pants / jeans
  - neck warmer / scarf
  - The instructor asks a question for each pair. A wrong pick gets an explanation, then the instructor points at the right card. A right pick gets the reason, then the next pair comes. There is no DONE button and no score numbers. Text is off by default, so subtitles show only when there is no voice.
  - Check whether the pairs feel clear for 4–7 year olds.
- **Results**: Pip cheers (2–3 stars) or looks sad (1 star). TRY AGAIN restarts the lesson; MAP goes back to the map, where the spot's stars should update.
- Debug overlay (F1 or backquote, or hold 3 fingers): `lesson.gearup` state, `tier`, `motion`, `stars.gearup`.

## 2. On itch.io (upload the zip as an HTML game, "This file will be played in the browser")
Test on a real **Android phone**, an **iPad/iPhone**, and a **desktop**, with the game running inside the itch.io page (not only a local build).
1. **Voice after the tap**: on Boot, pick a player and tap LET'S GO! You should hear "Hi! Let's learn to ski safely…". In Gear Up, the instructor's lines should be audible. If a language has no voice on the device (Chinese on Android is common), the subtitle must appear instead. Try EN, FR and 中文.
2. **Gyro in the itch frame**: open the overlay (hold 3 fingers for 1.5 s) on the Map.
   - On iPhone/iPad, the LET'S GO! tap should pop up the motion permission prompt; allow it.
   - `motion:` should read `Arriving (N events)` with N going up as you tilt.
   - `Denied`, `Granted (0 events)` or `NotNeeded (0 events)` means sensors are blocked in the frame. Then edge-tap becomes the main steering (plan risk). Report the exact line per device.
3. **Save survives reload**: create a player, finish Gear Up (stars on the map), then reload the itch page. The player and stars must still be there. On iOS, also close and reopen Safari.
4. **Save code across devices**: Grown-ups → Save code → Copy code on device A. On device B, Grown-ups → Save code → paste → Import (twice). Players and stars should appear on B. Also check that pasting works on mobile (the on-screen keyboard and paste menu inside the WebGL page).
5. **Layout**: Boot, Map and Gear Up on phone portrait, phone landscape and tablet. Gear Up is designed for landscape; say how portrait looks.

## 3. Known gaps (not bugs in 1c)
- **Chinese text on WebGL shows as boxes or blanks**, including the 中文 button. The CJK font (`NotoSansSC-Regular.ttf`) isn't in `Assets/Personal/Fonts/` yet, so the TMP switch is deferred. The editor shows Chinese through OS fonts.
- Avatars are coloured discs with the animal's name; animal art is still needed.
- The map is a placeholder with no map art.
- FR and zh-Hans are mostly missing and fall back to English. All new lines need native review and the instructor safety review.

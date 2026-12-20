# Madness Chess - starter kit

First-person 3D chess for Unity 6: you stand on the board among giant pieces,
and a madness meter warps the game as it gets violent.

## Quick start

1. Create a Unity 6 project (Universal 3D template recommended).
2. Copy this `MadnessChess` folder into the project's `Assets` folder.
3. Wait for the compile, then choose **Tools > Madness Chess > Create Game Scene**.
   (It also builds the UI and the madness camera shots.)
4. Press Play and click the Game view.

Already have the scene? Run **Tools > Madness Chess > Build UI (Canvas)** and
**Tools > Madness Chess > Build Camera Shots** once, and **Tools > Madness Chess > Apply Gothic
Board Style** to give the board the cursed-altar look (see below).

Settings live on the **Game Bootstrap** component of the "Madness Chess" object
(mode, your colour, AI depth, materials, piece prefabs). Each system's tuning lives
on its own component (Madness Director, Madness Visuals, First Person Rig, Sfx Synth).

## Editing the board and pieces

The scene holds real objects you can select and edit:

- `Madness Chess > Board > Tiles`: the 64 squares, the frame, the coordinate letters and
  `Altar` (seams, rails, runes, stone shaft, thorns, obelisks, chains, candles, the abyss and particles)
- `Madness Chess > Board > Pieces`: the 32 starting pieces (prefab instances)
- `Madness Chess > Lighting`: moon and candle lights
- `Madness Chess > Player Rig > Pivot > Camera`: the first-person camera (start pose)

To change **every piece of a kind**, edit its prefab in `Prefabs/Pieces` (double-click it).
`Black ...` prefabs are variants of the `White ...` ones, so shape changes carry over and only
the material differs. After swapping meshes, run **Tools > Madness Chess > Recolor Black Pieces**.
Each prefab has an **Eye** child: move it to change the view when you possess that piece (F).

To change **one piece only**, edit it under Board > Pieces. Pieces on other squares, promotions
and shapeshifts use the prefabs.

Colours live in the materials in `Materials` (Light Square, Dark Square, Frame, White Piece,
Black Piece, Accent Glow, plus the altar ones listed under "Board style" below).

After changing **Square Size**, or to start over, run **Tools > Madness Chess > Build Editable
Board (current scene)**. It rebuilds the board and the 32 pieces from the prefabs.

## Board style: the cursed altar

**Tools > Madness Chess > Apply Gothic Board Style** turns the board into a cursed altar: a stone lid
over a bottomless pit, guarded by obelisks and chains.

**The board**
- Light squares in **ashen bone marble**: grimy, cracked, with old blood splatters and claw marks.
- Dark squares in **black obsidian** whose crimson veins **glow and beat like a heart**. The pulse
  ripples out from the centre of the board.
- Each square shows a different patch of the textures, so no two squares look alike.
- A frame of **carved basalt** flagstones with ember cracks, **glowing seams** between the squares,
  **bronze rails** and **rune inlays** on the walkway. The coordinates are in blood-red Cinzel.

**Around it**
- A **hollow stone shaft** of rings narrowing into the void, bristling with **iron thorns** and
  hanging teeth.
- Four **obelisks** rising from the abyss, with rune strips and **floating fires** that throw sparks.
- **Chains** sagging between the obelisks and swaying slowly.
- **Candle clusters** of old, dripping wax on the ledge.

**Below it**
- Two **ritual circles** turning in opposite directions.
- At the bottom, a **giant eye** that follows you and blinks. You see it over the edge of the altar
  and through the holes madness opens in the board.

**Particles**
- **Embers** rising from the pit.
- **Mist** pouring off the edges.
- **Blood** dripping into the dark.

**Madness is unchanged.** None of the madness scripts were touched: MadnessDirector, the events,
MadnessVisuals (fog, light, vignette, blackout, whispers) and the camera director all work exactly
as before. The altar only *reacts* to them:
- Its glow, flicker and motion speed up as the meter rises, and the eye darts around nervously.
- During a **blackout** the whole altar goes dark with the scene, so the blackout looks as it always did.
- The pit under the board is open, so **holes still drop into the void**.

No lights were added, nothing has a collider and nothing rises above the walkway. Clicking squares,
walking, possession and the camera rig work as before.

**What the menu item does**
- Generates the textures as PNGs in `Materials/Textures`: Bone Marble, Blood Obsidian and its Glow,
  Carved Basalt (all with normal maps), Rune Strip, Ritual Circle, Abyss Eye, Abyss Iris and Soft Dot.
- Makes the materials: Trim Bronze, Black Iron, Old Wax, Seam Glow, Flame, Rune Glow, Ritual Circle,
  Soft Particle, Eye White and Eye Iris.
- Puts the textures on the Light Square, Dark Square and Frame materials. **This resets their colour
  and gloss.**
- Rebuilds the tiles, frame and altar. **Pieces in the scene are kept.**

Create Game Scene and Build Editable Board make any missing style assets automatically.

**Tuning: select `Board`, Board View component, section Style**
- **Ornate**: the whole altar on or off (off = plain board).
- **Obelisks, Chains, Thorns, Candles, Abyss, Particles**: each part on or off.
- **Seam Width**, **Altar** (all the materials), **Coordinate Font** and **Coordinate Color**.
- **Glow Pulse**: how much the runes and veins breathe while calm.
- **Madness Glow Boost**: how much everything flares at full madness.
- **Heart Rate**: beats per second of the obsidian veins.

After changing a switch or Seam Width, run **Build Editable Board** or **Apply Gothic Board Style** again.

**Fine tuning in the Hierarchy (`Board > Tiles > Altar`)**
- **Altar Glow** component on each glowing part: pulse, speed, flicker, madness response, and how
  much of it survives a blackout.
- **Altar Motion**: spin, sway and bob of circles, chains and fires.
- **Abyss Eye**: how far it looks, how often it blinks.
- Every particle system can be edited like any other.

Glow colours live in the materials; values above 1 are extra bright. To use your own textures, put
them on the materials under a different name, because Apply Gothic Board Style overwrites the PNGs.
The generators are in `Scripts/Game/BoardStyle.cs` (palette at the top) and the layout is in
`Scripts/Game/AltarBuilder.cs`. With empty material slots, the same look is generated at Play.

## Editing the UI (Hierarchy: `Madness UI`)

Everything on screen is a normal uGUI object. Select it, then move it with the Rect Tool (T),
recolour its Image, or change the text, font and size on its TextMeshPro component.

- `HUD > Turn` (top left): whose move it is, CHECK, and a status line only when something is happening
- `HUD > Sanity` (bottom centre): the sanity wound. The tier name sits on top; `Wound > Cut` and
  `Cut Opening` show the wound opening (the stages are the `UI/Sprites/Wound 00..11` images),
  `Scar` is the closed cut, `Glow` the red glow, `Drips` the blood that runs at high madness, `Ward`
  the charm icon shown while a Ward Charm is active
- `HUD > Items` (bottom right): three item slots and the "found an item" note above them
- `HUD > Key Hints` (bottom left): hidden unless the player presses H (the controls live in the Index)
- `HUD > Move List` (L key), `HUD > Hover Label` (one line under the crosshair), `HUD > Crosshair`,
  `HUD > Event Banner` (title + message for madness and items)
- `Pause Menu`, `Promotion`, `Game Over`: each has a soft `Card`; buttons are text buttons whose
  hover look (cut mark, band, slide) is set on their **UIButtonFX** component
- `Pause Menu > Index`: the Index screen (also in the main menu). Tabs **Controls**, **Madness** and
  **Items**; the Madness and Items lists fill themselves from the game's events and items (with their
  descriptions, the tier where each event can start, and the item icons). Restyle the inactive
  `Row Template` under each `List`. Event descriptions are the `Description` of each event in
  `Scripts/Core/MadnessEvents.cs`; item text is on the Item Director.
- `Overlays`: vignette, heartbeat pulse, blackout, and the whisper text template

The **Madness UI** component (on the `Madness UI` object) holds the colours used while
playing (wound blood calm/mad, crosshair states, vignette tint), banner time, hint time,
when each blood drip starts, glitch level and the main menu scene name. Fonts are in `UI/Fonts`
(Inter, Cinzel, IM Fell English; all under the SIL Open Font License). Sprites are in `UI/Sprites`.
Running Build UI again rebuilds the canvas from scratch, so it replaces your UI edits.

## Main menu (scene `Scenes/MainMenu`)

**Tools > Madness Chess > Build Main Menu** makes the menu scene, puts it first in the build and adds
"Main menu" buttons to the game's pause and game-over screens. In the menu scene:
- `Menu UI`: title, buttons (Play, Mode, Play as, Options, Index, Quit), the `Options` screen,
  the `Index` screen (Controls / Madness / Items tabs), whispers, fade.
  The **Main Menu Controller** on it holds the game scene name, starting mode and side,
  fade time and how often whispers appear (difficulty and madness are in Options).
- `Menu Camera`: **Menu Camera Orbit** (target, radius, height, speed).
- `Pieces`, `Board`, `Lighting`: the backdrop. Move pieces or lights freely; **Light Flicker** sets the candle flicker.

Whispers use the IM Fell English Italic font with shaking letters (**Text Jitter** component on the
`Whisper Template`). **Tools > Madness Chess > Update Whisper Font** applies it to the game scene.

## Sound

Everything plays through the **Sfx Synth** component: on the `Madness Chess` object in the game
scene, and on `Audio` in the menu scene. Empty slots are filled from the files in
`Audio/Resources/MadnessChess Audio`, matched by name:

| File | Plays when |
|---|---|
| `Move 1..3` (one at random) | a piece moves |
| `Capture 1..2` | a piece is captured |
| `Footstep 0..9` | you walk the board (every Step Distance metres) |
| `Select` | you pick up a piece |
| `Madness` | a madness event strikes |
| `Game Over` | the game ends |
| `Ambient` | always, looped (it slows and swells as madness rises) |
| `UI Hover`, `UI Click` | menu buttons |
| `Item Found`, `Item Use` | items |

Check and Whisper have no file, so they use sounds generated in code (add `Check` or `Whisper` files
to replace them). To change a sound, replace the file (keep its name) or drag any clip onto its slot.
Sfx Volume, Ambient Volume, Madness Volume and Footstep Volume set the mix. Credits are in
`Audio/Credits.txt` (Kenney sounds are CC0).

## Options

**Options** on the main menu and in the pause menu holds the player's settings, saved between
sessions (`Scripts/Game/GameSettings.cs`, stored in PlayerPrefs):
- **Difficulty**: Easy, Normal, Hard (AI search depth 2, 3, 4; only matters against the computer).
- **Madness**: On or Off.
- **Camera motion**: Full, Reduced or Off (how much tilt, sway, shake and FOV pulsing madness adds).
- **Master volume, Ambience, Effects**: sliders. Master is the whole game; Ambience is the looped
  background; Effects is everything else. They multiply the Sfx Synth volumes above.

In the pause menu, difficulty and madness change the match being played straight away. The screen is
built by Build UI and Build Main Menu (the **Options Panel** component on the `Options` object);
restyle it in the Hierarchy like the rest of the UI.

## Madness camera

On the **Madness Camera Director** component (the "Madness Chess" object):
- **Tiers**: one camera setup per sanity tier (Lucid, Uneasy, Disturbed, Unhinged, MADNESS):
  field of view, eye height offset, Dutch tilt, roll, sway, FOV breathing, shake.
- **Event shots**: when a madness event fires, the camera flies to a shot and back.
  Each event has an object under `Madness Camera Shots`. Set its **Mode**:
  Off (no camera move), Auto Frame (frames the changed squares), or Use This Object
  (flies to exactly where the object is). To place one: frame the view in the Scene window,
  select the shot, then **GameObject > Align With View**. Its gizmo shows the frustum.

## Editing the pieces in Blender

All six pieces live in `Models/Pieces/Chess Pieces.blend` (Blender 5.2). Open it with
**Tools > Madness Chess > Open Pieces in Blender** (or double-click it in the Project window),
change the shapes, and press Ctrl+S: Unity re-imports it and the game uses the new pieces.
- Objects: `<Piece> Body` (takes the White/Black Piece material in Unity), `<Piece> Accent`
  (the glowing red parts) and `<Piece> Eye` (where the camera sits when you possess the piece;
  move it and save, Unity updates the eye).
- Keep the names, keep each body's origin at the centre of its base, Z up, front facing -Y
  (Blender's Front view). Units are metres for 2 m squares.
- Added or removed an Accent? Run **Tools > Madness Chess > Use Detailed Piece Models** once.
- Blender saves a backup beside the file (`Chess Pieces.blend1`); you can ignore or delete it.
- Unity needs Blender installed to read .blend files. Without it, the tool falls back to the OBJ files.

## Detailed piece models

`Models/Pieces/Chess Pieces.blend` holds all six pieces: a Body part and, for the knight, bishop,
queen and king, a glowing Accent part. **Tools > Madness Chess > Use Detailed Piece Models** puts
them into the 12 piece prefabs and rebuilds the board; **Recreate Piece Prefabs** goes back to the
simple shapes. Colours still come from the White/Black Piece and Accent Glow materials. To reshape
a piece, edit it in Blender (see above).

## Items

When a piece is captured, the player who took it may find an item (the player who lost it
sometimes gets one too). A glowing wisp flies from the captured piece to the slots at the
bottom right. On your turn press **1, 2 or 3** to use the item in that slot; using one does not
end your turn. The computer never picks up items, and items are off when madness is off.

| Item | Effect |
|---|---|
| Smelling Salts | The madness meter drops (the wound closes a little). |
| Holy Water | Lifts the curses: blackout, vertigo, false pieces, whispers, holes, and your frozen pieces. |
| Black Candle | Raises the madness and makes a madness event happen right now. |
| Ward Charm | The next madness event breaks against the ward instead of happening. |
| Bloodlust | You move twice this turn (giving check ends it). |

Tune everything on the **Item Director** component (on the object with GameBootstrap): drop
chances, slots, each item's name, text, colour, icon and how often it drops, and the effect sizes.
To add a new item, add a value to `ItemKind`, a default in `ItemDirector.Default`, and its
effect in `ItemDirector.Apply`.

## Piece animation

The **Piece Animation Settings** component on `Board` controls idle breathing, hover lift and
glow, the selected piece floating, hop height (knights jump higher), crouch before a move,
squash and stretch, lean, landing wobble, the capture style (Launch or Topple), check tremble
and madness twitches. The `MoveEase` and `HopShape` curves can be edited by clicking them.

Pieces stay still and move cleanly while the player is sane. Under **Sanity** on the same
component: `Idle From` is the madness level where they start breathing and swaying (0.4 =
the Disturbed tier), `Fully Bouncy At` is where moves reach full squash, lean and wobble,
`Sane Bounce` is how much bounce is left while sane, and `Sane Capture` is the capture style
until then (Topple; the jump-and-spin Launch comes with madness).

## Controls

WASD walk, Shift run, mouse look, left click select/move, right click cancel,
F possess the piece you look at, Tab overview, 1 2 3 use an item, L move list, H key hints,
Esc pause, M force a madness event (debug), 1-4 promotion choice, R restart after game over.

## Layout

- `Scripts/Core`   plain C# chess engine, AI and madness events (no UnityEngine; testable, thread-safe)
- `Scripts/Game`   Unity side: bootstrap, board view, the cursed altar (BoardStyle textures, AltarBuilder,
                   AltarGlow, AltarMotion, AbyssEye), camera rig, input, madness visuals and camera, sound
- `Scripts/UI`     the Canvas UI driver (MadnessUI), tweens and button effects
- `UI`             fonts and sprites used by the Canvas UI
- `Editor`         the Tools > Madness Chess menu (scene, board, board style, UI and camera shot builders)

## Add a madness event

Subclass `MadnessEvent` (see `MadnessEvents.cs`), return an outcome from `Apply`
(or null if it can't happen now), override `Description` with one line for players (it shows in the
Index), and add it to `MadnessLibrary.CreateDefault()`.
The game validates every board change and retries, so events can't break chess rules.

The full 7-day plan, free asset list and extension guide are in the
"Madness Chess: 7-day build guide" doc.

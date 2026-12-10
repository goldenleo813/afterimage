# Afterimage

A top-down 2D duel where **light is slow**: it travels at 8 m/s, about twice as fast as you can run.
Everything you see of your opponent has already happened. You aim at where they *will* be,
from an image of where they *were*.

**▶ Play in your browser: [goldenleo813.itch.io/afterimage](https://goldenleo813.itch.io/afterimage)**

![Duel](docs/images/duel.png)

## How it plays

- The opponent is drawn where its light says it was. The `-1.56s` tag shows how old that image is.
- The red ring is everywhere it could have got to since then: its top speed times the age of the image.
- Bullets, muzzle flashes, hits and deaths reach you only when their light does. Even the sound waits for it.
- The opponent's HP shows **as seen**: a hit counts on your screen only once you see it land.
- The glass pillars stop bodies and bullets but let light through, so you can always see. What you see is just late.
- The AI plays by the same rules. It perceives only through light, and its levels differ in how well it predicts:
  - **Rookie** shoots at what it sees.
  - **Hunter** predicts where you went.
  - **Phantom** predicts, dodges, and hides in the delay.

## Controls

| | Keyboard & mouse | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick |
| Aim | Mouse | Right stick |
| Fire | Left click / J | RT |
| Dash | Space / Shift / Right click | LT / RB |
| Pause | Esc / P | Start |

## How it works

- **Retarded time solver** (`Assets/Scripts/Light/LightCone.cs`). For an observer at `O` at time `now`, the visible image of a moving object is its position at time `τ`, where
  `c · (now − τ) = |O − P(τ)|`.
  Anything slower than light makes the difference monotonic in `τ`, so bisection always finds the unique root.
- **Worldlines.** Duelists record their path in a ring buffer and are interpolated in between samples. Bullets are analytic lines that end when the bullet dies, so a destroyed bullet stays visible until its last light has passed you.
- **One simulation, two points of view.** The 60 Hz fixed-step simulation (`DuelSim`) uses true positions for all hits. Only rendering, sound, the HUD and the AI's perception go through the light cone.
- **Tests.** Edit-mode tests (`Assets/Tests/EditMode`) check the solver against closed-form solutions:
  - receding and approaching objects
  - first light and last light
  - a property test that delay = distance / c along random paths
- **Built from code.** `Afterimage > Rebuild Scene` builds the whole scene from code: generated sprites, the arena, URP bloom, the UI and the wiring.

## Build

- Unity 6.7 (6000.7.0f1), URP 2D, Input System.
- Open `Assets/Scenes/Duel.unity` and press Play.
- For the web: `Afterimage > Build WebGL for itch.io` builds to `Builds/WebGL` at 960×540.

| Title | Result |
|---|---|
| ![Title](docs/images/title.png) | ![Victory](docs/images/victory.png) |

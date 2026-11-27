# Tether Tower
**[▶ Play in browser](https://saturaspace.com/play/tether-tower/)**

Swing up an endless neon tower on a tether before the glowing goo below catches you.

![Tether Tower gameplay](media/gameplay.gif)

<p>
  <img src="media/still-title.jpg" width="260" alt="Title screen">
  <img src="media/still-chain.jpg" width="260" alt="A 4x chain of rings">
  <img src="media/still-goo.jpg" width="260" alt="The goo rising">
</p>

## How to play

- **Hold** (finger, mouse button, or Space / W / Up): your tether locks onto the ring with the white target. While you
  hold, the tether reels in and the swing speeds up.
- **Let go** to fly with that speed. Hold again to grab the next ring.
- Climb as high as you can. The goo starts rising after a moment and gets faster the higher you are. Touch it and the run is over.
- Catch higher rings one after another without touching a wall to build a **chain** for bonus points. Gems are +10.
- Rings: cyan = normal, pink = slides side to side, orange = crumbles a second after you grab it, gold = **boost** when you let go.
- Score = metres climbed + 10 per gem + chain bonus. Your best score is saved.

## How to open it

1. Unity **6000.5.4f1** (Universal Render Pipeline, Input System).
2. Open the project folder, open `Assets/Scenes/Game.unity`, press Play.

Everything (tower, rings, robot, UI, sounds) is built from code at start: see `Assets/Scripts/Game.cs`.
The rope is a small custom integrator with a max-length constraint, reel-in and a swing pump; no physics engine.

## Made by SATURA FOUNDRY

Every day [SATURA FOUNDRY](https://saturaspace.com/games) reads what is trending on Poki and itch.io, and an AI agent
builds a new original game around one rising mechanic in [Satura Space](https://saturaspace.com)
([GitHub](https://github.com/saturadev/satura-space)). This one, SATURA FOUNDRY game #2, was inspired by
[Rope Man on Poki](https://poki.com/en/g/rope-man), a rope-swing game that climbed into Poki's Skill top 20 within a day.

A Claude agent compared the trending lists with earlier snapshots, picked the rope-swing mechanic, designed its own
game around it (a vertical climb, a new robot, new tower, rising goo), built it in Unity through Satura Space,
playtested it with an autopilot bot that reads the game state, and filmed its own gameplay for the trailer.

More games: https://saturaspace.com/games

## Model and cost

Claude Opus 5.5, high effort, in Claude Code: about **62 active minutes**, **$9.76** at Anthropic API list prices
(24,715,531 input tokens incl. cache, 113,978 output tokens). This is an estimate at API prices.

## Credits

- Font: [Russo One](https://fonts.google.com/specimen/Russo+One) by Jovanny Lemonad, SIL Open Font License 1.1.
- Music: generated with Suno for this game (not covered by the MIT licence).
- Sound effects: synthesised in code.
- Code: written for this game; no third-party code.
- Inspired by Rope Man on Poki: https://poki.com/en/g/rope-man

Code and art: MIT, see [LICENSE](LICENSE).

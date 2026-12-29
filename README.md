# Vice City 3D

Vice City 3D is a browser-based, open-world driving and adventure game set in a fictional, Miami-inspired neon coastal city on a South Florida–shaped map. Explore the city, take on missions and side jobs, race rival drivers, fly everything from prop planes to airliners and a fighter jet, and build up your character's cash and reputation.

**Play the game:** https://vice-city-game-3tn7.onrender.com/

The game is built with [Three.js](https://threejs.org/) and runs in the browser. It has a full single-player game and a shared-world online multiplayer mode (in testing). Desktop Chrome is recommended.

A **Unity 6 version** of the game is also in development in the [`unity/`](unity/README.md) folder (see [Unity version](#unity-version-work-in-progress) below).

---

## What's in the game

### Explore the city
- A large South Florida–style map. Areas include Vice City downtown, Meridian Beach, Port Calusa, Palmetto Grove, Grassrun Bayou, Mount Orrin and the Orrin Wilds, Lake Calusa, Coral Ridge, the Okee Glades, Port Vice City, the Kestrel Keys and offshore islands, and the Florida Keys.
- **Key Lento**, a large inhabited island in the Keys, reached by the **Overseas Highway**.
- Drivable stacked **city expressways** with on- and off-ramps, and numbered highway exits.
- A beachfront boardwalk, a downtown park with a pond and fountain, and a luxury marina.
- Two airports: **Vice City International Airport (VCIA)** and **Leonida West Regional Airport**, with runways, taxiways, terminals and parked airliners. City buildings are kept low under the approach paths.
- **Salton Memorial Island** air force base with a runway, hangars, a control tower, a radar dome and parked fighter jets.
- Dense Miami-style traffic, pedestrians, parked vehicles, streetlights, traffic signals, speed-limit signs and zebra crosswalks. Pedestrians sometimes get into fights with each other.
- A day-and-night cycle, changing weather, rain, fog, storms, and wet-looking roads.

### Vehicles
- Road cars include sedans, SUVs, sports cars, taxis, vans, police cruisers and the occasional rare supercar (20 paint colors). Traffic uses a Miami mix, and about a third of cars come in Miami Vice pastel colors.
- Watercraft include speedboats and airboats.
- Aircraft include a prop plane, a small jet, a Boeing 737-800, an Airbus A321neo, an Airbus A330-300, a Boeing 747-400, the Concorde, and a flyable **fighter jet** with a nose cannon (hold the left mouse button to fire).
- Car alarms, break-ins, crash effects and vehicle damage.
- Enter and exit vehicles, change camera views, use headlights, and visit garages.
- Sunshine Autos dealership, personal vehicle storage, and Pay 'n' Spray vehicle customization and upgrades.
- Gas stations for refueling and Scooter Bros vehicle delivery through the in-game phone.

### Missions, jobs, and races
- **Tidewater, the story mode**: seven chained missions with their own cast and in-engine cutscenes (letterbox, camera shots, subtitles and voices). Marisol Vega runs a small crew out of the Blue Pelican Lounge with Deke, her getaway driver, and Pim, her hacker, and they take on Silas Crane's Coral Syndicate. Pink markers start each chapter, with the crew member waiting beside it; the phone's Jobs app shows the next one. Space or click skips a line, Esc skips a scene.
- **12 standalone missions**, from the opening Welcome to the Coast checkpoint through deliveries, vehicle recovery, bayou missions, a Keys race, a smuggling run, a turf challenge, and The Big Score.
- A cinematic sunset flyover intro when you start a new game (any key or click skips it).
- City work board activities: Courier Route, Roadside Mechanic, Lost Cargo Recovery, and the Airport Cargo Contract.
- Taxi fares, car export orders, and other side activities.
- Four street races: Downtown Circuit, Interstate Sprint, Bayou Dirt Rally, and Coastal Clash.
- Race checkpoints, rival drivers, timed finishes, and medal targets. Coastal Clash has a five-minute cooldown after a completed race.
- Shops, restaurants, liquor stores, properties, safehouses, and hidden stashes to discover.
- Liquor stores sell drinks you can carry (press **I** to open your bag). Drinking has visual effects, and police who see you driving drunk will pull you over.

### Police and wanted system
- A wanted-level system that attracts police attention as your criminal activity increases.
- Police vehicles and officers pursue the player, with stronger responses at higher wanted levels, including a police helicopter. Flying any aircraft at a 5-star wanted level scrambles fighter jets from Salton Memorial.
- Police notice traffic offences such as running red lights and drunk driving.
- Lose police attention by escaping, breaking line of sight, changing your appearance, switching characters, or using a Pay 'n' Spray.

### Characters and progression
- Play as Jason or Lucia and switch between them with **C**.
- Earn cash and reputation by completing missions and activities.
- Unlock additional equipment and opportunities as your reputation grows.
- Save progress in your browser.

### Combat
- Switch between fists, pistol, SMG, shotgun, and rifle.
- Aim and use the focus ability during encounters.
- The game includes fictional combat and police-chase gameplay.

### Multiplayer (in testing)
- Choose **MULTIPLAYER → JOIN WORLD** on the title screen. Everyone joins the same shared city, with no codes needed.
- See other players' characters and vehicles, with name tags, health and wanted stars.
- Press **Enter** to chat.
- Multiplayer only works when the game is opened from the Node server (see [Run locally](#run-locally) and [Deploy the server on Render](#deploy-the-server-on-render)). The static Render site does not run the server, so the button there reports that no server was found.

### In-game phone
Open the phone with **P**. Its apps include:
- **Map** — view the city.
- **Radio** — change stations.
- **ViceFeed** — browse randomized posts from fictional city residents. Some posts react to in-game events such as weather, driving, and wanted status.
- **Scooter Bros** — request vehicle delivery.
- **WAINK** — vehicle scanner.
- **Texts, Profile, Weather, Jobs, and Save** — check messages and player information, see conditions, access activities, and save.

### Radio
The radio plays anywhere: on foot, in any vehicle, boat or aircraft (press **T** in the browser game, **Q** in Unity to change station). Only nightclub and restaurant interiors pause it, because they play their own songs.

Six original stations each play three full songs in rotation, composed in code (`js/radio-songs.js`, no audio files): NEON FM 89.7 (synthwave), PALM BEAT 98 (reggaeton), BASS COAST 105 (Miami bass), GULF LO-FI 92 (chillhop), CALLE SOL 101 (salsa) and MIRRORBALL 106 (disco). Real internet stations follow on the dial, including twelve country stations.

### Soundtrack
An original score plays when the radio is off, synthesized live in the browser by `js/soundtrack.js` (no audio files):
- **Neon Overture** on the title screen.
- **Sunlit Boulevard** (day), **Midnight Causeway** (night) and **Grassrun Shuffle** (bayou) underneath the city.
- **Six Stars** during police chases at 2+ stars, getting busier as the wanted level rises, and **Coastal Clash** during the race. The radio pauses for these and comes back after.
- Short cues for WASTED and BUSTED.
- Press **N** to turn the soundtrack off or on.

### Controls and interface
- A clickable **CONTROLS** panel in the lower-left corner opens and closes the keyboard guide.
- Press **U** to unlock the cursor without pausing the game. Press **U** again or click back into the game to capture the mouse.
- **Ultra graphics** (press **Q** or use the pause menu): screen-space reflections on the roads (stronger in rain), live street reflections in car paint and glass, ambient occlusion, stronger bloom and sharper shadows. Meant for strong computers.
- The game runs at up to **30 FPS**.
- A hidden, single-player **Dev Mode** in the pause menu (unlocked with a developer code) adds testing tools such as free flight.
- Use the pause menu and in-game phone for additional options.

---

## Controls

| Key / input | Action |
| --- | --- |
| **W A S D** | Move / drive |
| **Mouse** | Look / aim |
| **Left click** | Shoot / punch |
| **1–5** or mouse wheel | Switch weapon |
| **E** | Enter / exit vehicle, enter buildings, use |
| **R** | Jobs, races, mod garage, rob store |
| **K** | City work board |
| **B** | Nonlethal hold-up |
| **I** | Open your bag (drinks) |
| **Shift** | Run |
| **Space** | Jump / handbrake |
| **F** | Focus mode |
| **C** | Switch Jason / Lucia |
| **P** | Open phone |
| **M** | Full map (drag to pan, scroll to zoom) |
| **T** | Change radio station |
| **H** | Headlights (auto / on / off) |
| **V** | Change camera view |
| **Q** | Graphics quality (Low / Medium / High / Ultra) |
| **J** | Quick save |
| **Esc** | Pause |
| **N** | Soundtrack on / off |
| **CONTROLS button** | Open / close the control guide |
| **U** | Release / recapture the mouse without pausing |
| **Enter** | Chat (multiplayer) |

---

## Multiplayer status

**Online multiplayer is enabled and in testing.** The **MULTIPLAYER** button on the title screen opens a lobby that joins a single shared world. It is still a work in progress, so expect rough edges.

The server is `server.js` (Express + Socket.IO). It handles player state, nearby-player updates, chat, basic anti-cheat and health-check endpoints. The multiplayer client is built into `index.html`. Multiplayer needs the Node server, so host it on a Render **Web Service**, not a Static Site. See [docs/MULTIPLAYER.md](docs/MULTIPLAYER.md) for details and settings.

---

## Run locally

Requires [Node.js](https://nodejs.org/) 18 or newer.

```bash
npm install
npm start
```

Then open http://localhost:3000.

For single-player, you can also open `index.html` directly in a browser (or serve the folder with any static web server). The Node server is only needed for multiplayer.

---

## Deploy the server on Render

To run the Node server, create a **Web Service** connected to this repository.

| Setting | Value |
| --- | --- |
| Runtime | Node |
| Build command | `npm install` |
| Start command | `npm start` |
| Health check path | `/healthz` |

The currently linked game page is hosted separately as a static site. A static site does not run the Socket.IO server, so multiplayer only works on the Web Service.

---

## Unity version (work in progress)

The [`unity/`](unity/README.md) folder holds a **Unity 6** (6000.0.23f1) version of the game, built for WebGL by a GitHub Actions workflow on every push to `main`. The finished build is published to the `unity-webgl` branch, which a separate Render static site serves. The browser game above is unchanged and stays live.

The Unity version loads the browser game's real world, exported by the scripts in `tools/unity-export/`. So far it has:
- Driving with car physics, traffic, pedestrians and drivable expressways.
- Realistic characters for Jason, Lucia, pedestrians, police and gangs, with motion-capture walking, jogging and sprinting.
- Realistic cars, palms and lighting (HDR sky, bloom), and a day/night cycle.
- Weapons, police, wanted levels, car damage, blood effects, and WASTED/BUSTED.
- Interiors, shops, missions and saving.
- The browser game's HUD, a redesigned minimap and a full-screen map on **M**.

See [unity/README.md](unity/README.md) for setup and build steps.

---

## Project structure

```text
vice-city-game/
├── index.html            Main game: 3D world, vehicles, missions, UI and gameplay
├── server.js             Express + Socket.IO server (serves the game and multiplayer)
├── package.json          Node dependencies and start scripts
├── favicon.svg           Browser tab icon
├── js/                   Game modules loaded by index.html
│   ├── characters.js            Player, police, gang and pedestrian character models
│   ├── reference-characters.js  Jason and Lucia player models
│   ├── story.js                 Tidewater story mode: cast, script, missions, cutscene player
│   ├── supercar.js              Low-poly supercar body and its 20 colours
│   ├── sport-suv.js             Sport SUV model (suv-details-live.js adds its details)
│   ├── city-expressways.js      Stacked city expressways and ramps
│   ├── liquor-stores.js         Liquor stores, drinks and alcohol effects
│   ├── gun-animation.js         Weapon animations (with punch-visual-fix.js, one-hand-hit.js)
│   ├── soundtrack.js            Original procedural soundtrack and music switching
│   ├── police-interiors.js      Police station interiors (not loaded yet)
│   └── mp.js                    Older standalone multiplayer client (the game now has its own built in)
├── assets/               Images (logo)
├── docs/
│   └── MULTIPLAYER.md    Multiplayer server and client guide
├── tools/
│   ├── graphics-test.html  Standalone graphics test page
│   └── unity-export/       Exports the browser game's world for the Unity version
├── unity/                Unity 6 version of the game (work in progress)
├── scripts/              Patch scripts used by the update workflows
├── status/               Progress files written by the update workflows
└── .github/workflows/    Game update and maintenance workflows
```

---

## Technology

- **Three.js r128** — 3D rendering, city, vehicles, lighting, and effects.
- **Procedural Three.js geometry** — lightweight aircraft and vehicle models generated directly by the game.
- **Web Audio API** — vehicle sounds, sirens, effects, and generated radio audio.
- **Express + Socket.IO** — shared-world online multiplayer server.
- **Unity 6 (WebGL)** — the in-progress Unity version.
- **localStorage** — browser-based save data.

## Saving

The game autosaves progress periodically. You can also save with **J**, from the pause menu, the phone, or a safehouse. Saves are stored in the browser's local storage, so they do not automatically transfer between browsers or devices.

---

*Vice City 3D is an unofficial fan project. It is not affiliated with or endorsed by Rockstar Games or Take-Two Interactive.*

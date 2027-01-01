# Neon Dash: Karachi Run

3D endless runner through FB Area, Karachi (Water Pump, Ayesha Manzil, Karimabad). Unity 6000.7.1f1, URP, Input System.

Open `Assets/NeonDash/Scenes/Karachi.unity` and press Play.

| Action | Keyboard | Touch |
|---|---|---|
| Change lane | A / D or left / right arrow | Swipe left / right |
| Jump | Space, W or up arrow | Swipe up |
| Slide | S or down arrow | Swipe down |
| Pause | Esc | Pause button |
| Run again | Enter or R | Run again button |

Enter or Space also starts a run from the menu.

## The game

- **Score:** 1 a metre, 5 a coin, 25 for everything knocked aside. Coins are banked at the end of a run, on restart and on quitting to the menu.
- **Start:** in the menu the hero sprays "Karachi" on a parked bus. On Play an officer runs in, the hero flees and the camera swings behind him. `StartScene`, `HeroAnimator.Opening`, `RunnerCamera`; the tag is drawn from `Blender/signs/street_tag.html`.
- **Police chase:** the officer (black shirt and beret, light brown trousers) follows for the first seconds, then drops out of the picture. A hit makes the hero stumble and brings the officer back close behind; without another hit he falls back again. The third hit ends the run: he lifts the hero on his shoulder and carries him off. He does not copy the hero: he hops and ducks only for obstacles in his own path. 260 m without a hit win one back. Tuning: `PoliceChaser` on `Prefabs/Karachi/Police.prefab` (defaults in `ChaseRules.cs`).
- **Power-ups:** Magnet (pulls coins in), Shield (survives one hit), Double Coins, Speed Chai (faster, smashes through), Jetpack (flies above the traffic past a trail of coins). Each has five upgrades in the shop (they last longer). Jetpacks can also be bought there (200 coins, up to 9) and used at any moment of a run with the button at the bottom right or the F key.
- **Outfits:** six kameez colours, bought with coins.
- **Weather:** clear, hot, rain (wet road, thunder) or cold (haze, breath). Chosen before each run and shown in the menu and after a run, so the player can dress for it. When the game is online it knows Karachi's real weather (Open-Meteo, only the city's fixed position is sent) and often uses it, marked LIVE. Offline it uses its own mix. The first two runs are always dry. `WeatherRules`, `LiveWeather`, `WeatherDirector`, `WeatherView`.
- **Sky and air:** clouds with depth drift over the street and throw soft shadows on it; a far skyline of Karachi stands behind the haze; distant things turn blue, and the haze glows towards the sun. `Sky.shader`, `Air.hlsl`, `Atmosphere`; each weather's amounts are in `KarachiWeather.cs`.
- **Smoke and dust:** exhaust behind everything with an engine, dust from wheels, steps, landings and slides (not in rain), specks in the sun. `StreetAir`.
- **Sound with a place:** engines, horns, bells, brakes, siren and tea stalls are heard from where they are; engines drop in pitch as they pass. `StreetEars`.
- **Coats:** raincoat (600) and winter jacket (900), worn over any outfit. Rain without the raincoat: slower lane changes that slide too far. Cold without the jacket: lower jumps, slower. A coat on a hot day: slower. The right coat takes all of that away and gives 25% more coins. Every obstacle stays passable without one (tested).
- **Police naka:** from about 400 m, then every 450 to 700 m. Two lanes are shut, one is open. A whistle and a sign with the open lane come at least 60 m before it. Running into it ends the run at once ("CAUGHT!"), unless a shield, Speed Chai or the jetpack protects him.
  It is seen from far away: a board over the road, flashing lights, warning signs, a siren, whistles and officers who wave. A lane is shut by a barrier, a barrier with an officer, or a police mobile; the two may stand a few metres apart, and from about 2,200 m two nakas with different open lanes can follow each other. `NakaView`.
- **Street events:** from 240 m, every 150 to 260 m: somebody crosses, a fruit cart is pushed across, a motorbike comes fast, a bus stops, a rickshaw changes lane. Each has a sign over it, a mark on its lane, a sound and often a shout; the other two lanes stay free. `ObstaclePlanner.EventRow`, `EventMarks`.
- **Dialogue:** 98 short lines by the hero, the police, vendors and passers-by, chosen by what is happening, one at a time, without quick repeats, with subtitles. Volume: Setup > Voices. `TalkDirector`, `TalkPlanner`; the text is in `Blender/audio/talk.py`.
- **Hero's mood:** he talks, blinks, smiles, worries, looks back at the officer, cheers, wipes sweat, shivers, and twirls when he puts on the right coat. `HeroMood`, `HeroFace`.
- **Street life:** chai sellers pour tea, guests drink, fruit sellers call, drivers chat at rickshaw stands. They move only when near. `Lively`.
- **Busy hours:** by Karachi's clock (Monday to Saturday, 8 to 10 and 17 to 20) more of the traffic moves. This is the clock, not live traffic data.
- **Settings:** music, sound, and low / medium / high graphics. Phones start on medium.

`Run.unity` is the first environment, the neon city. It still works but has no obstacles.

## Where things go

| Folder | Contents |
|---|---|
| `Assets/NeonDash/Scripts/Core` | Game state, tuning data, palette |
| `Assets/NeonDash/Scripts/Player` | Input, lanes, jump and slide, camera, hero animation, kameez motion, police chase |
| `Assets/NeonDash/Scripts/Obstacles` | Obstacle types, row planner, pools, movement and collision |
| `Assets/NeonDash/Scripts/Track` | Endless track streaming, pedestrians |
| `Assets/NeonDash/Scripts/Pickups` | Coins, power-ups and their effects, score |
| `Assets/NeonDash/Scripts/Weather` | Weather rules, live weather, light, rain and fog |
| `Assets/NeonDash/Scripts/Meta` | Saved progress, shop, outfits |
| `Assets/NeonDash/Scripts/Audio` | Music, ambience and effects |
| `Assets/NeonDash/Scripts/Dialogue` | What is said, when and by whom |
| `Assets/NeonDash/Scripts/UI` | Menu, shop, settings, HUD, pause and game over |
| `Assets/NeonDash/Data` | Tuning: `RunnerConfig` (speed, jump, slide), `Obstacles_Karachi` (gaps, difficulty), `Track_Karachi`, `ShopCatalog` (prices, durations) |
| `Assets/NeonDash/Art/Karachi`, `Art/Characters` | Street kit, vehicles, hero, animation library |
| `Assets/NeonDash/Prefabs/Karachi` | Generated by the builder |
| `Blender` | Source of all models and shop signs |
| `AgentScripts` | Automation and playtest helpers, not part of the game |

## Rebuilding the art

1. Signs: `node Blender/signs/build_atlas.mjs`
   Shop interiors, shutters and counter fronts: `blender --background --factory-startup --python Blender/shop_interiors.py -- <project> <folder for the cells> 1024` (about 10 minutes; run it with Unity closed on a small computer). Which sign sells what: `SELLS` in `karachi_kit.py`.
2. Street and vehicles: `blender --background --factory-startup --python Blender/karachi_kit.py -- <project>`
   Road, paving, wall and stone textures with their relief maps: `python Blender/street_textures.py <folder with Poly Haven 1k jpg files> <project>` (asphalt_02, large_square_pattern_01, plastered_wall_03, sandstone_blocks_05: diff, nor_gl, rough). `Street.shader` adds bumps, gloss, stains and dirt; low graphics leaves the relief out.
3. Hero and pedestrian (needs the MPFB add-on, so no `--factory-startup`): `blender --background --python Blender/karachi_boy.py -- <project>`
   Face, skin, eyes, brows and strand hair come from `Blender/hero_realism.py`; clothes and shoes from `karachi_boy.py`. For a quick test, `SKIN=1024` paints smaller textures.
   Then, always after it: `blender --background --factory-startup Blender/ND_Hero.blend --python Blender/hero_cloth.py -- <project>` lays out the clothes again, paints their folds, and repaints the policeman's skin (`Police_Face*.png`).
   Passers-by, drivers and shopkeepers: the same command with `Blender/pedestrians.py`. Four men (`ND_Npc1..4.fbx`) share one picture, `People.jpg`; add the start of a file name at the end for preview pictures. `ND_Npc.fbx` from `karachi_boy.py` is no longer used.
   Women on the pavements (needs MPFB, so no `--factory-startup`): `blender --background --python Blender/women.py -- <project>` writes `ND_Woman1..4.fbx` and `Women.jpg`. Run it after `karachi_boy.py`; it reads `ND_Hero.blend` and borrows helpers from `pedestrians.py`.
   His skin, hair and eye shaders are in `Assets/NeonDash/Art/Characters/Hero/Shaders`.
   Run, jump and slide: put Mixamo's "Running", running "Jump" and "Running Slide" (X Bot, FBX for Unity, with skin, 60 fps) in `Assets/NeonDash/Art/Characters/Animations/Mixamo` as `Running.fbx`, `Running_Jump.fbx` and `Running_Slide.fbx`. Without them the builder keeps the clips made earlier.
   Police officer: `blender --background --python Blender/karachi_police.py -- <project>/Assets/NeonDash/Art/Characters/Police` (MPFB too).
   Raincoat and jacket: `blender --background Blender/ND_Hero.blend --factory-startup --python Blender/hero_coats.py -- <project>/Assets/NeonDash/Art/Characters/Hero`. `ND_Hero.blend` is written by `karachi_boy.py`.
   The hero in the game is the user's own character: `blender --background --factory-startup Blender/ND_Hero.blend --python Blender/real_hero.py -- <ShalwarKameez_Male_v8.blend> <project>` writes `ND_Hero_Real.fbx`, `ND_Coats_Real.fbx` and the `Real_*` textures; run it after `hero_coats.py`, then `KarachiBuilder.BuildHeroOnly`. To go back to the first hero, point `HeroModel` and `CoatModel` in `KarachiBuilder.cs` at `ND_Hero.fbx` and `ND_Coats.fbx` (`Face` in `KarachiMood.cs` needs its version from git too).
   Police naka: `blender --background --factory-startup --python Blender/naka_kit.py -- <project>`; its board is `Blender/signs/naka_board.html`.
4. Coins and power-ups: `blender --background --factory-startup --python Blender/pickups_kit.py -- <project>`
5. Menu art and icon: `node Blender/ui/build_ui.mjs <ffmpeg>`
6. Music and sounds: `node Blender/audio/synth.mjs <ffmpeg>`
7. Skyline, smoke puffs and cloud noise: `blender -b --factory-startup -P Blender/sky_kit.py -- all` (about a minute), then *Neon Dash > Build Karachi Scene Only*
7. In Unity: **Neon Dash > Build Karachi** (or **Build Karachi Street and Traffic Only** after changes to shops and buildings). It regenerates materials, prefabs, the obstacle type list and the scene,
   so change those in `KarachiBuilder.cs`, not by hand. Values in `RunnerConfig` and the gap and difficulty values are kept.

Tests: Window > General > Test Runner > EditMode.

Naka gate, police mobile, sign, kettle and glass: `blender --background --factory-startup --python Blender/naka_more.py -- <project>`.
Then `Neon Dash > Build Karachi`, or only a part: `KarachiBuilder.BuildTraffic`, `BuildStreet`, `RebuildHero`, `BuildSceneOnly` (`bash AgentScripts/scene.sh <method>`).

### Voices

`python Blender/audio/talk.py` writes the lines, `python Blender/audio/voices.py <work folder> refs|speak|check|finish` speaks them. The clips are computer voices, not recordings: Chatterbox Multilingual (Resemble AI, MIT), led by made-up speakers from Piper (Urdu, MIT) and Kokoro (Apache 2.0). No real person's voice is copied. To use your own recording, save it as `Assets/NeonDash/Audio/Voice/<line id>.wav` (or .ogg, .mp3) and run `Neon Dash > Refresh Dialogue`; the script never overwrites it.

## Builds

- **Neon Dash > Build Windows Player** writes the game to `Builds/Windows/NeonDash.exe`. **Build Windows Player (Measuring)** writes a development build to `Builds/WindowsDev`; there `NeonDash.exe -perf out.txt` measures frame times for 20 seconds and quits.
- **Neon Dash > Build Android APK** writes `Builds/Android/NeonDash.apk`. It needs the Android module (Unity Hub > Installs > Add modules). Not built or tried on a phone yet.

## Credits

- Animations: Universal Animation Library by Quaternius (CC0); run, jump, landing and slide from Mixamo (Adobe), free to use in the game, original FBX files not shared here
- Road, paving, wall and stone textures: Poly Haven (CC0)
- Hero: adapted from Microsoft Rocketbox avatars (MIT, see THIRD_PARTY_NOTICES.md)
- Police officer base body, hair, shoes and the uniform's cut, and the first hero: MakeHuman / MPFB (CC0)
- Shop places: OpenStreetMap contributors (ODbL)
- Urdu lettering: Noto Nastaliq Urdu (SIL Open Font License)
- Live weather: Open-Meteo.com (CC BY 4.0). The free service is for non-commercial use: before the game earns money, take their paid plan or another service.
- Menu font: Lilita One (SIL Open Font License, text next to the font)
- Music and sound effects: made for this game by `Blender/audio/synth.mjs`
- Voices: made with Chatterbox Multilingual (Resemble AI, MIT), Piper (MIT) and Kokoro (Apache 2.0)

Several shop boards carry the names of real businesses in FB Area, in our own lettering and without their logos. The game is not affiliated with or endorsed by them; get their permission before a public release.

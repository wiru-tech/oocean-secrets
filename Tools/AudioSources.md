# Ocean Secrets - audio sources and how to replace the placeholders

The sounds in `Assets/OceanSecrets/Audio` are **synthesized placeholders** made by `Tools/GenerateAudio.py`
(`PYTHONPATH=/e/pylibs python Tools/GenerateAudio.py`). They work, but real recordings sound much better.

## How to replace a sound
1. Download a file, convert to WAV/OGG if needed, put it in `Assets/OceanSecrets/Audio/...` (any name).
2. Open `Assets/OceanSecrets/Resources/OceanSecretsAudioLibrary.asset`, find the entry with the same id (e.g. `door_clunk`), drag the new clip into **Clip**.
3. Adjust **Volume** if needed. No code changes. Loops (`*_loop`, ambients, music) must be seamless clips.
4. Menu `OceanSecrets/Art/Step 19 - Audio library` can be re-run safely; it never overwrites a clip you replaced.

Only use CC0 / royalty-free files. Keep credits for anything that needs attribution.

## Search terms (site -> terms)
Music (pixabay.com/music, mixkit.co/free-stock-music)
| id | search |
|---|---|
| music_menu | "calm ambient underwater pad", "ocean ambient cinematic" |
| music_explore | "underwater exploration ambient", "deep sea ambient loop" |
| music_tense | "dark drone tension no melody", "suspense drone horror ambient" |
| music_repair | "hopeful tense ambient piano", "determined cinematic pulse" |
| music_triumph | "triumphant cinematic orchestral", "victory fanfare epic short" |

Ambience (freesound.org, filter License = Creative Commons 0)
| id | search |
|---|---|
| amb_ocean | "underwater ambience hum", "whale song distant", "deep ocean drone" |
| amb_station | "electrical hum room tone", "air vent loop", "submarine interior ambience" |
| amb_cave | "cave water drips", "cave wind ambience" |
| amb_wreck | "ship creak metal groan", "underwater current rumble" |
| amb_industrial | "machinery hum loop", "underwater bubbles loop", "industrial room tone" |

Effects (freesound CC0, mixkit.co/free-sound-effects, zapsplat.com free section)
| id | search |
|---|---|
| door_clunk | "heavy metal door clunk", "airlock door close" |
| airlock_flood | "water filling chamber", "flooding room water rush" |
| airlock_drain | "water draining", "pump drain gurgle" |
| suit_change | "velcro zip rustle", "suit equip" |
| sample_collect | "bubble pop", "sonar ping", "pickup ping" |
| item_pickup | "item pickup click", "ui pickup" |
| analyzer_deposit | "metal clunk", "computer beep confirm" |
| machine_hum | "machine hum loop", "computer processing hum" |
| power_failure | "power down", "electric crackle", "explosion boom distant", "alarm siren" |
| alarm_loop | "emergency alarm loop", "submarine alarm" |
| flashlight | "flashlight click", "torch switch" |
| generator_repair | "power surge", "generator start up hum" |
| research_complete | "success chime", "completion beeps" |
| o2_warn_30 / o2_warn_15 | "low oxygen beep", "warning beep short" |
| o2_depleted | "critical alarm", "alert siren" |
| o2_refill | "air hiss", "gas release" |
| step_dry | "footsteps metal floor", "boots on metal" |
| step_seabed | "footstep sand wet", "footstep gravel soft" |
| swim_loop / swim_fast_loop | "swimming underwater loop", "scuba diver bubbles" |
| shark_hum | "deep rumble low drone", "predator drone" |
| bubbles_loop | "bubbles loop", "aquarium bubbles" |
| whale_call | "humpback whale call", "whale song" |
| ui_click | "ui click", "button click soft" |
| ui_open / ui_close | "whoosh ui", "swoosh short" |
| waypoint | "ping", "sonar ping short" |

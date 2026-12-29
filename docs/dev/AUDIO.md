# Audio folders

Which sound folder is used for what. Back to the [developer notes](../DEVELOPMENT.md).

## Audio folders

The sounds live in `GameData/Lonapse/Sounds/<folder>/`. The plugin finds them by folder. "What Lonapse is
doing now" in the Debug tab names the folders with fewer clips than their target.

| Folder | Target | Used for |
|---|---|---|
| `countdown` | 12 | ten numbers, liftoff and launch cancellation, available without Piper |
| `beeps/ping`, `beeps/descent`, `beeps/stage` | 3, 2, 2 | telemetry, descent blips, stage tone |
| `beeps/landing`, `beeps/splashdown` | 1 each | optional touchdown tones |
| `beeps/quindar_in`, `beeps/quindar_out` | 1 each | MC transmission tones |
| `sfx/burst`, `sfx/loop`, `sfx/squelch` | 6, 2, 2 | blackout static, MC bed, squelch tail |
| `beeps/click_desk` | 1 | station and base radio key click |
| `beeps/headset_open`, `beeps/headset_close` | 1 each | ship and EVA radio key-up and key-down (short squelch noise) |
| `sfx/breath_loop` | 1 | helmet breathing on EVA |
| `sfx/cabin_loop`, `sfx/cabin_power_down`, `sfx/cabin_rattle` | 1 each | cabin fans and hum in IVA, power down, and panel rattling under engine thrust |
| `sfx/control_room_loop` | 1 | quiet room pickup mixed into the Mission Control mic before the radio filters |
| `beeps/roger` | 1 | roger beep at the end of a crew transmission |
| `beeps/master_alarm` | 1 | soft caution loop at high stress |
| `beeps/probe_<core>_<mood>` | 3 each | probe beeps, one folder per stock core and mood (bored, curious, happy, offended, proud, scared, sleepy) |
| `beeps/probe_data` | 3 | data stream beeps while an antenna sends science |
| `sfx/cabin_separation` | 1 | metal clunk on separation stages in IVA |
| `sfx/airlock_dock`, `sfx/airlock_undock`, `sfx/hatch_open`, `sfx/hatch_close` | 1 each | docking, undocking and EVA hatch |
| `sfx/jetpack_on`, `sfx/jetpack_off`, `sfx/jetpack_loop` | 1 each | EVA jetpack |
| `sfx/footstep`, `sfx/thud_heavy`, `sfx/thud_light`, `sfx/flag_plant` | 1 each | EVA steps, falls and planting a flag |
| `sfx/soi_change` | 1 | entering another sphere of influence |
| `sfx/contact_light`, `sfx/fuel_light`, `sfx/program_alarm` | 1 each | a landing that is read aloud: contact, low fuel (also the jetpack) and the 1202 alarm |
| `screams/<kind>_<m\|f>` | 1 each | recorded screams of the crew: `yelp`, `spin`, `fall` and `impact`, and also `gasp` and `whimper`, men and women |
| `sfx/data_saved` | 1 | a probe stores an experiment, or the crew does with the short line |

Speech is generated in game from the alternative-row category tables and optional structural columns in `Phrases/Crew` and `Phrases/Probe`.
Scene selectors in `when` preserve conversations, speaker roles, core/lineset targeting, and eligibility.
Runtime speech goes through `RadioDsp` at playback time.
With compression enabled, the ship and Mission Control microphones catch brief peaks between compressor updates.
The peak gain follows both channels together and recovers with a 4 ms time constant.
The crew gets a steep 320 to 3000 Hz band, a gentle headset capsule peak, compression and soft saturation. The cabin loop
is mixed in at -30 dB before these filters, so it stays behind the voice even when the compressor lifts the gaps
between words. The control room pickup is reduced by 12 dB. EVA uses short helmet reflections
instead of the cabin pickup. Mission Control has its own 300 to 3000 Hz receiver band, a little warmth and the quiet
control room. A weak signal moves it towards 400 to 2500 Hz with stronger compression. The room and cabin pickup
only run on a playing voice, with its volume, pause and fade. Plain intercom chats keep their cabin preset. Fan
pickup stops when the cabin has no power, also outside IVA. The existing `useDsp = False` setting falls back to
the Unity filters without the microphone pickup.

"Cabin fan noise (IVA)" adjusts the fans and power down. "Cabin thrust noise (IVA)" adjusts the engine rattle
independently. Both follow Sound effects. The rattle follows actual engine thrust,
including solid motors, and fades out after shutdown or leaving IVA. "Cabin separation noise (IVA)" controls
the metal clunk on separation stages. It plays independently of radio callouts and stops on leaving IVA. Microphone pickup has its own quieter level.

"Cabin stereo (IVA)" (`cabinStereo`, on by default) puts crew voices at their seat. `CabinStereo` takes the head of the speaker
relative to `InternalCamera` every frame, `CabinPan` turns that into a gain per ear and a high cut, and `PanDsp` applies
them as the last filter of the channel. Before the compressor and the saturation most of the difference would be evened out.
FreeIva keeps KSP in IVA mode and moves the same camera after you unbuckle, so it needs no code of its own. Your own kerbal,
kerbals on EVA or in another ship, and a speaker without a `KerbalRef` stay in the middle. Mission Control, the tower, the
countdown and probes never use it. The amounts are `cabinPanNear`, `cabinPanFar`, `cabinFarDistance`, `cabinFarDb` and
`cabinFarHz` in the tuning part of settings.cfg. With debug logging on, every placed line writes its distance and gains.

Lonapse observes the game's listener volume but never changes it when speech starts or stops.

Audio volume sliders display 0 to 100% over a saved linear gain of 0 to 2. Old saved gains are retained, so
existing audio stays at its previous level at a lower displayed percentage. Source gains above unity go through
the final soft-limited sample gain stage on every channel, after the voice effects. Fixed signal and probe chat
share remain ordinary 0 to 100% controls.

"Radio static" in Sound is the volume for all radio hiss, bursts and crackle, from the crew and Mission Control.
It works while a line plays, and 0% silences that noise. A weak signal can still make the radio sound narrower or
give it dropouts. Settings from before the single slider have their two static values combined on load.

The old `crew` and `control` clip folders remain supported for compatibility but are not shipped.

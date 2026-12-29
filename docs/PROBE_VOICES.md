# Probe voices

Every probe beep is made from a few values: a pitch, a wave (`sine triangle square saw pulse fm`), a rhythm
(`even swing stutter lazy`), a glide from note to note, the speed, the note jumps, vibrato and grit. Each of the
seven moods (happy, offended, curious, scared, sleepy, proud, bored) has its own note pattern, and a voice can bring
its own patterns too. The stock cores use prebuilt clips. Any other voice is made in the game when it first beeps.

## In the game

Fly a probe and open the Probes tab. Use "Probe voice modifier" to pick another voice for that core part,
change its sound with the sliders and arrows, or press Play to hear a mood. A change to a stock voice changes every
probe with that voice. New voice makes a copy that only that part uses. Reset voice brings back the original. All
of it is saved in `settings.cfg` and wins over what a mod sets. Own mood patterns can only be written in a config
file, but a voice you change in the window keeps them.

## In a config file

Any `.cfg` in GameData can add a voice:

```
LONAPSE_PROBE_VOICE
{
    name = myprobe          // the name parts use
    displayName = My Probe  // the subtitle name
    lines = okto            // whose lines: stayputnik okto hecs rovemate snob qbe mk2drone mpo mtm generic
    baseHz = 760            // 200 to 3000
    wave = fm
    rhythm = swing
    glide = 0.4             // 0 to 1
    speed = 1.2             // 0.5 to 2, optional (1)
    spread = 1.5            // note jumps, 0.25 to 2, optional (1)
    vibrato = 0.2           // semitones, 0 to 1, optional (0)
    buzz = 0.3              // grit, 0 to 1, optional (0)

    MOOD                    // optional, one per mood you want to replace
    {
        name = happy
        notes = 0>4 4>7 7>12:0.15     // one line: three variants at 0, +2 and -2 semitones
        length = 0.07       // note length in s when a note has none (0.1)
        gap = 0.03          // pause after each note in s (0.04)
        rhythm = true       // false: the voice rhythm does not change this pattern
        // vibrato and buzz work here too, on top of the voice values
    }
}
```

A note is `start>end:length@level`. Start and end are semitones from `baseHz` (-36 to 36), so `0>4` slides up four
semitones and a single number like `5` is a flat note. Length (0.01 to 1 s) and level (0 to 1) are optional.
`rest:0.1` adds a pause after the note before it. Up to three `notes` lines make three variants of your own.
Moods you don't write keep the stock pattern. Mistakes are written to `KSP.log` with `[Lonapse]` in front.

## Give a part a voice

A voice is only text. Lonapse makes the sound in the game, so a mod ships one `.cfg` file and no audio.
A voice named after a stock core (`okto`, `hecs` and so on) replaces that core's voice. To give any other part a
voice, add `ModuleLonapse` to it. A part author can put the `MODULE` block in the part's own config. To add it to a
part from another mod, or only when Lonapse is installed, use a Module Manager patch. See
[ModuleLonapse and Module Manager](ModuleLonapse.md) for guarded add/edit patches and selection precedence:

```
@PART[myProbeCore]:NEEDS[Lonapse]
{
    MODULE
    {
        name = ModuleLonapse
        voice = myprobe     // a stock voice or a LONAPSE_PROBE_VOICE name
        priority = 0        // with several cores on a vessel, the highest wins
        displayName = STP   // optional, the subtitle name of this part
        lines = mylines     // optional, your own lines for this probe (see below)
    }
}
```

`displayName` on the module wins over the `displayName` of the voice. So several parts can share one voice and
still show their own name in the subtitles. It may be a localization tag like `#LOC_myMod_stp`. Without it, the
part shows the name of its voice.

The stock cores get the module too, from `Patches/Lonapse_StockCores.cfg` (priority -1, so a modded core with
priority 0 or more still wins). Module Manager is not required: without it that patch does nothing and the stock
cores keep the same voices from Lonapse's own list. With MM, a patch of yours can run `:AFTER[Lonapse]` to change a
stock core's voice.

The module is saved in craft and save files like any part module. If you remove Lonapse, KSP writes a warning about
the missing module to its log. Nothing else happens.

## Your own lines for a probe

The probe talk (Mission Control and the probe) is written per stock core. A mod or a player can add a set of lines of
their own, a lineset, without Module Manager:

1. Register it with a `LONAPSE_PROBE_LINES` node in any `.cfg`. `name` is a to z, 0 to 9 and `_` (at most 32
   characters, not `any` and not a stock core). `displayName` is optional.
2. Write the lines in a table with the format of `GameData/Lonapse/Phrases/Probe/personalities.tsv` and put the name
   in the `core` column on the scene's first row. A mod puts the file in `GameData/<Mod>/Lonapse/Probe/*.tsv`. For your own game,
   `GameData/Lonapse/Phrases/Probe/` accepts these scene tables too; the older `Extra/` location remains supported. Use Reload lines after a table change; restart KSP for new config registrations.
3. Give a probe the lines with `lines = <name>` in a `LONAPSE_PROBE_VOICE` or on `ModuleLonapse`. The module wins over
   the voice, except for a voice you picked yourself in the Lonapse window. There the Lines button steps through your
   linesets after the stock cores.

Piper speaks the Spanish text and shows the matching English subtitle. Probe rows select a beep mood and show
subtitles such as `[beeps happily]`. `{probe}` in both languages resolves to the probe's display name. Custom
linesets retain their existing selection and weighting. See [ModuleLonapse](ModuleLonapse.md) for MM patches and lineset setup, and
[Unified dialogue](API.md#one-alternative-per-row) for the base columns, optional scene fields, and scene selectors.


[Writing your own lines](WRITING_LINES.md) walks through an example of such a table.

# Director Mode

Write a custom dialogue scene and play it line by line. The kerbals, Mission Control and the probe only say your lines,
at the moment you want.

## Quick start

1. Open the settings window with the antenna button and go to the **Director** tab.
2. Press **Example** for a small scene with your own kerbals, or **New** for an empty one.
3. Press **Edit** at a line to change it. The bar at the bottom explains the option under your mouse.
4. Press the big **Turn scene on** button in a flight. Until you do that, the normal chatter goes on and your lines
   don't play.
5. Press **Next** or Alt+O to play the scene step by step, or **Autoplay the whole scene**.

You can also write a scene at the Space Center. It only plays in a flight.

While a scene is on, all automatic talk is quiet. Engines, cabin sounds, breathing and cockpit warnings stay. Turn the
scene off to get the normal chatter back.

## Playing a scene

| Button | What it does |
|---|---|
| Previous | Goes back one step and plays it |
| Next | Plays the next line right away and cuts off whoever still talks |
| Repeat | Plays the last step again |
| Pause | Holds the voices in the middle of a word. The game goes on |
| Stop | Stops and goes back to the line where you started |
| Autoplay | Plays every line from the first to the last. "Silence in autoplay" sets the pause between them |
| Save subtitles (.srt) | Saves the subtitles of what you just played, see below |

Every button can have a hotkey, and so can every line. Only Next has one from the start, Alt+O. The keys also work with
F2. KSP doesn't know about these keys, so pick one that the game doesn't use. KSP uses O for the helmet on EVA, for
example.

F2 hides the subtitles too, unless you turn on "Keep subtitles with F2".

A quickload or a revert goes back to the line where you started, like Stop. When you switch to a ship far away, the line
that played stops and Next plays it again.

## Subtitles for a video

Record with F2 and put the subtitles on in your video editor, so you can pick the font and fix a typo later.

1. Play your scene. The take starts at the first line you play, after you turn the scene on, press Stop or start Autoplay.
2. Press **Save subtitles (.srt)**. You find `take 1.srt` in the folder of your scene, and the next take gets the next number.
3. Import it in your video editor and put it where the first line starts.

The file has the real times, also when you skipped a line or paused. Every subtitle starts with the name of who talks.
Lines that talk through each other also overlap in the file, and not every editor likes that. A Preview is not in it.

## The options of a line

| Option | What it does |
|---|---|
| Who says it | Mission Control, the probe core of your ship by its name, or a kerbal on your ship or on one within 2.3 km. At the Space Center you can pick every kerbal in your save |
| Text | What they say, in English. Lonapse makes the loñapsE itself. A probe only beeps, so there the text is the subtitle |
| Emotion | What the face shows. This goes before everything that happens in the flight. "Follow the flight" leaves the face alone |
| Voice | Goes along with the emotion, or you pick calm, tense, scared or sad. English voices have no sad |
| Voice stress | Makes the voice higher, louder and rougher |
| Sound | Radio, or the clear intercom in the cabin |
| Mood of the beep | How a probe sounds |
| Starts | When the line comes, see below |
| Key | Plays this line at any moment |

**On your key** waits for Next or the key of the line. **By itself** comes when everybody is silent, after the wait you
set. **During** talks through the line before it. With "Interrupt the others" on, whoever talks stops when it starts.
Nobody talks through anybody else unless you pick During.

**Preview** plays one line without changing your place in the scene. You can add and change lines while a scene is on.
Lonapse makes the new voice about a second after you stop typing.

A scene can have somebody who isn't there, for example after you switch to another ship. The line then says "not here". You
still hear that kerbal, but a probe line is skipped when your ship has no probe core.

## Example scene

The Example button makes a scene with the kerbals of your own save. There is also a scene file to look at in
[example_scene/scene.cfg](example_scene/scene.cfg). To play that one, copy the `example_scene` folder to
`LonapseDirector` in your KSP folder and restart KSP. It uses Jebediah and Valentina, so pick other kerbals if your save
doesn't have them.

This is what happens in it:

1. Press Next. Mission Control asks how the view is, and Jeb answers by himself half a second later.
2. Press Next. Val is worried about the ground, on the intercom.
3. Press Next or Alt+1. Jeb is sure that it's fine, but 1.8 seconds into his line Val interrupts him. She is scared and
   her voice is stressed. The probe beeps right after her.

## The scene file

Scenes save by themselves in `LonapseDirector/<scene>/scene.cfg`, next to `GameData`. An update of Lonapse never deletes
them. To share a scene, share its folder. Lonapse reads the scenes once, so restart KSP after you copy or change a file
by hand.

You never have to edit the file, but you can. One `LINE` looks like this:

```
LINE
{
    speaker = kerbal              // control, probe or kerbal
    kerbal = Valentina Kerman     // the full name, only for a kerbal
    text = Pull up, pull up!      // at most 300 characters, without { } |
    emotion = scared              // none follows the flight
    voice = auto                  // auto, calm, tense, scared or sad
    key = None                    // like LeftAlt+Alpha1, with the key names of Unity
    start = with                  // key, after (By itself) or with (During)
    delay = 1.8                   // seconds, 0 to 10
    shake = 0.8                   // Voice stress, 0 to 1
    intercom = True               // False is the radio
    cut = True                    // Interrupt the others, only with start = with
}
```

The emotions are `happy`, `excited`, `relieved`, `doubtful`, `focused`, `bored`, `worried`, `scared`, `sad` and `angry`.
A probe line also has `mood`, which is `happy`, `offended`, `curious`, `scared`, `sleepy`, `proud` or `bored`. A value
that Lonapse doesn't know becomes the normal one.

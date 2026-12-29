# Action groups and contracts

Two places where you type a line in the game yourself. For a whole scene of your own there is
[Director Mode](DIRECTOR.md).

## Action groups

Your kerbals and Mission Control can call out action groups. Press the gear key and somebody says "Landing gear
deployed." in loñapsE, with the subtitle.

Click the antenna button on the toolbar in the VAB or SPH to set it up for the craft you are building.

- Pick an action group. Abort, Gear, Lights, Brakes, RCS, SAS and Custom 1 to 10 are supported.
- Add as many lines as you like. Each press picks one at random, and never the same line twice in a row.
- Per line you choose who says it (Mission Control, any kerbal or one kerbal) and how (radio or intercom).
- Gear, Lights, Brakes, RCS and SAS know on from off, so a line can be for one of the two.
- Write your own text or choose a preset. Preview plays the line with the voice and the radio sound of a flight.
- Mission Control replies to every built-in line a kerbal says on the radio. For a custom line you type the reply
  yourself, leave it empty for a standard "Copy that.", or switch the reply off.

The lines are stored in the craft itself, so they come along when you save, load, launch and quicksave. A craft
you never set up uses the built-in lines for Abort, Gear and Lights. The built-in lines for Brakes, RCS and SAS
are there but switched off, because those groups change all the time in a normal flight.

A probe has no kerbal to say a line, so the window has a second tab, Probe beeps. It works the same way as the
voicelines. Every action group has its own list of beeps and you can add as many as you like, write your own or
choose a preset, switch one off or delete it. Per beep you choose the mood, the words of the subtitle (like
"[beeps gear down]") and, for Gear, Lights, Brakes, RCS and SAS, if it is for on, off or both. One of the beeps that
fit is picked at random. Mission Control can reply to a beep too. You type the reply yourself, leave it empty for a
standard "Copy that.", or switch the reply off. Preview plays the beep of the probe core on your craft. On a craft
without crew a beep plays instead of the voicelines. A group without a beep still plays its Mission Control lines.
A craft you never set up beeps for Abort, Gear and Lights. The built-in beeps for Brakes, RCS and SAS are there but
switched off.

The Crew tab of the settings window has the switches for this feature and the quiet time per action group.

Good to know:

- The lines need a command pod or probe core on the craft. They are stored in those parts.
- Type your lines in English. Lonapse puts them into Spanish with its own word list before the voice turns them into
  loñapsE, and the window shows the Spanish it will say. It goes word by word, so it is rough Spanish. A word
  it does not know is said as typed, and a name in the middle of a sentence stays a name.
- A group with nothing bound to it stays silent. RCS and SAS always count, they switch the craft itself.
- Mission Control only replies when there is a signal, and never to a line on the intercom.
- A probe never speaks as a kerbal. Mission Control lines still play on a probe when there is a signal.
- When the kerbal of a line is not aboard, another kerbal says it. Without crew a kerbal line stays silent.
- The preview has no key clicks and no static. In flight the line gets both.

## Contracts

Mission Control can say something of its own when a contract is finished or failed. A contract pack, or you, can
add a short `LONAPSE_CONTRACT_LINE` node with an English line for one of its contract types. That also works for
Contract Configurator packs. Lonapse makes the loñapsE itself. See
[docs/api/example_contract_lines.cfg](api/example_contract_lines.cfg).

You can also give your own contracts lines. When you accept a contract in Mission Control, Lonapse asks what
Mission Control should say when it's finished, and if you like when it fails. `<funds>`, `<science>` and
`<rep>` say the rewards, or in a failed line what it costs. `<vessel>` and `<body>` say your vessel and where it is. Leave a line empty for the usual lines. During a
flight the **Contracts** tab shows your active contracts, where you can change the lines and try them. The lines
are saved with your game. "Don't ask again" stops the question, the Contracts tab turns it back on. The lines also play at the Space Center, like when a contract finishes because you recover a vessel.

Want the same line for every contract? Type it once under **Lines for every contract** at the top of the Contracts
tab, or tick "Use these lines for every contract" in the question at Mission Control. Those lines play for every
contract. A contract that doesn't pay a value says 0 for it. A line you give one contract plays instead, and so does a
line of a contract pack, unless you tick "Also play these instead of the lines of contract packs and mods". They are
saved with your game too and stay when contracts end.

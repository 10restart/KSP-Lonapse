# Contributing to Lonapse

Thanks for wanting to help! Bug reports, ideas, dialogue lines and code are all welcome.

## Bugs and ideas

Open an [issue](https://github.com/D3rpyy/KSP-Lonapse/issues/new/choose) and pick a form. For a bug, please add your
`KSP.log`. Lines from this mod start with `[Lonapse]`.

## Pull requests

- Planning something big? Open an issue first, so we can talk about it before you put a lot of time in it.
- Keep a pull request to one thing and branch from `main`.
- Tell me what you changed, and whether you tried it in the game.
- Run the tests before you send it. GitHub also runs them on every pull request.
- A change for the crew often needs the same change for probes, so check both.
- You don't have to change the version, the DLL or anything else that `package.sh` makes. I do that for a release.

## Tests

```bash
bash tests/run.sh
```

You need Mono (`mcs` and `mono`) and Python 3, but not KSP. This also checks the dialogue tables. On Windows, use WSL
or Git Bash with Mono.

To build the mod itself you do need your own KSP 1.12 install. [Building](docs/DEVELOPMENT.md#building) explains how to
set that up. `./build.sh` compiles the mod and installs it in your game.

## Dialogue lines

The lines are in `GameData/Lonapse/Phrases`. Every row has the Spanish line and its English subtitle. Write normal
Spanish, Lonapse turns the words around by itself.

[Writing your own lines](docs/WRITING_LINES.md) explains the tables and the [API guide](docs/API.md) has every column and
condition. After a change you can check only the tables with `python3 tools/validate_dialogue.py`.

A line should only play when it's true. Don't let a kerbal talk about a planted flag if there might not be one.

## Sounds

Only add a sound that you made yourself or that has a license that allows it, and put the source and the license in
[audio/CREDITS.md](audio/CREDITS.md). Never use sounds or code from Chatterer.

## Where everything is

| Folder | What's in it |
|---|---|
| `src/` | The plugin |
| `GameData/Lonapse/` | What players get, with the dialogue in `Phrases` |
| `audio/` | The scripts and recordings that the sounds are made from |
| `docs/` | The guides for players and mod authors, and `dev` for how everything works |
| `tests/` | The offline tests, and a small test mod in `ingame` |
| `tools/` | Checks and generators for the tables, the changelog and the fonts |
| `runtime/` | The licenses of the speech program and the voices |

## License

Your code goes in under the [MIT license](LICENSE), and your lines and sounds under [CC BY 4.0](LICENSE-CC-BY-4.0). A
recording from somebody else keeps its own license.

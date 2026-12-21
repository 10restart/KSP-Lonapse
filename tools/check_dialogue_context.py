"""Check shipped dialogue for context conflicts. Use --review for wording that needs human judgment."""
import argparse
import csv
from pathlib import Path
import re
import sys

BASE = Path(__file__).resolve().parents[1] / 'GameData/Lonapse/Phrases'
GROUP = re.compile(r"\b(you two|you both|both of us|my copilot|my co-pilot|rest of (?:the|my) crew|your crewmates|everyone aboard)\b", re.I)
NAMES = re.compile(r"\b(Jeb(?:ediah)?|Bill|Bob|Valentina|Kerman|Kerbin|Mun|Minmus|Duna|Eve|Laythe|Jool|Moho|Dres|Eeloo|Vall|Bop|Pol|Tylo|Ike|Gilly)\b")
EQUIPMENT = {'has_solar': r'solar (?:panel|array)s?', 'has_rcs': r'RCS thrusters?', 'has_legs': r'landing legs?'}


def findings(row, first, probe, review):
    text = row['english']
    when = first['when'].split()
    trigger = first['trigger']
    solo = 'crew=1' in when or trigger.endswith('_alone')
    if solo and (row['speaker'] == 'kerbal_b' or GROUP.search(text)):
        yield 'solo scene needs another crew member'
    if 'has_air=0' in when and re.search(r'\b(in the atmosphere|air resistance|wind is|aerodynamic drag)\b', text, re.I):
        yield 'atmosphere in vacuum'
    if 'orbit' in when and 'landed' not in when and re.search(r"\b(standing on the ground|parked on the surface|wheels on the ground)\b", text, re.I):
        yield 'surface activity in orbit'
    if not review:
        return
    if 'has_legs=1' not in when and re.search(r'\b(thank you, legs|good work, legs|the legs are holding|those legs are worth|legs are slipping)\b', text, re.I):
        yield 'check has_legs'
    if not solo and first['channel'] == 'radio' and 'crew>=2' not in when and (GROUP.search(text) or 'all of you' in text.lower()):
        yield 'check crew count'
    if probe and re.search(r"\b(our pilot|your crew|my crewmates|the crew aboard|our crew)\b", text, re.I):
        yield 'check probe crew'
    if NAMES.search(text) and first['body'] in ('', 'any'):
        yield 'check literal name'
    for condition, pattern in EQUIPMENT.items():
        if condition == 'has_solar' and first['topic'] == 'solar':
            continue
        if condition + '=1' not in when and re.search(r'\b' + pattern + r'\b', text, re.I):
            yield 'check ' + condition


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--review', action='store_true')
    args = parser.parse_args()
    errors = rows = 0
    for path in sorted(BASE.glob('*/*.tsv')):
        first = {}
        with path.open(encoding='utf-8') as stream:
            for n, row in enumerate(csv.DictReader(stream, delimiter='\t'), 2):
                if not row.get('english') or row['id'].startswith('#'):
                    continue
                rows += 1
                head = first.setdefault(row['scene'] or row['id'], row)
                params = row, head, path.parent.name == 'Probe'
                hard = set(findings(*params, False))
                errors += len(hard)
                for issue in findings(*params, args.review):
                    label = 'error' if issue in hard else 'review'
                    print(f'{path.relative_to(BASE)}:{n} {label} {issue} [{row["scene"]}] {row["english"]}')
    print(f'Dialogue context: {rows} rows, {errors} errors')
    return int(errors > 0)


if __name__ == '__main__':
    sys.exit(main())

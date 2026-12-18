"""Generate the player-action potency table from the 7.58 tooltip dumps.

Usage:
    python potency_table.py <game-sheets dir> <output .cs>

The game-sheets dir holds one <JOB>.md per class/job (ActionTransient tooltip text, traits folded
in) and _statuses.tsv. Only jobs are read; classes repeat their jobs' actions at low level. Each
tooltip is resolved for the ultimate sync levels 70/80/90/100 (<if([level>=N],A,B)> and
<if([job==N],A,B)>, nested) and parsed for the phrases below. A damaging tooltip nothing parses is
listed at the end of the output for a hand override (Potencies.Overrides in Potencies.cs).

    with a potency of N                       direct potency (first one)
    N when executed from a target's rear|flank
    <Label> Potency: N                        conditional potency (Combo / Rear / Flank / a status)
    for the first enemy, and X% less for all remaining enemies
    ... damage over time / Potency: N ... Duration: Ns
    Cure Potency: N                           heal on the hit targets, or a HoT under "over time"
    X% of the amount of HP restored           barrier
    Increases damage dealt / critical hit rate / direct hit rate / damage taken by N%
    Guarantees a critical hit, critical direct hit

A pet's or clone's numbers live in its owner's tooltip under a label ("Akh Morn Effect: ...",
"Simulacrum Attack Potency: N"). PET_LABELS names the pet-side actions each label is for, with the
levels each is played at; their rows are added under the pet's action id, and the owner's action is
listed in PetOrders so its own ActionEffect carries none of them.
"""
import itertools
import os
import re
import sys

LEVELS = (70, 80, 90, 100)
JOBS = ['PLD', 'WAR', 'DRK', 'GNB', 'WHM', 'SCH', 'AST', 'SGE', 'MNK', 'DRG', 'NIN', 'SAM', 'RPR', 'VPR',
        'BRD', 'MCH', 'DNC', 'BLM', 'SMN', 'RDM', 'PCT']

# (job, owner action, label in its tooltip, [(pet action, from level, below level)]). The levels are
# the ones the sim plays each pet action at (PartyPets.Jobs): the egis' forms swap at 90, the
# simulacrum's Flood of Shadow and Carve and Spit give way to Shadowbringer at 90 and Disesteem at 100.
# Bunshin's shadow answers each weaponskill with its own action from 80, the Raiju from 90, and plays
# Phantom Kamaitachi's damage itself.
ANY = (0, 999)
PET_LABELS = [
    ('SMN', 7429, 'Akh Morn', [(7449, *ANY)]),
    ('SMN', 25805, 'Inferno', [(25849, 0, 90)]),
    ('SMN', 25806, 'Earthen Fury', [(25850, 0, 90)]),
    ('SMN', 25807, 'Aerial Blast', [(25851, 0, 90)]),
    ('SMN', 25838, 'Inferno', [(25852, 90, 999)]),
    ('SMN', 25839, 'Earthen Fury', [(25853, 90, 999)]),
    ('SMN', 25840, 'Aerial Blast', [(25854, 90, 999)]),
    ('SCH', 16537, 'Whispering Dawn', [(803, *ANY), (16550, 80, 999)]),
    ('SCH', 16543, 'Fey Blessing', [(16544, *ANY)]),
    ('SCH', 16546, 'Consolation', [(16547, *ANY)]),
    ('MCH', 2864, 'Volley Fire', [(2891, *ANY)]),
    ('MCH', 7415, 'Rook Overload', [(7416, *ANY)]),
    ('MCH', 16502, 'Pile Bunker', [(16503, *ANY)]),
    ('DRK', 16472, 'Simulacrum Attack', [(17904, *ANY), (38512, *ANY), (17907, 0, 90), (17908, *ANY), (17909, *ANY), (17915, 0, 100)]),
    ('DRK', 16472, 'Shadowbringer', [(25881, 90, 999)]),
    ('DRK', 16472, 'Disesteem', [(36933, 100, 999)]),
    ('NIN', 16493, 'Melee Attack', [(17413, 80, 999), (17414, 80, 999), (17415, 80, 999), (17417, 80, 999), (25878, 90, 999), (25879, 90, 999)]),
    ('NIN', 16493, 'Ranged Attack', [(17418, 80, 999)]),
    ('NIN', 16493, 'Area Attack', [(17419, 80, 999), (17420, 80, 999)]),
    ('NIN', 25774, 'Your shadow', [(25775, 80, 999)]),
]


# ---- condition resolution -------------------------------------------------------------------

def split_args(s, i):
    """Splits the comma-separated args of an <if(...)> starting at s[i] (just after '<if(').
    Returns (args, index after the closing ')>')."""
    args, depth, cur = [], 0, []
    while i < len(s):
        if s.startswith('\\,', i):
            cur.append('\\,')
            i += 2
            continue
        if s.startswith('<if(', i):
            depth += 1
            cur.append('<if(')
            i += 4
            continue
        if s.startswith(')>', i):
            if depth == 0:
                args.append(''.join(cur))
                return args, i + 2
            depth -= 1
            cur.append(')>')
            i += 2
            continue
        c = s[i]
        if c == ',' and depth == 0:
            args.append(''.join(cur))
            cur = []
        else:
            cur.append(c)
        i += 1
    raise ValueError('unterminated <if(')


def holds(cond, level, job):
    m = re.fullmatch(r'\[level>=(\d+)\]', cond)
    if m:
        return level >= int(m.group(1))
    m = re.fullmatch(r'\[job==(\d+)\]', cond)
    if m:
        return job == int(m.group(1))
    raise ValueError(f'unknown condition {cond}')


def resolve(s, level, job):
    out, i = [], 0
    while i < len(s):
        if s.startswith('<if(', i):
            args, end = split_args(s, i + 4)
            cond, a, b = args[0], args[1], args[2] if len(args) > 2 else ''
            out.append(resolve(a if holds(cond, level, job) else b, level, job))
            i = end
        else:
            out.append(s[i])
            i += 1
    return ''.join(out).replace('\\,', ',')


# ---- sheets ----------------------------------------------------------------------------------

def read_statuses(path):
    names = {}
    with open(path, encoding='utf-8') as f:
        next(f)
        for line in f:
            cols = line.rstrip('\n').split('\t')
            if len(cols) > 1 and cols[1]:
                names.setdefault(cols[1].lower(), []).append(int(cols[0]))
    return names


def read_job(path):
    with open(path, encoding='utf-8') as f:
        lines = f.read().splitlines()
    m = re.match(r'# .* \((\w+)\) id=(\d+) parent=(\d+)', lines[0])
    job = int(m.group(2))
    actions, cur, section = [], None, None
    for line in lines[1:]:
        if line.startswith('## '):
            section = line[3:].strip()
            cur = None
            continue
        if section != 'Actions':
            continue
        if line.startswith('### '):
            head = re.match(r'### (\d+) (.*?) \| lv(\d+) \| cat=(\w+)', line)
            cur = {'id': int(head.group(1)), 'name': head.group(2), 'cat': head.group(4), 'text': ''}
            actions.append(cur)
        elif cur is not None and line.strip():
            cur['text'] += (' / ' if cur['text'] else '') + line.strip()
    return job, actions


# ---- parsing -----------------------------------------------------------------------------------

def num(pattern, text):
    m = re.search(pattern, text)
    return int(m.group(1)) if m else 0


class Unresolved(Exception):
    pass


def parse(text, statuses, action_name):
    # Resolved tooltips write thousands with a comma ("1,300").
    text = re.sub(r'(?<=\d),(?=\d{3}\b)', '', text)
    segs = [s.strip() for s in text.split(' / ')]
    row = {'potency': num(r'with a potency of (\d+)', text), 'falloff': num(r'for the first enemy, and (\d+)% less for all remaining', text),
           'dot': 0, 'dot_s': 0, 'cure': 0, 'hot': 0, 'hot_s': 0, 'barrier': num(r'(\d+)% of the amount of HP restored', text),
           'variants': [], 'crit': None, 'dh': None, 'buffs': [], 'skipped': []}
    if re.search(r'delivers a critical direct hit|as a critical direct hit', text, re.I):
        row['crit'] = row['dh'] = []
    i = 0
    while i < len(segs):
        seg = segs[i]
        m = re.fullmatch(r"(\d+) when executed from a target's (rear|flank)\.?", seg)
        if m:
            row['variants'].append((int(m.group(1)), m.group(2).capitalize(), False, [], ''))
        elif re.search(r'damage over time', seg, re.I) and not row['dot']:
            for j in range(i + 1, min(i + 4, len(segs))):
                pm = re.fullmatch(r'Potency: (\d+)', segs[j])
                if pm:
                    row['dot'] = int(pm.group(1))
                    row['dot_s'] = num(r'Duration: (\d+)s', ' / '.join(segs[j:j + 3]))
                    break
        elif re.search(r'healing over time|gradually restores|regen', seg, re.I) and not row['hot']:
            for j in range(i, min(i + 4, len(segs))):
                cm = re.search(r'Cure Potency: (\d+)', segs[j])
                if cm:
                    row['hot'] = int(cm.group(1))
                    row['hot_s'] = num(r'Duration: (\d+)s', ' / '.join(segs[j:j + 3]))
                    i = j
                    break
        else:
            cm = re.fullmatch(r'Cure Potency: (\d+)', seg)
            lm = re.fullmatch(r"(.+?) Potency: (\d+)", seg)
            if cm and not row['cure'] and re.match(r'(Instantly )?[Rr]estores', segs[0]):
                row['cure'] = int(cm.group(1))
            elif lm and not lm.group(1).endswith('Cure') and not cm:
                label = lm.group(1)
                try:
                    row['variants'].append(variant(int(lm.group(2)), label, statuses, action_name))
                except Unresolved as e:
                    # Kept with no statuses: Potencies.LabelConditions may decide it (a gauge value).
                    positional, combo, name = e.args[0]
                    row['variants'].append((int(lm.group(2)), positional, combo, None, name))
                    row['skipped'].append(name)
            gm = re.fullmatch(r'(?:(.+?) (?:Form )?Bonus: )?Guarantees (?:a|that next weaponskill is a) critical (direct )?hit\.?', seg)
            if gm:
                cond = condition_statuses(gm.group(1), statuses) if gm.group(1) else []
                if cond is not None and 'next weaponskill' not in seg:
                    row['crit'] = cond
                    if gm.group(2):
                        row['dh'] = cond
        buff(seg, row, statuses)
        i += 1
    return row


def pet_text(text, label):
    """The segments of an owner's resolved tooltip that give `label`'s numbers, phrased as the pet
    action's own tooltip; None where that level's tooltip has no such label."""
    segs = [s.strip() for s in text.split(' / ')]
    body = None
    for i, seg in enumerate(segs):
        m = re.match(r'(.+?) Effect: (.*)', seg)
        if m and label in m.group(1).split('/'):
            body = [m.group(2)] + [s for s in itertools.takewhile(lambda s: re.match(r'(Cure Potency|Duration): ', s), segs[i + 1:])]
        elif seg.startswith(label + ' Potency: '):
            body = ['Deals damage with a potency of ' + seg[len(label) + len(' Potency: '):]]
        elif seg.startswith(label + ' deals '):
            body = ['Deals ' + seg[len(label) + len(' deals '):]]
        elif f'using {label},' in seg:
            body = [seg]
        if body:
            break
    if body is None:
        return None
    # The owner's tooltips write thousands with a comma ("1,300").
    return re.sub(r'(?<=\d),(?=\d{3}\b)', '', ' / '.join(body))


def condition_statuses(label, statuses):
    for name in (label, label + ' Form'):
        if name.lower() in statuses:
            return statuses[name.lower()]
    return None


def variant(potency, label, statuses, action_name):
    positional = 'None'
    m = re.match(r'(Rear|Flank) (.*)', label)
    if m:
        positional, label = m.group(1), m.group(2)
    combo = False
    if label == 'Combo':
        return (potency, positional, True, [], label)
    m = re.match(r'(.*) Combo$', label)
    if m:
        combo, label = True, m.group(1)
    if label == 'Enhanced':
        label = 'Enhanced ' + action_name
    ids = condition_statuses(label, statuses)
    if ids is None:
        raise Unresolved((positional, combo, label))
    return (potency, positional, combo, ids, label)


def buff(seg, row, statuses):
    low = seg.lower()
    if re.search(r'weaponskill attacks are critical and direct hits|guaranteeing they are critical and direct hits|next weaponskill is a critical direct hit', low):
        row['buffs'].append(('WeaponskillCritDirectHit', 100, None))
        return
    if 'ensures critical damage for first weaponskill' in low:
        row['buffs'].append(('WeaponskillCrit', 100, None))
        return
    m = re.search(r'by (\d+)%', seg)
    if not m:
        return
    pct = int(m.group(1))
    label = None
    lm = re.match(r'(.+?) Effect: ', seg)
    if lm:
        label = lm.group(1)
    gm = re.search(r'Grants ([^,]+?), increasing', seg)
    if gm:
        label = re.sub(r' to (self|target|all|nearby).*', '', gm.group(1))
    low = seg.lower()
    if re.search(r'(increases|increasing) damage dealt', low) and 'reduc' not in low:
        kind = 'Damage'
    elif 'critical hit rate' in low and ('increases' in low or 'increasing' in low):
        kind = 'CritRate'
    elif 'direct hit rate' in low and ('increases' in low or 'increasing' in low):
        kind = 'DirectHitRate'
    elif re.search(r'increases? (the )?damage taken|damage taken by (target|enemies)[^.]*increase', low):
        kind = 'DamageTaken'
    else:
        return
    row['buffs'].append((kind, pct, label))


# ---- output --------------------------------------------------------------------------------------

def cs_ids(ids):
    if ids is None:
        return 'null'
    return '[' + ', '.join(str(x) for x in ids) + ']'


def cs_str(s):
    return '"' + (s or '').replace('\\', '\\\\').replace('"', '\\"') + '"'


def cs_row(r):
    parts = [f'Potency: {r["potency"]}'] if r['potency'] else []
    for key, name in (('falloff', 'Falloff'), ('dot', 'Dot'), ('dot_s', 'DotSeconds'), ('cure', 'Cure'), ('hot', 'Hot'),
                      ('hot_s', 'HotSeconds'), ('barrier', 'Barrier')):
        if r[key]:
            parts.append(f'{name}: {r[key]}')
    if r['variants']:
        parts.append('Variants: [' + ', '.join(
            f'new({p}, Positional.{pos}, {str(c).lower()}, {cs_ids(ids)}, {cs_str(label)})' for p, pos, c, ids, label in r['variants']) + ']')
    if r['crit'] is not None:
        parts.append(f'CritUnder: {cs_ids(r["crit"])}')
    if r['dh'] is not None:
        parts.append(f'DirectHitUnder: {cs_ids(r["dh"])}')
    if r['buffs']:
        parts.append('Buffs: [' + ', '.join(f'new(BuffKind.{k}, {p}, {cs_str(l)})' for k, p, l in r['buffs']) + ']')
    return 'new(' + ', '.join(parts) + ')'


def useful(r):
    return any((r['potency'], r['dot'], r['cure'], r['hot'], r['variants'], r['buffs'], r['crit'] is not None))


def main(sheets, out):
    statuses = read_statuses(os.path.join(sheets, '_statuses.tsv'))
    rows, per_job, unparsed, skipped = {}, {}, [], []
    owners = {}
    for code in JOBS:
        job, actions = read_job(os.path.join(sheets, code + '.md'))
        for action in actions:
            owners[(code, action['id'])] = (job, action)
            bands = [parse(resolve(action['text'], lv, job), statuses, action['name']) for lv in LEVELS]
            text100 = resolve(action['text'], 100, job)
            if not any(useful(b) for b in bands):
                if re.search(r'^(Delivers an attack|Deals [a-z ]*damage)', text100) and 'damage over time' not in text100:
                    unparsed.append(f'{code} {action["id"]} {action["name"]}')
                continue
            for b in bands:
                skipped.extend(f'{code} {action["id"]} {action["name"]}: "{s}"' for s in b['skipped'])
            emitted = [cs_row(b) for b in bands]
            key = action['id']
            if key in rows and rows[key] != emitted:
                per_job[(job, key)] = (emitted, action['name'])
            else:
                rows.setdefault(key, emitted)
                rows.setdefault(('name', key), action['name'])

    resolved, orders = set(), set()
    for code, owner_id, label, pets in PET_LABELS:
        job, action = owners[(code, owner_id)]
        texts = [pet_text(resolve(action['text'], lv, job), label) for lv in LEVELS]
        if not any(texts):
            raise ValueError(f'{code} {owner_id} {action["name"]}: no "{label}" in its tooltip')
        for pet_id, since, below in pets:
            bands = [parse(t if t and since <= lv < below else '', statuses, label) for t, lv in zip(texts, LEVELS)]
            if not any(useful(b) for b in bands):
                raise ValueError(f'{code} {owner_id} {action["name"]}: "{label}" gives {pet_id} nothing')
            if pet_id in rows:
                raise ValueError(f'pet action {pet_id} is already a row')
            rows[pet_id] = [cs_row(b) for b in bands]
            rows[('name', pet_id)] = f'{label} ({action["name"]}\'s tooltip)'
        resolved.add(f'{code} {owner_id} {action["name"]}: "{label}"')
        orders.add(owner_id)
    skipped = [s for s in skipped if s not in resolved]

    def bands_cs(emitted):
        return f'Same({emitted[0]})' if len(set(emitted)) == 1 else 'Bands(' + ', '.join(emitted) + ')'

    lines = ['// <auto-generated>', '// tools/potency_table.py from the 7.58 tooltips (game-sheets-7.58). Do not edit by hand:',
             '// regenerate, or add a row to Potencies.Overrides (Potencies.cs).', '// </auto-generated>', '', 'using System.Collections.Generic;', '', 'namespace AnoMech.Core.UserActions;', '',
             'internal static partial class Potencies', '{', '    // Bands: 70, 80, 90, 100.',
             '    private static Dictionary<uint, PotencyRow[]> Generated() => new()', '    {']
    for key in sorted(k for k in rows if not isinstance(k, tuple)):
        lines.append(f'        [{key}] = {bands_cs(rows[key])},   // {rows[("name", key)]}')
    lines += ['    };', '', '    // Where one job\'s tooltip differs from the first job\'s for the same action.',
              '    private static Dictionary<(byte Job, uint Action), PotencyRow[]> GeneratedByJob() => new()', '    {']
    for (job, key), (emitted, name) in sorted(per_job.items()):
        lines.append(f'        [({job}, {key})] = {bands_cs(emitted)},   // {name}')
    lines += ['    };', '', '    // Owner actions whose tooltip numbers are their pet\'s action\'s (the rows above under the pet\'s id).',
              '    private static HashSet<uint> PetOrders() => [' + ', '.join(str(o) for o in sorted(orders)) + '];', '}', '']
    if unparsed or skipped:
        lines.append('// Damaging tooltips with no parsed potency:')
        lines += [f'//   {u}' for u in sorted(set(unparsed))]
        lines.append('// Labeled potencies naming no status (kept for Potencies.LabelConditions):')
        lines += [f'//   {s}' for s in sorted(set(skipped))]
        lines.append('// Labeled potencies resolved to pet actions (PET_LABELS):')
        lines += [f'//   {s}' for s in sorted(resolved)]
        lines.append('')
    with open(out, 'w', encoding='utf-8', newline='\r\n') as f:
        f.write('\n'.join(lines))
    print(f'{len([k for k in rows if not isinstance(k, tuple)])} actions, {len(per_job)} per-job, '
          f'{len(set(unparsed))} unparsed, {len(set(skipped))} skipped labels, {len(resolved)} pet labels -> {out}')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])

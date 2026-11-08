#!/usr/bin/env python3
"""Leader-only packet bookkeeping. Does not call agents, providers, or editors."""
import argparse
import hashlib
import json
import math
from pathlib import Path

STATES = {'queued', 'running', 'blocked', 'review', 'done', 'stale'}

def save(folder, data):
    target = folder / 'packet.json'
    tmp = folder / 'packet.json.tmp'
    tmp.write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n')
    tmp.replace(target)

def load(folder):
    return json.loads((folder / 'packet.json').read_text())

def validate(folder, data):
    errors = []
    tasks = data.get('tasks', [])
    ids = [t['id'] for t in tasks]
    if len(ids) != len(set(ids)):
        errors.append('duplicate task IDs')
    by_id = {t['id']: t for t in tasks}
    artifacts = {a['id']: a for a in data.get('artifacts', [])}
    if len(artifacts) != len(data.get('artifacts', [])):
        errors.append('duplicate artifact IDs')
    def visit(tid, stack):
        if tid in stack:
            errors.append('dependency cycle: ' + ' -> '.join(stack + [tid])); return
        for dep in by_id[tid].get('deps', []):
            if dep not in by_id:
                errors.append(f'{tid}: unknown dependency {dep}')
            else:
                visit(dep, stack + [tid])
    budget = data.get('budget', {})
    def amount(value):
        return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value) and value >= 0
    limit, spent, reserved = budget.get('limit'), budget.get('spent'), budget.get('reserved')
    valid_budget = amount(spent) and amount(reserved) and (limit is None or amount(limit))
    if not valid_budget:
        errors.append('budget amounts must be finite and nonnegative; only unknown limit may be null')
    elif limit is not None and spent + reserved > limit:
        errors.append('budget exceeded including reserved jobs')
    jobs = data.get('pending_jobs', [])
    job_ids, reserve_sum, uncertain = set(), 0, False
    for job in jobs:
        required = {'provider', 'job_id', 'task_id', 'status', 'reserved_cost', 'unit', 'requirements_revision', 'last_checked'}
        if not required <= job.keys():
            errors.append('pending job schema incomplete'); uncertain = True; continue
        key = (job['provider'], job['job_id'])
        if key in job_ids or not all(isinstance(v, str) and v.strip() for v in key):
            errors.append('duplicate/empty provider job identity')
        job_ids.add(key)
        if job['task_id'] not in by_id or job['status'] not in {'queued', 'running', 'succeeded', 'failed', 'cancelled', 'unknown'}:
            errors.append('pending job task/status invalid')
        if job['unit'] != budget.get('unit') or not job['unit']:
            errors.append('pending job unit differs from budget')
        if not job['last_checked'] or not isinstance(job['requirements_revision'], int) or job['requirements_revision'] < 1:
            errors.append('pending job needs checked timestamp and requirements revision')
        cost = job['reserved_cost']
        if cost is None or job['status'] == 'unknown':
            errors.append('pending job cost/status unresolved; reconcile before new spending'); uncertain = True
        elif not amount(cost):
            errors.append('pending job cost must be finite and nonnegative'); uncertain = True
        elif job['status'] in {'queued', 'running'}:
            reserve_sum += cost
        elif cost != 0:
            errors.append('finished job must release reservation after recording actual spend')
    if amount(reserved) and not uncertain and not math.isclose(reserved, reserve_sum, rel_tol=1e-9, abs_tol=1e-9):
        errors.append('budget reserved differs from active provider jobs')
    ownership = {}
    for t in tasks:
        visit(t['id'], [])
        if t.get('status') not in STATES or not t.get('owner'):
            errors.append(f"{t['id']}: invalid state/owner")
        for path in t.get('owned_files', []):
            if path in ownership and ownership[path] != t['owner']:
                errors.append(f'conflicting owners: {path}')
            ownership[path] = t['owner']
        if t['status'] in {'running', 'review', 'done'}:
            for dep in t.get('deps', []):
                if dep in by_id and by_id[dep]['status'] != 'done':
                    errors.append(f"{t['id']}: dependency {dep} not done")
        if t['status'] in {'running', 'review', 'done'}:
            for inp in t.get('inputs', []):
                a = artifacts.get(inp['id'])
                if not a or a.get('status') != 'current' or a.get('version') != inp['version']:
                    errors.append(f"{t['id']}: incompatible input {inp['id']}")
        if t['status'] == 'done' and not t.get('outputs'):
            errors.append(f"{t['id']}: done without outputs")
        for aid in t.get('outputs', []) if t['status'] == 'done' else []:
            a = artifacts.get(aid)
            if not a or a.get('producer') != t['id'] or a.get('status') != 'current' or a.get('requirements_revision') != t.get('required_revision'):
                errors.append(f"{t['id']}: missing/stale/incompatible output {aid}")
    for a in artifacts.values():
        path = (folder / a['path']).resolve()
        if not path.is_relative_to(folder.resolve()):
            errors.append(f"{a['id']}: artifact path escapes packet"); continue
        if a.get('status') == 'current':
            if not path.is_file():
                errors.append(f"{a['id']}: file missing")
            elif hashlib.sha256(path.read_bytes()).hexdigest() != a.get('sha256'):
                errors.append(f"{a['id']}: hash mismatch")
            if a.get('producer') not in by_id:
                errors.append(f"{a['id']}: unknown producer")
    for app, owner in data.get('leases', {}).items():
        if owner and owner not in {t.get('owner') for t in tasks}:
            errors.append(f'{app}: unknown lease owner')
    return sorted(set(errors))

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('command', choices=['init', 'status', 'check', 'revise', 'lease', 'release'])
    parser.add_argument('folder', type=Path)
    parser.add_argument('--tasks', default='')
    parser.add_argument('--reason', default='')
    parser.add_argument('--app', choices=['unity', 'blender'])
    parser.add_argument('--owner')
    args = parser.parse_args(); folder = args.folder
    if args.command == 'init':
        folder.mkdir(parents=True, exist_ok=True)
        if (folder / 'packet.json').exists() or (folder / 'brief.md').exists():
            parser.error('packet already exists; refusing overwrite')
        (folder / 'artifacts').mkdir(exist_ok=True)
        (folder / 'brief.md').write_text('# Бриф\n\nСтатус: не заполнен. См. templates.md; не начинать производство без контекста.\n')
        save(folder, {'schema': 1, 'brief_revision': 1, 'budget': {'limit': None, 'unit': None, 'spent': 0, 'reserved': 0}, 'tasks': [], 'artifacts': [], 'leases': {'unity': None, 'blender': None}, 'changes': [], 'pending_jobs': [], 'evidence': []})
        print(folder.resolve()); return
    data = load(folder)
    if args.command == 'check':
        errors = validate(folder, data)
        print('\n'.join(errors) if errors else 'PASS packet integrity (not artistic/gameplay acceptance)')
        raise SystemExit(bool(errors))
    if args.command == 'status':
        print(json.dumps({'revision': data['brief_revision'], 'tasks': [(t['id'], t['owner'], t['status']) for t in data['tasks']], 'leases': data['leases'], 'pending_jobs': data['pending_jobs'], 'budget': data['budget']}, ensure_ascii=False, indent=2)); return
    if args.command == 'revise':
        changed = set(filter(None, args.tasks.split(',')))
        known = {t['id'] for t in data['tasks']}
        if not changed or not changed <= known or not args.reason:
            parser.error('revise needs known --tasks and --reason')
        while True:
            expanded = changed | {t['id'] for t in data['tasks'] if changed.intersection(t.get('deps', []))}
            if expanded == changed: break
            changed = expanded
        data['brief_revision'] += 1
        for t in data['tasks']:
            if t['id'] in changed:
                t['status'] = 'stale'; t['required_revision'] = data['brief_revision']
        for a in data['artifacts']:
            if a['producer'] in changed: a['status'] = 'stale'
        data['changes'].append({'revision': data['brief_revision'], 'reason': args.reason, 'affected': sorted(changed)})
        save(folder, data); print('STALE ' + ', '.join(sorted(changed))); return
    if not args.app or not args.owner:
        parser.error('lease/release require --app and --owner')
    if args.owner not in {t['owner'] for t in data['tasks']}:
        parser.error('owner has no registered task')
    current = data['leases'][args.app]
    if args.command == 'lease':
        if current not in (None, args.owner): parser.error('editor already leased to ' + current)
        data['leases'][args.app] = args.owner
    else:
        if current != args.owner: parser.error('only recorded owner can release')
        data['leases'][args.app] = None
    save(folder, data); print('Recorded lease only; editor state must be checked separately')

if __name__ == '__main__':
    main()

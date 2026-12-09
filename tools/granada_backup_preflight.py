#!/usr/bin/env python3
"""Read-only preflight for Michel's Life .michelslife / cloud JSON snapshots.

No network, credentials, repair, import, or mutation. Human content and raw IDs are
never printed; only counts, health codes, and salted-in-process-free digests.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import re
import sys
from pathlib import Path
from typing import Any

MAX_BYTES = 25 * 1024 * 1024
COLLECTIONS = ('missions', 'premiumContracts', 'contracts', 'projects', 'chapters', 'goals')
STORAGE_STATE_KEY = 'vida_rpg_personal_progress_v2'
PRIVATE_STORAGE_WORDS = ('supabase.', 'google.auth', 'oauth', 'access_token',
                         'refresh_token', 'session', 'device', 'notification',
                         'credential', 'secret', 'password', 'cookie')
# The converter and preflight must use the same field-name boundary. This
# deliberately checks keys, not free-form personal text values.
PRIVATE_JSON_KEYS = frozenset((
    'accesstoken', 'refreshtoken', 'idtoken', 'apikey', 'clientsecret',
    'privatekey', 'secretkey', 'authorization', 'bearer', 'password',
    'passwd', 'credential', 'credentials', 'oauth', 'authtoken',
    'sessiontoken', 'session', 'login', 'auth', 'secret',
))
PRIVATE_JSON_SUFFIXES = ('accesstoken', 'refreshtoken', 'idtoken',
                         'sessiontoken', 'clientsecret', 'privatekey',
                         'authtoken', 'password', 'apikey', 'authorization')
MAX_SAFE_XP = 2**53 - 1


def is_sensitive_key(key: Any) -> bool:
    normalized = re.sub(r'[^a-z0-9]', '', str(key).lower())
    return normalized in PRIVATE_JSON_KEYS or normalized.endswith(PRIVATE_JSON_SUFFIXES)


def valid_xp(value: Any) -> bool:
    # Bound before isfinite: converting a huge Python int to double may raise
    # OverflowError; JS cannot preserve integers beyond the safe range.
    return (not isinstance(value, bool) and isinstance(value, (int, float))
            and 0 <= value <= MAX_SAFE_XP and math.isfinite(value))


def digest(value: Any) -> str:
    blob = json.dumps(value, sort_keys=True, ensure_ascii=False,
                      separators=(',', ':'), allow_nan=False).encode('utf-8')
    return hashlib.sha256(blob).hexdigest()[:16]


def strict_json_loads(raw: str) -> Any:
    def unique_keys(pairs: list[tuple[str, Any]]) -> dict[str, Any]:
        out = {}
        for key, value in pairs:
            if key in out:
                raise ValueError('duplicate_json_key')
            out[key] = value
        return out

    def finite_float(value: str) -> float:
        number = float(value)
        if not math.isfinite(number):
            raise ValueError('nonfinite_json_number')
        return number

    return json.loads(raw, object_pairs_hook=unique_keys, parse_float=finite_float,
                      parse_constant=lambda _: (_ for _ in ()).throw(ValueError('nonfinite_json_number')))


def read_snapshot(path: str) -> Any:
    source = Path(path)
    if not source.is_file():
        raise ValueError('not_a_file')
    if source.stat().st_size > MAX_BYTES:
        raise ValueError('snapshot_too_large')
    try:
        with source.open('rb') as handle:
            raw = handle.read(MAX_BYTES + 1)
        if len(raw) > MAX_BYTES:
            raise ValueError('snapshot_too_large')
        return strict_json_loads(raw.decode('utf-8-sig'))
    except UnicodeError as exc:
        raise ValueError('invalid_utf8') from exc
    except json.JSONDecodeError as exc:
        raise ValueError('invalid_json') from exc


def inspect(snapshot: Any) -> dict[str, Any]:
    findings: list[dict[str, str]] = []
    def note(severity: str, code: str, section: str) -> None:
        findings.append({'severity': severity, 'code': code, 'section': section})

    if not isinstance(snapshot, dict):
        return {'status': 'blocked', 'counts': {}, 'findings': [
            {'severity': 'error', 'code': 'root_not_object', 'section': 'root'}]}

    local = snapshot.get('localStorage', {})
    if not isinstance(local, dict):
        note('error', 'localstorage_not_object', 'localStorage')
        local = {}

    copies: list[tuple[str, dict]] = []
    for name in ('state', 'runtimeState'):
        if name in snapshot:
            value = snapshot[name]
            if not isinstance(value, dict) or not value:
                note('error', 'invalid_progress_copy', name)
            else:
                copies.append((name, value))
    if not any(name in snapshot for name in ('state', 'runtimeState')) and isinstance(snapshot.get('missions'), list):
        copies.append(('state', snapshot))
    if STORAGE_STATE_KEY in local:
        raw = local[STORAGE_STATE_KEY]
        if not isinstance(raw, str):
            note('error', 'stored_state_not_json_text', 'localStorage')
        else:
            try:
                stored_state = strict_json_loads(raw)
                if not isinstance(stored_state, dict) or not stored_state:
                    note('error', 'invalid_progress_copy', 'localStorage')
                else:
                    copies.append(('localStorage', stored_state))
            except (ValueError, TypeError, RecursionError):
                note('error', 'stored_state_invalid_json', 'localStorage')
    state = copies[0][1] if copies else {}
    if not copies:
        note('error', 'missing_canonical_state', 'state')

    for key in local:
        if not isinstance(key, str):
            note('error', 'storage_key_not_string', 'localStorage')
        elif any(part in key.lower() for part in PRIVATE_STORAGE_WORDS):
            note('error', 'private_storage_key_in_backup', 'localStorage')
            # Avoid exposing the actual key, which might be user-generated.

    def scan_secrets(node: Any, section: str = 'state', depth: int = 0) -> None:
        if depth > 35:
            note('error', 'excessive_nesting', section)
            return
        if isinstance(node, dict):
            for key, value in node.items():
                if is_sensitive_key(key):
                    note('error', 'credential_field_in_state', section)
                if isinstance(value, (dict, list)):
                    scan_secrets(value, section, depth + 1)
        elif isinstance(node, list):
            for item in node:
                if isinstance(item, (dict, list)):
                    scan_secrets(item, section, depth + 1)
    for section, copy in copies:
        scan_secrets(copy, section)
    # Inspect structured non-board storage values too. A key on the shareable
    # list is not proof that its JSON value contains only preferences/Journal.
    # Plain legacy text remains opaque and is never searched for token strings.
    for key, value in local.items():
        if key == STORAGE_STATE_KEY or not isinstance(value, str):
            continue
        if value.lstrip().startswith(('{', '[')):
            try:
                decoded = strict_json_loads(value)
            except (ValueError, TypeError, RecursionError):
                note('warning', 'unverified_structured_storage', 'localStorage')
            else:
                scan_secrets(decoded, 'localStorage')

    if copies and not isinstance(state.get('missions'), list):
        note('error', 'missing_restorable_missions', 'state')

    counts: dict[str, int] = {}
    fingerprints: dict[str, str] = {}
    for name in COLLECTIONS:
        values = state.get(name)
        if values is None:
            continue
        if not isinstance(values, list):
            note('error', 'collection_not_array', name)
            continue
        counts[name] = len(values)
        seen: set[str] = set()
        identifiers: list[str] = []
        for item in values:
            if not isinstance(item, dict):
                note('error', 'item_not_object', name)
                continue
            raw_id = item.get('id')
            if isinstance(raw_id, bool) or not isinstance(raw_id, (str, int)) or not str(raw_id).strip():
                note('warning', 'missing_item_id', name)
                continue
            normalized = str(raw_id)
            if normalized in seen:
                note('error', 'duplicate_item_id', name)
            seen.add(normalized)
            identifiers.append(normalized)
        fingerprints[name] = digest(sorted(identifiers))

    xp = state.get('xp')
    if xp is not None and not valid_xp(xp):
        note('error', 'invalid_xp', 'state')
    for section, copy in copies[1:]:
        if digest(state) != digest(copy):
            note('warning', 'embedded_state_divergence' if section == 'localStorage'
                 else 'progress_copy_divergence', section)

    if not any(k in snapshot for k in ('state', 'runtimeState', 'localStorage')) and not isinstance(snapshot.get('missions'), list):
        note('error', 'unrecognized_backup_envelope', 'root')
    severities = {f['severity'] for f in findings}
    return {
        'status': 'blocked' if 'error' in severities else ('review' if findings else 'pass'),
        'counts': counts,
        'state_fingerprint': digest(state),
        'identity_fingerprints': fingerprints,
        'xp': xp if valid_xp(xp) else None,
        'findings': sorted(findings, key=lambda f: (f['severity'], f['code'], f['section'])),
    }


def compare(left: dict[str, Any], right: dict[str, Any]) -> dict[str, Any]:
    if left['status'] == 'blocked' or right['status'] == 'blocked':
        return {'comparison_status': 'blocked', 'changed': None, 'collections': {},
                'xp_before': None, 'xp_after': None,
                'left_status': left['status'], 'right_status': right['status']}
    keys = sorted(set(left['counts']) | set(right['counts']))
    # Counts and change flags only. Raw identifiers, private body text and
    # unhashed Journal entries never appear in CLI output.
    return {
        'changed': left.get('state_fingerprint') != right.get('state_fingerprint'),
        'collections': {
            key: {'before': left['counts'].get(key, 0), 'after': right['counts'].get(key, 0),
                  'identities_changed': left['identity_fingerprints'].get(key) != right['identity_fingerprints'].get(key)}
            for key in keys},
        'xp_before': left['xp'], 'xp_after': right['xp'],
        'left_status': left['status'], 'right_status': right['status'],
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('snapshot', help='Local JSON backup to inspect; never modified')
    parser.add_argument('--compare', metavar='OTHER_JSON', help='Compare a second backup safely')
    parser.add_argument('--json', action='store_true', help='Machine-readable redacted report')
    parser.add_argument('--strict', action='store_true', help='Treat review warnings as blocking')
    args = parser.parse_args(argv)
    try:
        report = inspect(read_snapshot(args.snapshot))
        result: dict[str, Any] = {'preflight': report}
        if args.compare:
            second = inspect(read_snapshot(args.compare))
            result['compared_preflight'] = second
            result['delta'] = compare(report, second)
        blocked = any(r['status'] == 'blocked' or
                      (args.strict and r['status'] == 'review')
                      for r in [report] + ([second] if args.compare else []))
    except (OSError, ValueError, OverflowError, RecursionError) as exc:
        # Never report exception details containing file paths or snapshot data.
        result = {'preflight': {'status': 'blocked', 'findings': [
            {'severity': 'error', 'code': str(exc) if isinstance(exc, ValueError) and str(exc) in {
                'not_a_file', 'snapshot_too_large', 'duplicate_json_key', 'nonfinite_json_number',
                'invalid_utf8', 'invalid_json'} else 'unreadable_snapshot', 'section': 'input'}]}}
        blocked = True
    if args.json:
        print(json.dumps(result, sort_keys=True, ensure_ascii=False))
    else:
        print(json.dumps(result, sort_keys=True, indent=2, ensure_ascii=False))
    return 2 if blocked else 0


if __name__ == '__main__':
    sys.exit(main())

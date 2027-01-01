#!/usr/bin/env python3
"""Download a full Centaur Scores backup (tenant plus all sub-tenants) and prune old ones.

Reads its settings from a JSON file next to this script, named like the script but with a
.json extension (centaur-backup.json):

    {
        "uri": "https://app.centaurscores.nl",
        "username": "backup-admin",
        "password": "...",
        "path": "/srv/centaur-scores-backups/app.centaurscores.nl"
    }

The account must be an Administrator. The backup is taken at the account's home tenant
(the top of the tenant tree it can see) with "include sub-tenants" switched on.

Retention, applied only after a successful download:
  * the 28 most recent backups are always kept;
  * of older backups up to 2 years old, the oldest one in each fixed 4-week window is kept;
  * everything older than 2 years is deleted.
Only files this script created (centaur-backup-YYYYMMDDTHHMMSSZ.zip) are ever touched.

Meant to run unattended, e.g. daily from cron as a regular user. It prints nothing on
success unless --verbose is given, and exits non-zero with a message on stderr on failure,
so cron only mails you when something goes wrong.
"""
import argparse
import datetime as dt
import json
import os
import re
import stat
import sys
import urllib.error
import urllib.request
import zipfile
from pathlib import Path

KEEP_RECENT = 28
BUCKET_DAYS = 28
MAX_AGE_DAYS = 730
# Fixed anchor (a Monday) so the 4-week windows never shift between runs.
BUCKET_EPOCH = dt.date(2024, 1, 1)
HTTP_TIMEOUT_SECONDS = 900
FILE_PREFIX = "centaur-backup-"
FILE_PATTERN = re.compile(r"^centaur-backup-(\d{8}T\d{6}Z)\.zip$")
TIMESTAMP_FORMAT = "%Y%m%dT%H%M%SZ"

verbose = False


class BackupError(Exception):
    pass


def log(message):
    if verbose:
        print(message)


def load_config():
    script = Path(__file__).resolve()
    config_path = script.with_suffix(".json")
    if not config_path.is_file():
        raise BackupError(f"Configuration file not found: {config_path}")

    if os.name == "posix" and config_path.stat().st_mode & (stat.S_IRWXG | stat.S_IRWXO):
        print(f"warning: {config_path} contains a password but is readable by others; run: chmod 600 '{config_path}'",
              file=sys.stderr)

    try:
        config = json.loads(config_path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        raise BackupError(f"Could not read {config_path}: {error}") from error

    missing = [key for key in ("uri", "username", "password", "path") if not str(config.get(key) or "").strip()]
    if missing:
        raise BackupError(f"{config_path} is missing: {', '.join(missing)}")
    config["uri"] = config["uri"].rstrip("/")
    return config


def api_request(base_uri, token, method, path, body=None, raw=False):
    data = json.dumps(body).encode() if body is not None else None
    request = urllib.request.Request(f"{base_uri}{path}", data=data, method=method)
    request.add_header("Accept", "application/zip" if raw else "application/json")
    if token:
        request.add_header("Authorization", f"Bearer {token}")
    if data is not None:
        request.add_header("Content-Type", "application/json")
    try:
        response = urllib.request.urlopen(request, timeout=HTTP_TIMEOUT_SECONDS)
    except urllib.error.HTTPError as error:
        detail = error.read().decode(errors="replace")[:500]
        raise BackupError(f"{method} {path} failed with HTTP {error.code}: {detail}") from error
    except (urllib.error.URLError, OSError) as error:
        raise BackupError(f"{method} {path} failed: {error}") from error
    if raw:
        return response
    with response:
        payload = response.read()
    return json.loads(payload) if payload else None


def authenticate(config):
    base_uri = config["uri"]
    login = api_request(base_uri, None, "POST", "/api/auth/login",
                        {"username": config["username"], "password": config["password"]})
    token = login["token"]

    me = api_request(base_uri, token, "GET", "/api/auth/me")
    if me.get("authorization") != "Administrator":
        raise BackupError(f"Account '{config['username']}' is '{me.get('authorization')}', but backups require Administrator.")

    # The home tenant is the one whose parent is outside the account's reach.
    tenants = me.get("authorizedForTenants") or []
    tenant_ids = {tenant["tenantId"] for tenant in tenants}
    roots = [tenant for tenant in tenants if tenant.get("parentTenantId") not in tenant_ids]
    if len(roots) != 1:
        raise BackupError(f"Expected exactly one home tenant for '{config['username']}', found {len(roots)}.")
    root = roots[0]

    selected = api_request(base_uri, token, "POST", "/api/auth/select-tenant", {"tenantId": root["tenantId"]})
    log(f"Logged in as {config['username']}, backing up tenant '{root['tenantName']}' "
        f"and {len(tenants) - 1} sub-tenant(s).")
    return selected["token"], root


def download_backup(config, token, root, target_dir):
    now = dt.datetime.now(dt.timezone.utc)
    final_path = target_dir / f"{FILE_PREFIX}{now.strftime(TIMESTAMP_FORMAT)}.zip"
    part_path = final_path.with_name(final_path.name + ".part")

    try:
        with api_request(config["uri"], token, "POST", "/api/backup/export",
                         {"includeSubTenants": True}, raw=True) as response, open(part_path, "wb") as output:
            while chunk := response.read(1024 * 1024):
                output.write(chunk)
        verify_backup(part_path, root["tenantId"])
        os.replace(part_path, final_path)
    except BaseException:
        part_path.unlink(missing_ok=True)
        raise

    log(f"Saved {final_path} ({final_path.stat().st_size:,} bytes).")
    return final_path


def verify_backup(path, expected_root_id):
    try:
        with zipfile.ZipFile(path) as archive:
            broken = archive.testzip()
            if broken:
                raise BackupError(f"Downloaded backup is corrupt (first bad entry: {broken}).")
            index = json.loads(archive.read("index.json"))
    except (zipfile.BadZipFile, KeyError, json.JSONDecodeError) as error:
        raise BackupError(f"Downloaded file is not a valid backup: {error}") from error

    if str(index.get("RootTenantId", "")).lower() != str(expected_root_id).lower():
        raise BackupError(f"Backup root tenant {index.get('RootTenantId')} does not match {expected_root_id}.")
    if index.get("IncludeSubTenants") is not True:
        raise BackupError("Backup was created without sub-tenants.")


def backups_to_delete(names, now):
    """Return the backup file names that fall outside the retention policy."""
    backups = []
    for name in names:
        match = FILE_PATTERN.match(name)
        if match:
            stamp = dt.datetime.strptime(match.group(1), TIMESTAMP_FORMAT).replace(tzinfo=dt.timezone.utc)
            backups.append((stamp, name))
    backups.sort(reverse=True)  # newest first

    keep = {name for _, name in backups[:KEEP_RECENT]}
    oldest_per_bucket = {}
    for stamp, name in backups:
        if (now - stamp).days > MAX_AGE_DAYS:
            continue
        bucket = (stamp.date() - BUCKET_EPOCH).days // BUCKET_DAYS
        oldest_per_bucket[bucket] = name  # iterating newest -> oldest, so the last write wins
    keep.update(oldest_per_bucket.values())

    return [name for _, name in backups if name not in keep]


def prune(target_dir):
    for leftover in target_dir.glob(f"{FILE_PREFIX}*.zip.part"):
        leftover.unlink(missing_ok=True)
    now = dt.datetime.now(dt.timezone.utc)
    for name in backups_to_delete([entry.name for entry in target_dir.iterdir()], now):
        (target_dir / name).unlink()
        log(f"Deleted {name}.")


def acquire_lock(target_dir):
    """Prevent two overlapping runs (e.g. a slow export plus the next day's cron)."""
    try:
        import fcntl
    except ImportError:
        return None
    handle = open(target_dir / ".centaur-backup.lock", "w")
    try:
        fcntl.flock(handle, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        handle.close()
        raise BackupError("Another backup run is still in progress.")
    return handle


def main():
    global verbose
    parser = argparse.ArgumentParser(description="Download a full Centaur Scores backup and prune old ones.")
    parser.add_argument("-v", "--verbose", action="store_true", help="report progress on stdout")
    verbose = parser.parse_args().verbose

    try:
        config = load_config()
        target_dir = Path(config["path"])
        target_dir.mkdir(parents=True, exist_ok=True)
        os.umask(0o077)  # backups contain password hashes; keep them private to this user
        lock = acquire_lock(target_dir)
        try:
            token, root = authenticate(config)
            download_backup(config, token, root, target_dir)
            prune(target_dir)
        finally:
            if lock:
                lock.close()
    except BackupError as error:
        print(f"centaur-backup: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())

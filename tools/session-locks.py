"""Coordinate file edits and scene handoffs within one Git repository."""

import argparse
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import subprocess
import sys
import time


def git_path(*args):
    output = subprocess.check_output(["git", "rev-parse", *args], text=True)
    return Path(output.rstrip("\n")).resolve()


def lock_paths(paths, root):
    locks = {}
    for path in paths:
        if path == "@git":
            name = path
        else:
            target = root / path
            try:
                name = target.resolve().relative_to(root).as_posix()
            except ValueError:
                raise ValueError(f"Path outside the checkout: {path}") from None
            if name == "." or target.is_dir() or name.startswith(".git/") or name in {".git", "@git"}:
                raise ValueError(f"Use an individual project file: {path}")
        locks[name.casefold()] = name
    return locks


def update_locks(db, command, owner, paths):
    # Keep the ownership check and the entire batch update in one write transaction.
    db.execute("BEGIN IMMEDIATE")
    for key, path in paths.items():
        current = db.execute(
            "SELECT owner FROM locks WHERE path_key = ?", (key,)
        ).fetchone()
        if current and current[0] != owner:
            print(f"{path} is reserved by {current[0]}", file=sys.stderr)
            return 1
        if command == "release" and current is None:
            print(f"{path} is not reserved", file=sys.stderr)
            return 1

    if command == "claim":
        db.executemany(
            "INSERT OR IGNORE INTO locks (path_key, path, owner) VALUES (?, ?, ?)",
            ((key, path, owner) for key, path in paths.items()),
        )
    else:
        db.executemany("DELETE FROM locks WHERE path_key = ?", ((key,) for key in paths))

    for path in paths.values():
        print(f"{command}: {path} ({owner})")
    return 0


def print_handoff(row):
    handoff_id, scene, sender, files, instructions, completed_by = row
    status = f"connected by {completed_by}" if completed_by else "pending"
    print(f"#{handoff_id} [{status}] {scene} (from {sender})")
    for path in json.loads(files):
        print(f"  {path}")
    print(f"  Connect at: {instructions}", flush=True)


def show_inbox(db, owner, seen=None):
    rows = db.execute(
        "SELECT h.id, h.scene, h.sender, h.files, h.instructions, h.completed_by "
        "FROM handoffs h JOIN locks l ON l.path_key = h.scene_key "
        "WHERE l.owner = ? AND h.completed_by IS NULL ORDER BY h.id",
        (owner,),
    )
    pending = set()
    for row in rows:
        pending.add(row[0])
        if seen is None or row[0] not in seen:
            print_handoff(row)
    return pending


def handle_handoff(db, args):
    root = git_path("--show-toplevel")
    ((scene_key, scene),) = lock_paths([args.scene], root).items()
    if not scene_key.endswith(".unity") or not (root / scene).is_file():
        raise ValueError("Use an existing .unity scene as the handoff target")
    files = list(lock_paths(args.files, root).values())
    if "@git" in files or any(not (root / path).is_file() for path in files):
        raise ValueError("Provide saved project files visible in this checkout")
    instructions = args.where.strip()
    if not instructions:
        raise ValueError("Describe where and how to connect the change")

    db.execute("BEGIN IMMEDIATE")
    cursor = db.execute(
        "INSERT INTO handoffs (scene_key, scene, sender, files, instructions) VALUES (?, ?, ?, ?, ?)",
        (scene_key, scene, args.owner, json.dumps(files, ensure_ascii=False), instructions),
    )
    current = db.execute(
        "SELECT l.owner, c.thread_id, c.host_id FROM locks l "
        "LEFT JOIN session_chats c ON c.owner = l.owner WHERE l.path_key = ?",
        (scene_key,),
    ).fetchone()
    recipient = current[0] if current else "the next scene owner"
    print(f"Queued #{cursor.lastrowid} for {recipient}: {scene}")
    if current and current[1]:
        destination = {"threadId": current[1]}
        if current[2]:
            destination["hostId"] = current[2]
        print(f"Codex destination: {json.dumps(destination)}")
    return 0


def finish_handoff(db, owner, handoff_id):
    db.execute("BEGIN IMMEDIATE")
    cursor = db.execute(
        "UPDATE handoffs SET completed_by = ? WHERE id = ? AND completed_by IS NULL "
        "AND EXISTS (SELECT 1 FROM locks WHERE path_key = handoffs.scene_key AND owner = ?)",
        (owner, handoff_id, owner),
    )
    if not cursor.rowcount:
        print(f"#{handoff_id} must be pending and its scene reserved by {owner}", file=sys.stderr)
        return 1
    print(f"#{handoff_id} connected by {owner}")
    return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("list", help="show reserved paths and their owners")
    subcommands = {
        "claim": "reserve paths and show pending handoffs",
        "release": "release paths",
        "bind-chat": "set the Codex destination for a session's scene handoffs",
        "handoff": "queue saved files for the scene owner",
        "inbox": "show pending handoffs for scenes you own",
        "outbox": "show sent handoffs and their status",
        "done": "mark a pending handoff as connected",
    }
    for command, description in subcommands.items():
        command_parser = commands.add_parser(command, help=description)
        command_parser.add_argument("--owner", required=True, help="unique session identifier")
        if command in {"claim", "release"}:
            command_parser.add_argument("paths", nargs="+", help="project-relative paths or @git")
        elif command == "bind-chat":
            command_parser.add_argument("--thread", required=True, help="verified Codex thread ID")
            command_parser.add_argument("--host", help="Codex host ID if needed")
        elif command == "handoff":
            command_parser.add_argument("--scene", required=True, help="target .unity file")
            command_parser.add_argument("--where", required=True, help="scene object and integration instructions")
            command_parser.add_argument("files", nargs="+", help="saved project-relative files")
        elif command == "inbox":
            command_parser.add_argument("--watch", action="store_true", help="print new handoffs as they arrive")
        elif command == "done":
            command_parser.add_argument("id", type=int, help="handoff number from inbox")
    args = parser.parse_args()

    try:
        common_dir = git_path("--path-format=absolute", "--git-common-dir")
        if args.command != "list":
            if not args.owner.strip() or any(char.isspace() for char in args.owner):
                raise ValueError("Use a non-empty session identifier without whitespace")
        if args.command in {"claim", "release"}:
            paths = lock_paths(args.paths, git_path("--show-toplevel"))

        with closing(sqlite3.connect(common_dir / "darkfantasy-session-locks.sqlite3", timeout=10)) as db:
            db.execute(
                "CREATE TABLE IF NOT EXISTS locks "
                "(path_key TEXT PRIMARY KEY, path TEXT NOT NULL, owner TEXT NOT NULL)"
            )
            if args.command == "list":
                for path, owner in db.execute("SELECT path, owner FROM locks ORDER BY path_key"):
                    print(f"{path}\t{owner}")
                return 0

            db.execute(
                "CREATE TABLE IF NOT EXISTS handoffs ("
                "id INTEGER PRIMARY KEY, scene_key TEXT NOT NULL, scene TEXT NOT NULL, "
                "sender TEXT NOT NULL, files TEXT NOT NULL, instructions TEXT NOT NULL, "
                "completed_by TEXT)"
            )
            db.execute(
                "CREATE TABLE IF NOT EXISTS session_chats ("
                "owner TEXT PRIMARY KEY, thread_id TEXT NOT NULL, host_id TEXT)"
            )
            if args.command == "inbox":
                seen = show_inbox(db, args.owner)
                while args.watch:
                    time.sleep(2)
                    seen = show_inbox(db, args.owner, seen)
                return 0
            if args.command == "outbox":
                for row in db.execute(
                    "SELECT id, scene, sender, files, instructions, completed_by "
                    "FROM handoffs WHERE sender = ? ORDER BY id", (args.owner,)
                ):
                    print_handoff(row)
                return 0

            with db:
                if args.command == "bind-chat":
                    if not args.thread.strip() or (args.host is not None and not args.host.strip()):
                        raise ValueError("Use a valid Codex thread ID and host ID")
                    db.execute(
                        "INSERT INTO session_chats (owner, thread_id, host_id) VALUES (?, ?, ?) "
                        "ON CONFLICT(owner) DO UPDATE SET thread_id = excluded.thread_id, "
                        "host_id = excluded.host_id",
                        (args.owner, args.thread.strip(), args.host.strip() if args.host else None),
                    )
                    print(f"Codex destination saved for {args.owner}")
                    return 0
                if args.command == "handoff":
                    return handle_handoff(db, args)
                if args.command == "done":
                    return finish_handoff(db, args.owner, args.id)
                result = update_locks(db, args.command, args.owner, paths)
                if result == 0 and args.command == "claim":
                    show_inbox(db, args.owner)
                return result
    except KeyboardInterrupt:
        return 130
    except (OSError, ValueError, RuntimeError, sqlite3.Error, subprocess.CalledProcessError) as error:
        print(error, file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())

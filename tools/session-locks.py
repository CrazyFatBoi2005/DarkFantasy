"""Coordinate file edits between sessions using the same Git repository."""

import argparse
from contextlib import closing
from pathlib import Path
import sqlite3
import subprocess
import sys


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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("list", help="show reserved paths and their owners")
    for command in ("claim", "release"):
        command_parser = commands.add_parser(command)
        command_parser.add_argument("--owner", required=True, help="unique session identifier")
        command_parser.add_argument("paths", nargs="+", help="project-relative paths or @git")
    args = parser.parse_args()

    try:
        common_dir = git_path("--path-format=absolute", "--git-common-dir")
        if args.command != "list":
            if not args.owner.strip() or any(char.isspace() for char in args.owner):
                raise ValueError("Use a non-empty session identifier without whitespace")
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

            with db:
                return update_locks(db, args.command, args.owner, paths)
    except (OSError, ValueError, RuntimeError, sqlite3.Error, subprocess.CalledProcessError) as error:
        print(error, file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())

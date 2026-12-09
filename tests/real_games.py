#!/usr/bin/env python3
"""Regression check on real games using the command line mode of GameAssetTool.exe.

  real_games.py record --exe GameAssetTool.exe --games <folder> --baseline baseline.json [--work <dir>]
      Runs "--cli batch" on every game in <folder> and stores engine, status and counters as the baseline
      (run it with the last released exe).

  real_games.py check  --exe GameAssetTool.exe --games <folder> --baseline baseline.json [--work <dir>]
      Runs the new exe on the same games and fails when a game changed: different engine, fewer extracted
      files, fewer bytes, more errors or a worse status.

A game folder may contain a games.txt list instead of subfolders (one path per line). Games that are not
listed in the baseline are reported but do not fail the check.
"""
import argparse
import json
import os
import subprocess
import sys
import tempfile

STATUS_RANK = {"ok": 0, "completed-with-errors": 1, "failed": 2, "cancelled": 2}


def run_batch(exe, games, work, runner=None):
    out_dir = os.path.join(work, "out")
    report = os.path.join(work, "report.json")
    source = games
    list_file = os.path.join(games, "games.txt")
    if os.path.isfile(list_file):
        source = list_file
    cmd = [exe, "--cli", "batch", source, "-o", out_dir, "--json", report]
    if runner is None and exe.lower().endswith(".exe") and os.name != "nt":
        runner = "mono"
    if runner:
        cmd = runner.split() + cmd
    proc = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, universal_newlines=True)
    if not os.path.isfile(report):
        sys.stderr.write(proc.stdout)
        raise SystemExit("The CLI did not write a report (exit code %s)" % proc.returncode)
    with open(report, encoding="utf-8") as f:
        data = json.load(f)
    return {game_name(r["input"]): summarize(r) for r in data["runs"]}


def game_name(path):
    return os.path.basename(path.rstrip("/\\")) or path


def summarize(run):
    return {key: run[key] for key in ("engine", "status", "extracted", "bytes", "errors", "skipped")}


def compare(baseline, current):
    """Returns a list of human readable differences (empty when nothing regressed)."""
    problems = []
    for name, old in sorted(baseline.items()):
        new = current.get(name)
        if new is None:
            problems.append("%s: missing in the new run" % name)
            continue
        if new["engine"] != old["engine"]:
            problems.append("%s: engine %s -> %s" % (name, old["engine"], new["engine"]))
        if STATUS_RANK.get(new["status"], 2) > STATUS_RANK.get(old["status"], 2):
            problems.append("%s: status %s -> %s" % (name, old["status"], new["status"]))
        if new["extracted"] < old["extracted"]:
            problems.append("%s: extracted %d -> %d" % (name, old["extracted"], new["extracted"]))
        if new["bytes"] < old["bytes"]:
            problems.append("%s: bytes %d -> %d" % (name, old["bytes"], new["bytes"]))
        if new["errors"] > old["errors"]:
            problems.append("%s: errors %d -> %d" % (name, old["errors"], new["errors"]))
    return problems


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("mode", choices=["record", "check"])
    parser.add_argument("--exe", required=True)
    parser.add_argument("--games", required=True)
    parser.add_argument("--baseline", required=True)
    parser.add_argument("--work")
    parser.add_argument("--runner", help="command prefix used to start the exe (default: mono on non-Windows), for example \"xvfb-run -a mono\"")
    args = parser.parse_args(argv)

    work = args.work or tempfile.mkdtemp(prefix="gat-real-games-")
    os.makedirs(work, exist_ok=True)
    current = run_batch(os.path.abspath(args.exe), os.path.abspath(args.games), work, args.runner)

    if args.mode == "record":
        with open(args.baseline, "w", encoding="utf-8") as f:
            json.dump(current, f, indent=2, sort_keys=True)
        print("Baseline written for %d game(s): %s" % (len(current), args.baseline))
        return 0

    with open(args.baseline, encoding="utf-8") as f:
        baseline = json.load(f)
    for name in sorted(set(current) - set(baseline)):
        print("note: %s is not in the baseline (%s, %d file(s))" % (name, current[name]["engine"], current[name]["extracted"]))
    problems = compare(baseline, current)
    if problems:
        print("REGRESSIONS:")
        for p in problems:
            print("  " + p)
        return 1
    print("No regressions in %d game(s)." % len(baseline))
    return 0


if __name__ == "__main__":
    sys.exit(main())

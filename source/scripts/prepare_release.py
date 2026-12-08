#!/usr/bin/env python3
"""Release helper for Game Asset Tool.

  prepare_release.py X.Y.Z [--date YYYY-MM-DD] [--no-stamp]
      Promotes "## Unreleased" in CHANGELOG.md to "## X.Y.Z - date" (with a fresh empty
      Unreleased section on top), updates the README version badge and release file name,
      then runs source/scripts/sync_version.ps1 to stamp version.txt, AssemblyInfo, the
      window title, build_release.ps1 and the report version (skipped with --no-stamp or
      when PowerShell is not available).

  prepare_release.py --notes X.Y.Z
      Prints the CHANGELOG section of that version (used for GitHub release notes).

  prepare_release.py --check-tag vX.Y.Z
      Fails unless the tag matches version.txt (used by the release workflow).
"""
import datetime
import os
import re
import shutil
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
VERSION_RE = re.compile(r"^\d+\.\d+\.\d+$")
UNRELEASED = "## Unreleased"


def promote_changelog(text, version, date):
    """Rename the Unreleased section to the version and add an empty Unreleased on top."""
    if re.search(r"^## " + re.escape(version) + r"\b", text, re.M):
        raise ValueError("CHANGELOG already has a section for " + version)
    m = re.search(r"^## Unreleased[ \t]*\r?\n", text, re.M)
    if not m:
        raise ValueError("CHANGELOG has no '## Unreleased' section")
    nl = "\r\n" if "\r\n" in text else "\n"
    body_start = m.end()
    nxt = re.search(r"^## ", text[body_start:], re.M)
    body_end = body_start + nxt.start() if nxt else len(text)
    if not text[body_start:body_end].strip():
        raise ValueError("The Unreleased section is empty")
    heading = "## " + version + " - " + date + nl
    return text[:m.start()] + UNRELEASED + nl + nl + heading + text[body_start:]


def release_notes(text, version):
    """Return the body of the '## version' section without its heading."""
    m = re.search(r"^## " + re.escape(version) + r"\b[^\r\n]*\r?\n", text, re.M)
    if not m:
        raise ValueError("CHANGELOG has no section for " + version)
    rest = text[m.end():]
    nxt = re.search(r"^## ", rest, re.M)
    return (rest[:nxt.start()] if nxt else rest).strip() + "\n"


def update_readme(text, version):
    text = re.sub(r"version-\d+\.\d+\.\d+-blue", "version-" + version + "-blue", text)
    return re.sub(r"GameAssetTool-v\d+\.\d+\.\d+\.exe", "GameAssetTool-v" + version + ".exe", text)


def _read(name):
    with open(os.path.join(ROOT, name), encoding="utf-8", newline="") as f:
        return f.read()


def _write(name, text):
    with open(os.path.join(ROOT, name), "w", encoding="utf-8", newline="") as f:
        f.write(text)


def main(argv):
    if len(argv) >= 2 and argv[0] == "--notes":
        sys.stdout.write(release_notes(_read("CHANGELOG.md"), argv[1].lstrip("v")))
        return 0
    if len(argv) >= 2 and argv[0] == "--check-tag":
        current = _read("version.txt").strip()
        tag = argv[1]
        if tag != "v" + current:
            print("Tag %s does not match version.txt (%s)" % (tag, current), file=sys.stderr)
            return 1
        return 0
    if not argv or not VERSION_RE.match(argv[0]):
        print(__doc__)
        return 2
    version = argv[0]
    date = datetime.date.today().isoformat()
    if "--date" in argv:
        date = argv[argv.index("--date") + 1]
    _write("CHANGELOG.md", promote_changelog(_read("CHANGELOG.md"), version, date))
    _write("README.md", update_readme(_read("README.md"), version))
    print("CHANGELOG.md and README.md updated for " + version)
    ps = shutil.which("powershell") or shutil.which("pwsh")
    if "--no-stamp" not in argv and ps:
        subprocess.check_call([ps, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                               os.path.join(ROOT, "source", "scripts", "sync_version.ps1"), version])
    else:
        print("Run source/scripts/sync_version.ps1 %s to stamp the version in the sources." % version)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

#!/usr/bin/env python3
"""Downloads the games from manifest.json into a folder (zip + SHA-256 verified) and unpacks them."""
import hashlib
import json
import os
import sys
import urllib.request
import zipfile


def main(argv):
    manifest = os.path.join(os.path.dirname(os.path.abspath(__file__)), "manifest.json")
    target = argv[0] if argv else "games"
    with open(manifest, encoding="utf-8") as f:
        games = json.load(f)["games"]
    os.makedirs(target, exist_ok=True)
    for game in games:
        archive = os.path.join(target, game["name"] + ".zip")
        urllib.request.urlretrieve(game["url"], archive)
        digest = hashlib.sha256(open(archive, "rb").read()).hexdigest()
        if digest.lower() != game["sha256"].lower():
            raise SystemExit("%s: SHA-256 mismatch (%s)" % (game["name"], digest))
        folder = os.path.join(target, game["name"])
        with zipfile.ZipFile(archive) as z:
            for member in z.namelist():
                destination = os.path.realpath(os.path.join(folder, member))
                if not destination.startswith(os.path.realpath(folder) + os.sep) and destination != os.path.realpath(folder):
                    raise SystemExit("%s: unsafe path in archive: %s" % (game["name"], member))
            z.extractall(folder)
        os.remove(archive)
        print("fetched " + game["name"])
    print("%d game(s) ready in %s" % (len(games), target))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

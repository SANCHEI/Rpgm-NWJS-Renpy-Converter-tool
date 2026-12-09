# Real-game regression check

`tests/real_games.py` runs the command line mode on a folder of real games and compares the result with a stored baseline
(engine, status, extracted files, bytes, errors). It catches changes in behaviour that synthetic fixtures cannot.

Local use, comparing a new build with the previous release:

```
python tests/real_games.py record --exe GameAssetTool-v2.5.9.exe --games D:\games --baseline baseline.json
python tests/real_games.py check  --exe GameAssetTool-v2.6.0.exe --games D:\games --baseline baseline.json
```

`D:\games` holds one subfolder (or `.apk`) per game, or a `games.txt` with one path per line.
The check fails when a game lost files or bytes, gained errors, changed engine or got a worse status.

CI: the manual workflow `Real Games` downloads the games listed in `manifest.json` (zip + SHA-256), builds the Lite exe
and runs the check against `tests/real_games/baseline.json` when it exists (otherwise it uploads a fresh baseline as an artifact).
`manifest.json` is empty on purpose: add only games whose licence allows redistribution.

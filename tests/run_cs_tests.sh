#!/usr/bin/env bash
# Builds and runs the C# unit tests on Linux/macOS (Roslyn from the .NET SDK + Mono).
# Requirements: dotnet SDK (for csc.dll) and mono-devel (reference assemblies, runtime).
# Usage: tests/run_cs_tests.sh [workdir]
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
WORK="${1:-${TMPDIR:-/tmp}/GameAssetTool-cs-tests}"
mkdir -p "$WORK"
CSC="$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll /usr/share/dotnet/sdk/*/Roslyn/bincore/csc.dll /usr/local/share/dotnet/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | tail -1 || true)"
REFDIR="$(ls -d /usr/lib/mono/4.7.2-api /usr/local/lib/mono/4.7.2-api /Library/Frameworks/Mono.framework/Versions/Current/lib/mono/4.7.2-api 2>/dev/null | head -1 || true)"
[ -n "$CSC" ] || { echo "Roslyn csc.dll was not found (install the .NET SDK)." >&2; exit 2; }
[ -n "$REFDIR" ] || { echo "Mono 4.7.2 reference assemblies were not found (install mono-devel)." >&2; exit 2; }
cd "$ROOT"
SOURCES=$(grep -o 'Compile Include="[^"]*"' GameAssetTool.csproj | cut -d'"' -f2 | tr '\\' '/')
REFS=""
for r in mscorlib System System.Core System.Drawing System.Windows.Forms System.IO.Compression System.IO.Compression.FileSystem System.Net.Http System.Security System.Xml System.Web.Extensions Microsoft.CSharp; do
  REFS="$REFS /r:$REFDIR/$r.dll"
done
TESTS="tests/TestAttributes.cs tests/TestRunner.cs tests/CryptoServiceTests.cs tests/DirectoryWalkerTests.cs tests/EngineDetectorTests.cs tests/CliTests.cs tests/HeadlessExecuteTests.cs tests/ExtractionOrchestratorTests.cs tests/GalleryIndexerTests.cs tests/ZipPasswordRecoveryTests.cs tests/ZipAesTests.cs"
rm -f "$WORK/TestRunner.exe"
# shellcheck disable=SC2086
dotnet "$CSC" /nologo /noconfig /nostdlib /langversion:12 /warn:0 /out:"$WORK/TestRunner.exe" \
  /main:RpgmvpConverterWinForms.Tests.TestRunner $REFS $SOURCES $TESTS
output="$(cd "$WORK" && mono TestRunner.exe)"
echo "$output"
echo "$output" | grep -Eq 'Failed: 0$' || { echo "C# tests failed." >&2; exit 1; }
echo "All C# tests passed."

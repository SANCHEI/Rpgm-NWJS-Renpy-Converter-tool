param(
    [string]$WorkDir = ""
)

$ErrorActionPreference = "Stop"

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
if ([string]::IsNullOrWhiteSpace($WorkDir)) {
    $WorkDir = Join-Path ([IO.Path]::GetTempPath()) "GameAssetTool-cs-tests"
}
$exe = Join-Path $WorkDir "TestRunner.exe"
if (-not (Test-Path -LiteralPath $WorkDir)) {
    New-Item -ItemType Directory -Path $WorkDir -Force | Out-Null
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
$csc = $null
if (Test-Path -LiteralPath $vswhere) {
    $csc = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\Roslyn\csc.exe" | Select-Object -First 1
}
if (-not $csc -or -not (Test-Path -LiteralPath $csc)) {
    throw "Roslyn csc.exe was not found via vswhere. Install Visual Studio Build Tools (the legacy v4.0.30319 compiler cannot parse the C# 12 sources)."
}

# App sources come straight from the csproj so the test build cannot drift.
$csproj = Join-Path $root "GameAssetTool.csproj"
[xml]$project = Get-Content -LiteralPath $csproj -Raw
$sources = @()
foreach ($compile in $project.SelectNodes("//*[local-name() = 'Compile']")) {
    $include = $compile.GetAttribute("Include")
    if (-not [string]::IsNullOrWhiteSpace($include)) {
        $sources += Join-Path $root ($include -replace "/", "\")
    }
}
if ($sources.Count -eq 0) {
    throw "No <Compile> items were found in $csproj."
}

$testSources = @(
    (Join-Path $PSScriptRoot "TestAttributes.cs"),
    (Join-Path $PSScriptRoot "TestRunner.cs"),
    (Join-Path $PSScriptRoot "CryptoServiceTests.cs"),
    (Join-Path $PSScriptRoot "DirectoryWalkerTests.cs"),
    (Join-Path $PSScriptRoot "EngineDetectorTests.cs"),
    (Join-Path $PSScriptRoot "CliTests.cs"),
    (Join-Path $PSScriptRoot "HeadlessExecuteTests.cs"),
    (Join-Path $PSScriptRoot "ExtractionOrchestratorTests.cs"),
    (Join-Path $PSScriptRoot "GalleryIndexerTests.cs"),
    (Join-Path $PSScriptRoot "ZipPasswordRecoveryTests.cs"),
    (Join-Path $PSScriptRoot "ZipAesTests.cs")
)
foreach ($path in $testSources) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Test source was not found: $path"
    }
}
$all = $sources + $testSources

$references = @(
    "System.dll",
    "System.Core.dll",
    "System.Drawing.dll",
    "System.Windows.Forms.dll",
    "System.IO.Compression.dll",
    "System.IO.Compression.FileSystem.dll",
    "System.Net.Http.dll",
    "System.Security.dll",
    "System.Xml.dll",
    "Microsoft.CSharp.dll"
)

Write-Host ("Compiling TestRunner from {0} source files..." -f $all.Count)
if (Test-Path -LiteralPath $exe) {
    Remove-Item -LiteralPath $exe -Force
}
$arguments = @("/nologo", "/warn:0", "/out:$exe", "/main:RpgmvpConverterWinForms.Tests.TestRunner") + $all + ($references | ForEach-Object { "/r:$_" })
& $csc @arguments
if ($LASTEXITCODE -ne 0) {
    throw "Test compilation failed."
}

Write-Host "Running tests..."
$output = & $exe | Out-String
Write-Host $output
if ($LASTEXITCODE -ne 0) {
    throw "C# tests failed."
}
if ($output -notmatch "Passed:\s*[1-9]") {
    throw "Test runner produced no passing count."
}
Write-Host "All C# tests passed."

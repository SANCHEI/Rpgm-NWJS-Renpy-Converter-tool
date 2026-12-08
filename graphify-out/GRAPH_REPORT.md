# Graph Report - rpgm-nwjs-renpy-converter-tool  (2026-12-08)

## Corpus Check
- 176 files · ~162,065 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 13 file(s) not represented in the graph (top: (none) 5, .bat 3, .exe 2)

## Summary
- 3136 nodes · 8564 edges · 139 communities (81 shown, 58 thin omitted)
- Extraction: 95% EXTRACTED · 5% INFERRED · 0% AMBIGUOUS · INFERRED: 408 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `6ef402a0`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- system
- ReleaseInspector
- Stream
- PortableRuntime
- extract_unity.py
- Action
- convert_gpu_textures.py
- GalleryIndexerTests
- ApkDiagnosticBuilder
- ScanSummaryBuilder.BuildScanSummaryCore
- unity_text_lab.py
- ExtractionProfile
- RpgmvpConverterForm
- Parser
- extract_iostore.py
- NativeVirtualGalleryForm
- ResultsGalleryForm
- GameMakerExtractor
- RpgmvpConverterForm
- JavaSvgPreviewRenderer
- GameEngine
- IFileDialog
- test_gpu_textures.py
- test_tlg6.py
- TestMethod
- test_engine_scripts.py
- EngineDetector
- TestMethod
- extract_gamemaker.py
- struct
- GodotExtractor
- Changelog
- CryptoServiceTests
- SignatureAssetExtractor
- Game Asset Tool
- GameProbes
- extract_godot.py
- DirectoryWalkerTests
- ElectronAsarExtractor
- extract_xp3.py
- AliceSactExtractor
- FlashSwfExtractor
- ConversionRun
- DirectorySnapshot
- KirikiriXp3Extractor
- extract_spite.py
- os
- PreflightInfo
- AssetCollectors
- ExtractionReportSnapshot
- ExtractionRequest
- SpriteSheetPreviewForm
- UnityDecensorInstaller
- Bitmap
- UnityDecensorDialog
- steps
- test_gamemaker_layouts.py
- SpakDatExtractor
- steps
- ArcExtractor
- ScanSummary
- LegacyRpgMakerExtractor
- pyuepak_oodle_local.py
- NativeVirtualGalleryForm.NativeVirtualGalleryForm
- PathAndFormatUtils.FormatBytes
- UnityDecensorEnvironment
- RpgmvpConverterForm.StartRpgmExtractionAsync
- BepInExLaunchResult
- AndroidApkExtractorService
- ReadableButton
- AssertFailedException
- BepInExPackage
- extract_unreal.py
- IAssetExtractor
- UnityArchiveDiscovery
- itch.io Upload Checklist - v2.5.9
- GalleryManifestFile
- GalleryFile
- UnityExtractionConfig
- HealthCheckRunner
- ExtractionReportBuilder
- SkippedDiagnosticsBuilder
- FileStream
- GodotExtractor.ExtractArchive
- ZipPasswordRecoveryTests
- CancellationToken
- Game Asset Tool
- FileExporter.ExtractZipArchive
- PngEncoder
- Program
- Game Asset Tool v2.4.6 UI Preview
- HiddenMediaExtensions.NormalizeRelativePath
- DryScanCache
- re
- UnityDoorstopDiagnostic
- ExtractionReportBuilder.BuildFileExtensionSummary
- Dictionary
- Program.RunExtraction
- UnityDecensorManifest
- ToolRuntime
- REAL_GAME_SMOKE_RESULTS.md
- RELEASE_CHECKLIST.md
- Dictionary
- THIRD_PARTY_NOTICES.md
- tools/README.md
- game-asset-tool-oozextract
- ReleaseToolsTests
- NwjsCopyStats
- OperationResult
- BackgroundErrors.Report
- run_cs_tests.sh script
- ExtractionProfileKind
- AssetExtractorBase
- pathlib
- TestAttributes.cs
- UnrealPakExtractionResult
- ApkDiagnosticSummary
- ApplicationIcon.Apply
- ExtractionProfileModes
- PythonScriptWriter.Write
- PathAndFormatUtils.GetFileStats
- 2.4.4 - 2026-07-02

## God Nodes (most connected - your core abstractions)
1. `RpgmvpConverterForm` - 176 edges
2. `RpgmvpConverterWinForms` - 108 edges
3. `NativeVirtualGalleryForm` - 61 edges
4. `EngineDetector` - 47 edges
5. `SignatureAssetExtractor` - 47 edges
6. `GalleryIndexerTests` - 47 edges
7. `GodotExtractor` - 46 edges
8. `ReleaseInspector` - 45 edges
9. `ExtractionReportBuilder` - 42 edges
10. `RpgmvpConverterForm` - 40 edges

## Surprising Connections (you probably didn't know these)
- `2.3.1 - 2026-06-04` --references--> `ExtractionReportBuilder`  [INFERRED]
  CHANGELOG.md → source/Reporting/ExtractionReportBuilder.cs
- `2.0.0 - 2026-06-01` --references--> `IAssetExtractor`  [INFERRED]
  CHANGELOG.md → source/Extractors/IAssetExtractor.cs
- `Project Layout` --references--> `IAssetExtractor`  [INFERRED]
  README.md → source/Extractors/IAssetExtractor.cs
- `Adding An Engine` --references--> `AssetExtractorBase`  [INFERRED]
  README.md → source/Extractors/IAssetExtractor.cs
- `Unreleased` --references--> `BackgroundErrors`  [INFERRED]
  CHANGELOG.md → source/Application/Services/BackgroundErrors.cs

## Import Cycles
- None detected.

## Communities (139 total, 58 thin omitted)

### Community 0 - "system"
Cohesion: 0.07
Nodes (6): RpgmvpConverterWinForms.Tests, Microsoft.VisualStudio.TestTools.UnitTesting, BsaExtractor, GameAssetTool.ApplicationUi, RpgmvpConverterWinForms, TestRunner

### Community 1 - "ReleaseInspector"
Cohesion: 0.07
Nodes (10): RealGameSmoke, SmokeResult, Bytes, Errors, Extracted, OutputDir, Renamed, Skipped (+2 more)

### Community 4 - "PortableRuntime"
Cohesion: 0.15
Nodes (3): PortableRuntime, HasEmbeddedRuntime, IsReady

### Community 5 - "extract_unity.py"
Cohesion: 0.07
Nodes (61): address_label_score(), annotate_atlas_preview(), archive_output_dir(), build_atlas_manifest(), build_unity_diagnostics_payload(), cache_dir(), collect_files(), collect_sprite_map() (+53 more)

### Community 6 - "Action"
Cohesion: 0.14
Nodes (6): ExternalProcessRunner, GpuTextureConversionResult, HasWork, GpuTextureConverter, PythonUnrealPakExtractor, Name

### Community 7 - "convert_gpu_textures.py"
Cohesion: 0.06
Nodes (47): _bgra_to_rgba(), _block_bytes(), _blocks_needed(), _build_image(), convert_file(), _dds_dxgi_codec(), _dds_fourcc_codec(), _dds_raw_codec() (+39 more)

### Community 9 - "ApkDiagnosticBuilder"
Cohesion: 0.17
Nodes (8): ApkDiagnosticBuilder, ApkEntryInfo, Length, Name, ApkFollowupAction, EngineKey, RelativePath, TargetPath

### Community 11 - "unity_text_lab.py"
Cohesion: 0.09
Nodes (52): add_raw_candidate(), add_translation_candidate(), aligned4(), archive_output_dir(), build_container_paths(), cjk_count(), collect_files(), copy_direct_file() (+44 more)

### Community 12 - "ExtractionProfile"
Cohesion: 0.14
Nodes (11): ExtractionProfile, DisplayName, IsDiagnosticsOnly, IsEverything, IsImagesOnly, IsImagesText, IsImagesVideo, IsImagesVideoAudio (+3 more)

### Community 15 - "extract_iostore.py"
Cohesion: 0.07
Nodes (24): align16(), decompress_block(), extract_container(), find_containers(), has_oodle(), IoStoreContainer, _join_index_path(), log() (+16 more)

### Community 17 - "ResultsGalleryForm"
Cohesion: 0.12
Nodes (9): ResultsGalleryForm, MediaAssetKind, Audio, Image, Other, Text, Vector, Video (+1 more)

### Community 18 - "GameMakerExtractor"
Cohesion: 0.15
Nodes (8): ExtractionPathUtils, GameMakerExtractor, GameMakerResult, Bytes, Errors, Extracted, Renamed, Skipped

### Community 20 - "JavaSvgPreviewRenderer"
Cohesion: 0.15
Nodes (10): JavaSvgPreviewRenderer, SvgPreviewCacheEntry, PreviewPath, SourceSha256, SvgPreviewResult, Bytes, Converted, Errors (+2 more)

### Community 21 - "GameEngine"
Cohesion: 0.07
Nodes (28): GameEngine, AliceSact, AndroidApk, DataArc, Electron, Flash, GameMaker, Godot (+20 more)

### Community 22 - "IFileDialog"
Cohesion: 0.06
Nodes (16): ModernFolderPicker, WindowsShellInterop, FileOpenDialog, FOS, FOS_FORCEFILESYSTEM, FOS_PATHMUSTEXIST, FOS_PICKFOLDERS, IFileDialog (+8 more)

### Community 23 - "test_gpu_textures.py"
Cohesion: 0.14
Nodes (30): astc_void_extent_block(), bc1_solid_block(), bc1_two_rows(), bc6h_mode3_solid_block(), build_astc(), build_dds_dx10_bc6h(), build_dds_dxt1(), build_ktx1_dxt1() (+22 more)

### Community 24 - "test_tlg6.py"
Cohesion: 0.12
Nodes (28): assert_round_trip(), BitWriter, decode_pixels(), encode_tlg6(), expect_call_value_error(), expect_value_error(), lzss_compress(), main() (+20 more)

### Community 26 - "test_engine_scripts.py"
Cohesion: 0.11
Nodes (27): aes_cfb_decrypt(), aes_cfb_encrypt(), aes_ecb_decrypt(), _aes_transform(), _buffer(), _check(), _get_dword_property(), assert_extracted() (+19 more)

### Community 30 - "extract_gamemaker.py"
Cohesion: 0.12
Nodes (27): classify_texture_magic(), convert_referenced_page(), copy_external_images(), copy_original(), decode_bz2qoi(), decode_fioq(), external_texture_candidates(), external_texture_path() (+19 more)

### Community 31 - "struct"
Cohesion: 0.09
Nodes (27): build(), entry(), le24(), pad256(), png_2x2(), chunk(), fioq(), png_2x2() (+19 more)

### Community 33 - "Changelog"
Cohesion: 0.06
Nodes (35): 1.3.4, 1.4.0 - 2026-05-30, 1.5.0 - 2026-05-30, 1.5.1 - 2026-05-30, 1.5.2 - 2026-05-30, 1.6.0 - 2026-05-30, 1.6.1 - 2026-05-30, 1.7.0 - 2026-05-30 (+27 more)

### Community 35 - "SignatureAssetExtractor"
Cohesion: 0.08
Nodes (3): SignatureAssetExtractor, Counter, FindEndHandler

### Community 36 - "Game Asset Tool"
Cohesion: 0.06
Nodes (33): Engine Support, Included, Known Limits, Next Priorities, Archive Safety, Author, Build, Electron (+25 more)

### Community 38 - "extract_godot.py"
Cohesion: 0.16
Nodes (28): add_key(), append_key(), choose_offset(), decrypt_block(), decrypt_with_candidates(), discover_keys(), extract_archive(), extract_embedded_image() (+20 more)

### Community 39 - "DirectoryWalkerTests"
Cohesion: 0.08
Nodes (7): DirectoryWalker, ScannedFileInfo, ExtensionLower, FullPath, LastWriteTicks, Length, DirectoryWalkerTests

### Community 40 - "ElectronAsarExtractor"
Cohesion: 0.16
Nodes (6): ElectronAsarExtractor, AsarHeader, DataOffset, Files, DisplayName, Id

### Community 41 - "extract_xp3.py"
Cohesion: 0.17
Nodes (26): decode_tlg5(), decode_tlg6(), extract_archive(), find_archives(), lzss_decompress(), main(), parse_entries(), read_exact() (+18 more)

### Community 42 - "AliceSactExtractor"
Cohesion: 0.09
Nodes (17): AliceSactExtractor, AldEntry, Kind, AliceSactResult, Archives, Bytes, Errors, Files (+9 more)

### Community 43 - "FlashSwfExtractor"
Cohesion: 0.13
Nodes (10): FlashSwfExtractor, DisplayName, Id, VideoFrame, Data, Number, VideoStream, Codec (+2 more)

### Community 44 - "ConversionRun"
Cohesion: 0.05
Nodes (22): ExtractionProgressEvent, Bytes, CreatedUtc, Operation, Processed, Total, ConversionRun, Completion (+14 more)

### Community 45 - "DirectorySnapshot"
Cohesion: 0.11
Nodes (13): DirectorySnapshot, Count, Files, Fingerprint, NewestTicks, RootPath, TotalBytes, DirectorySnapshotFile (+5 more)

### Community 46 - "KirikiriXp3Extractor"
Cohesion: 0.09
Nodes (11): CompressionHelper, KirikiriXp3Extractor, Xp3Entry, Xp3Segment, Xp3ExtractionResult, Bytes, Errors, Extracted (+3 more)

### Community 47 - "extract_spite.py"
Cohesion: 0.17
Nodes (20): append_manifest(), choose_destination(), decrypt_header(), derive_cipher(), detect_extension(), extract_archive(), extract_external(), extract_resource_routes() (+12 more)

### Community 48 - "os"
Cohesion: 0.22
Nodes (21): _aes_ecb_encrypt(), build_container(), _build_directory_index(), case_a_zlib(), case_b_zstd(), case_c_store(), case_d_aes(), case_e_aes_no_key() (+13 more)

### Community 49 - "PreflightInfo"
Cohesion: 0.07
Nodes (27): PreflightBuilder, PreflightInfo, ArchiveCount, CollectionWarning, DetectionConfidence, DetectionNotes, DiagnosticsOnly, EngineName (+19 more)

### Community 50 - "AssetCollectors"
Cohesion: 0.11
Nodes (8): AssetCollectors, CollectorResult, Bytes, Errors, Extracted, Renamed, Skipped, PygameDatDecoder

### Community 51 - "ExtractionReportSnapshot"
Cohesion: 0.40
Nodes (4): 2.4.0 - 2026-06-18, ExtractionReportSnapshot, Files, OutputDir

### Community 52 - "ExtractionRequest"
Cohesion: 0.13
Nodes (8): ArchiveSafetyPolicy, ExtractionRequest, InputPath, IsCancellationRequested, OutputDir, LegacyRpgMakerExtractorAdapter, DisplayName, Id

### Community 57 - "steps"
Cohesion: 0.09
Nodes (21): runs-on, steps, GH_TOKEN, jobs, build, name, on, push (+13 more)

### Community 58 - "test_gamemaker_layouts.py"
Cohesion: 0.24
Nodes (17): assert_embedded_png_pixels(), assert_pixels(), build_external_layout_game(), build_tpag_game(), bz2_compress(), bz2qoi(), fioq(), main() (+9 more)

### Community 59 - "SpakDatExtractor"
Cohesion: 0.17
Nodes (8): SpakDatExtractor, DisplayName, Entry, Flags, Name, Offset, Size, Id

### Community 60 - "steps"
Cohesion: 0.11
Nodes (20): runs-on, steps, jobs, build, python-tests, name, on, pull_request (+12 more)

### Community 61 - "ArcExtractor"
Cohesion: 0.19
Nodes (8): ArcExtractionResult, Bytes, Errors, Extracted, Renamed, Skipped, ArcExtractor, ArcRecord

### Community 62 - "ScanSummary"
Cohesion: 0.13
Nodes (13): ScanSummary, ArchiveCount, CollectionWarning, DetectionConfidence, DetectionNotes, Engine, FileCount, LargestFiles (+5 more)

### Community 63 - "LegacyRpgMakerExtractor"
Cohesion: 0.21
Nodes (6): LegacyRpgMakerExtractor, ArchiveEntry, Key, Name, Offset, Size

### Community 64 - "pyuepak_oodle_local.py"
Cohesion: 0.17
Nodes (6): _candidates(), _load(), LocalOodle, OfflineOodle, OodleUnavailable, OpenSourceOodle

### Community 67 - "UnityDecensorEnvironment"
Cohesion: 0.17
Nodes (12): UnityDecensorEnvironment, Architecture, DisplayName, ExistingBepInEx, GameExecutable, GameRoot, Runtime, SwDecensorVariant (+4 more)

### Community 68 - "RpgmvpConverterForm.StartRpgmExtractionAsync"
Cohesion: 0.15
Nodes (5): RpgmKeyCheck, Invalid, Unverifiable, Valid, RpgmKeyFinder

### Community 69 - "BepInExLaunchResult"
Cohesion: 0.12
Nodes (12): BepInExLaunchOutcome, Cancelled, LogCreated, ProcessExitedWithoutLog, TimedOut, BepInExLaunchResult, Details, LogExists (+4 more)

### Community 70 - "AndroidApkExtractorService"
Cohesion: 0.11
Nodes (16): AndroidApkExtractorService, CopyStats, Bytes, Extracted, Renamed, Skipped, ApkExtractionResult, Bytes (+8 more)

### Community 71 - "ReadableButton"
Cohesion: 0.11
Nodes (6): ReadableButton, ActiveBackColor, ActiveForeColor, BorderColor, DisabledBackColor, DisabledForeColor

### Community 72 - "AssertFailedException"
Cohesion: 0.19
Nodes (3): Assert, AssertFailedException, ZipEntrySpec

### Community 73 - "BepInExPackage"
Cohesion: 0.15
Nodes (8): BepInExPackage, Architecture, ArtifactId, Channel, DisplayName, Runtime, Url, Version

### Community 74 - "extract_unreal.py"
Cohesion: 0.24
Nodes (8): append_key(), discover_keys(), extract_archive(), find_files(), main(), open_archive(), normalize_key(), normalize_name()

### Community 75 - "IAssetExtractor"
Cohesion: 0.27
Nodes (9): 2.0.0 - 2026-06-01, Unreleased, Adding An Engine, Project Layout, AssetExtractorRegistry, All, IAssetExtractor, DisplayName (+1 more)

### Community 78 - "itch.io Upload Checklist - v2.5.9"
Cohesion: 0.17
Nodes (11): GameMaker external textures by reference, GitHub release build (done, 2026-12-04), itch.io Upload Checklist - v2.5.9, Local build for the itch upload (done, 2026-12-04), More, New: BC6H HDR texture previews, New: protected ZIP password recovery, New: Unreal IoStore (.utoc/.ucas) recovery (+3 more)

### Community 79 - "GalleryManifestFile"
Cohesion: 0.12
Nodes (16): GalleryManifestStore, GalleryManifest, Files, ModelFiles, Root, SkippedCount, SkippedExtensions, GalleryManifestFile (+8 more)

### Community 80 - "GalleryFile"
Cohesion: 0.11
Nodes (16): GalleryFile, Extension, Height, Kind, Modified, Name, Path, Size (+8 more)

### Community 81 - "UnityExtractionConfig"
Cohesion: 0.24
Nodes (7): UnityExtractionConfig, ArchiveWorkers, IncludeBundles, MaxWarnings, Mode, PngCompressionLevel, SaveWorkers

### Community 85 - "FileStream"
Cohesion: 0.20
Nodes (7): RpaExtractionResult, Bytes, Extracted, RpaExtractor, RpaEntry, RpaIndex, RpaPart

### Community 86 - "GodotExtractor.ExtractArchive"
Cohesion: 0.14
Nodes (8): GodotExtractionResult, Bytes, DiagnosticLine, Errors, Extracted, PreviewCount, Renamed, Skipped

### Community 89 - "Game Asset Tool"
Cohesion: 0.25
Nodes (7): Game Asset Tool, Main Features, Notes And Limits, Support Development, Supported Engines And Formats, Transparency, Unity Decensor Assistant

### Community 93 - "Program"
Cohesion: 0.36
Nodes (5): Program, BsaFileEntry, Hash, Offset, Size

### Community 94 - "Game Asset Tool v2.4.6 UI Preview"
Cohesion: 0.29
Nodes (6): Contextual Settings, Expanded Log, Game Asset Tool v2.4.6 UI Preview, Main Window, Results Dialog, Warning Panel Example

### Community 97 - "re"
Cohesion: 0.22
Nodes (6): main(), promote_changelog(), _read(), release_notes(), update_readme(), _write()

### Community 98 - "UnityDoorstopDiagnostic"
Cohesion: 0.29
Nodes (7): UnityDoorstopDiagnostic, BepInExLogExists, Details, InstalledPackage, LauncherLoadsWinHttp, LikelyDoorstopConflict, ProxyName

### Community 99 - "ExtractionReportBuilder.BuildFileExtensionSummary"
Cohesion: 0.40
Nodes (4): ExtensionGroup, Bytes, Count, Extension

### Community 103 - "UnityDecensorManifest"
Cohesion: 0.33
Nodes (5): UnityDecensorManifest, BepInExFiles, BepInExPackage, InstalledFiles, SwDecensorVariant

### Community 110 - "Dictionary"
Cohesion: 0.19
Nodes (6): AsarEntry, Offset, Path, Size, Unpacked, UnlockerResources

### Community 119 - "ReleaseToolsTests"
Cohesion: 0.17
Nodes (3): _norm(), ProjectFileTests, ReleaseToolsTests

### Community 121 - "NwjsCopyStats"
Cohesion: 0.33
Nodes (5): NwjsCopyStats, Bytes, Extracted, Renamed, Skipped

### Community 122 - "OperationResult"
Cohesion: 0.20
Nodes (9): OperationResult, Bytes, Duration, Engine, Errors, Extracted, OutputDir, Renamed (+1 more)

### Community 123 - "BackgroundErrors.Report"
Cohesion: 0.18
Nodes (4): BackgroundErrors, Program, ApplicationErrorLog, LogPath

### Community 126 - "ExtractionProfileKind"
Cohesion: 0.20
Nodes (10): ExtractionProfileKind, AutoImagesVideo, DiagnosticsOnly, Everything, ImagesOnly, ImagesText, ImagesVideo, ImagesVideoAudio (+2 more)

### Community 127 - "AssetExtractorBase"
Cohesion: 0.07
Nodes (28): AssetExtractorBase, DisplayName, Id, AliceSactExtractorAdapter, DisplayName, Id, DataArcExtractorAdapter, DisplayName (+20 more)

### Community 128 - "pathlib"
Cohesion: 0.33
Nodes (4): main(), replace_once(), function_sources(), main()

### Community 129 - "TestAttributes.cs"
Cohesion: 0.33
Nodes (6): ExpectedExceptionAttribute, ExceptionType, TestClassAttribute, TestCleanupAttribute, TestInitializeAttribute, TestMethodAttribute

### Community 130 - "UnrealPakExtractionResult"
Cohesion: 0.22
Nodes (7): IUnrealPakExtractor, Name, UnrealPakExtractionResult, Bytes, Errors, Extracted, Skipped

### Community 132 - "ApkDiagnosticSummary"
Cohesion: 0.25
Nodes (8): ApkDiagnosticSummary, ActionText, ArchivePath, Detected, DetectedText, EntryCount, SuggestedRoute, TopExtensions

### Community 134 - "ExtractionProfileModes"
Cohesion: 0.33
Nodes (5): ExtractionProfileModes, JavaMode, LooseMode, Profile, UnityMode

### Community 137 - "PathAndFormatUtils.GetFileStats"
Cohesion: 0.50
Nodes (3): FileStats, Bytes, Count

## Knowledge Gaps
- **370 isolated node(s):** `Valid`, `Invalid`, `Unverifiable`, `Id`, `DisplayName` (+365 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 702 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **58 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `RpgmvpConverterForm` connect `RpgmvpConverterForm` to `system`, `PathAndFormatUtils.FormatBytes`, `RpgmvpConverterForm.T`, `RpgmvpConverterForm.StartRpgmExtractionAsync`, `ApplicationIcon.Apply`, `ReadableButton`, `ConversionRun`, `RpgmvpConverterForm.WriteLog`, `Dictionary`, `NativeVirtualGalleryForm`, `HealthCheckRunner`, `RpgmvpConverterForm`, `SpriteSheetPreviewForm`, `UnityDecensorDialog`, `RpgmvpConverterForm.StartDetectedExtractionAsync`?**
  _High betweenness centrality (0.300) - this node is a cross-community bridge._
- **What connects `Valid`, `Invalid`, `Unverifiable` to the rest of the system?**
  _370 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `system` be split into smaller, more focused modules?**
  _Cohesion score 0.06666666666666667 - nodes in this community are weakly interconnected._
- **Why does `RpgmvpConverterWinForms` connect `system` to `GameEngine`?**
  _High betweenness centrality (0.061) - this node is a cross-community bridge._
- **Should `ReleaseInspector` be split into smaller, more focused modules?**
  _Cohesion score 0.07151898734177216 - nodes in this community are weakly interconnected._
- **Why does `GalleryFile` connect `GalleryFile` to `system`, `GalleryIndexerTests`, `ConversionRun`?**
  _High betweenness centrality (0.043) - this node is a cross-community bridge._
- **Should `RpgmvpConverterForm.T` be split into smaller, more focused modules?**
  _Cohesion score 0.08705882352941176 - nodes in this community are weakly interconnected._
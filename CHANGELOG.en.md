# Changelog

The English version of `CHANGELOG.md`. It is built into the EXE: when
OfficeInstall is set to English, the "What's new" window after an update shows
this text. It starts with the version that brought the window - it never shows
anything older.

Every new version needs its section here as well, with the same number of
points as in `CHANGELOG.md` - the tests fail otherwise. Anything that only
concerns the build goes under `### Internal` and is not shown.

## [Unreleased]

### Internal

- Graphics DLLs are loaded without Windows error windows, as .NET itself
  does. If one could not be loaded, a "Bad Image" window used to wait for OK
  first; now the program's own message comes straight away.

## [1.6.1] – 2026-12-29

### New

- **Starts faster, and the EXE is about half the size.** OfficeInstall is now
  compiled completely to machine code in advance (Native AOT) - like the
  COMPULAN Skript-Launcher, where it takes 0.4 instead of 1.8 s until the
  window appears. It is still one EXE without installation.
- **What's new?** On the first start after an update, OfficeInstall shows
  once what has changed - all of it since the last version you had, if
  versions were skipped. The note does not appear on other PCs or on later
  starts.
- If OfficeInstall is set to English, the notes appear in English.

### Security

- **A foreign DLL next to the EXE is no longer loaded.** If a file such as
  `libSkiaSharp.dll` was in the OfficeInstall folder, Windows took it instead
  of the built-in one - OfficeInstall crashed or would have run its code with
  administrator rights. Now only the checked, built-in graphics DLLs count.

### Internal

- `Bauart.targets`: `-p:Bauart=aot` or `selfcontained` (trimmed and
  precompiled, without the C++ tools). The graphics DLLs of Avalonia are
  embedded packed, `Services/NativeDlls.cs` puts them, checked, into the temp
  folder. `build.ps1 -Mode auto` (default) chooses by itself.
- `tests/Starttest.ps1` starts the finished EXE; `build.yml` and `release.yml`
  run it. Both also require a changelog section for the version number - it is
  the text of the notes.
- JSON and COM via reflection are blocked, so that anything incompatible with
  Native AOT shows up already when building.
- The English notes are in `CHANGELOG.en.md` (embedded with
  `WithCulture="false"`, otherwise the `.en` would put it into a satellite DLL -
  with Native AOT it would then be gone completely). The tests require every
  version from the first English one on in both files with the same number of
  points, `release.yml` both sections.
- `Services/NativeDlls.cs` points the DllImports of SkiaSharp, HarfBuzzSharp
  and Avalonia.Win32 at the checked, already loaded DLLs
  (`NativeLibrary.SetDllImportResolver`) - otherwise .NET looks in the EXE's
  folder first. `tests/Starttest.ps1` puts a foreign `libSkiaSharp.dll` next
  to it to check this. `IlcTreatWarningsAsErrors`: an AOT warning stops the
  build instead of showing up only at start.

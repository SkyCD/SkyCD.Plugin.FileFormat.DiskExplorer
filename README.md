[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Disk Explorer Professional Fileformats

This plugin lets SkyCD open catalogs and reports saved by
[Disk Explorer Professional](https://web.archive.org/web/20160326181611/http://tjelinek.com/main.php?section=da),
a disk cataloging program for [Windows](https://www.microsoft.com/en-us/windows) that keeps a
listing of the files on your discs so you can find them later. With the plugin installed, its
native catalog files and its XML, HTML and delimited-text reports appear in SkyCD as ordinary
catalogs: browse the volumes and folders it recorded, search for entries, and see the details it
stored. SkyCD can also write these formats, so you can save a SkyCD catalog as a report that can
be opened back in Disk Explorer Professional. The original file is never changed; a save always
writes a new file.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Disk Explorer Professional Fileformats" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.DiskExplorer.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the files from `lib/net10.0/` (the plugin
   assembly plus the text-encoding and parsing libraries it needs) into a new folder under your
   SkyCD plugin folder (set under **Options → Plugins → Plugin folder**). The package carries no
   copy of the SkyCD SDK assembly, because SkyCD provides that one itself.
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

The same package is published to the SkyCD GitHub Packages feed, and the marketplace feed lists
every released version, so the marketplace route is the simplest one.

## Opening a catalog

Choose **File → Open…** (`Ctrl+O`) and pick the file. The plugin adds these file types to the
dialog: **Disk Explorer Professional Database** (`.ded`), **Disk Explorer XML Report** (`.xml`),
**Disk Explorer HTML Report** (`.htm`, `.html`) and **Disk Explorer Delimited Text** (`.tsv`,
`.csv`, `.txt`). SkyCD loads the file as a catalog, and the stored details show on Properties
(`Alt+Enter`). To hand a catalog back as a Disk Explorer report, choose **File → Export…** and
pick one of those formats. The plugin adds no settings page and no window of its own.

## What this plugin supports

Imported from each source:

- **Native catalogs (`.ded`)**: the full tree: category folders, volumes, folders, archives and
  files. Entries carry the recorded size (folders also the total size of their contents),
  created, modified and added times, description, path, and any extra fields stored in the
  catalog.
- **XML reports**: volumes, category folders, folders, archives and files, with the recorded
  name, size, date, time, file type, description and file and folder counts. An entry whose
  report marks a thumbnail gets a `HasThumbnail` property. Fields the plugin does not recognize
  are kept on the entry, so nothing is silently dropped.
- **HTML report bundles**: the index page and the per-folder pages it links to. Navigation links
  are followed while links that leave the bundle or form a cycle are skipped and reported.
- **Delimited-text reports** (the program's "Special Export"): the separator is detected from
  comma, tab, semicolon or pipe, and the program's own column labels (Volume, Folder, File, Mark,
  Size, Date, Time, Comments) and common ones (VOLUME, PATH, ITEMTYPE, NAME, SIZE, DATE, TIME,
  TYPE, DESC) are understood. Unrecognized columns are kept as entry properties.

Saved from SkyCD:

- **XML report**: one report file with a title and the catalog tree, including descriptions and
  file and folder counts.
- **HTML report bundle**: an index page plus one page per category, volume and folder in a
  sibling folder, with navigation links.
- **Delimited text**: comma-separated for `.csv` and tab-separated for `.tsv`. Values that start
  with an equals sign, plus, minus or at sign get a leading apostrophe, so a spreadsheet program
  does not run them as formulas when you open the file there.
- **Native catalog (`.ded`)**: a catalog in the layout Disk Explorer Professional 3 reads.

## Not supported

- **Password-protected native catalogs**: a `.ded` file that asks for a password cannot be
  opened; SkyCD reports that the catalog needs a password.
- **Other native catalog versions**: only the one native catalog version the plugin knows
  imports; a different version produces an error.
- **Very large reports**: files past the processing limits (XML reports beyond 1,000,000
  entries, HTML bundles beyond 10,000 pages or 8 MB per page, delimited files beyond 10,000,000
  rows) are rejected with an error instead of being imported halfway.
- **Ambiguous delimited files**: a separator the plugin cannot identify, a UTF-16 encoded file,
  or a row with the wrong number of fields produces an error instead of a guess. A report with
  no explicit parent information for some entries imports as a partial catalog and says so.
- **Corrupt files**: a truncated or internally inconsistent catalog produces an error message
  rather than a partial result.
- **Overwriting**: a save always creates a new file; SkyCD refuses to replace an existing file,
  so the original catalog is never overwritten.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [CsvHelper](third-party-licenses/CsvHelper) (MS-PL OR Apache-2.0)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.DiskExplorer/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK, at the version pinned in `global.json`. The plugin and
  its tests build from the published `SkyCD.SDK`, `SkyCD.Testing` and helper packages, so no
  SkyCD checkout is needed. Restore needs access to the SkyCD GitHub Packages feed configured in
  `NuGet.Config`.
- Build and test. The repository has no solution file, so build the projects directly:

      dotnet build src/SkyCD.Plugin.FileFormat.DiskExplorer/SkyCD.Plugin.FileFormat.DiskExplorer.csproj -c Release
      dotnet test tests/SkyCD.Plugin.FileFormat.DiskExplorer.Tests/SkyCD.Plugin.FileFormat.DiskExplorer.Tests.csproj -c Release

  The tests use the fixture files bundled with the repository and synthetic test data, so
  running them needs no Disk Explorer Professional installation.
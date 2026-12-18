# FileSearch — Поиск файлов

Portable Windows GUI utility for fast file and document search (local PC profiles, folders, and network PCs) with a built-in explorer.

Портативная утилита Windows с графическим интерфейсом для быстрого поиска файлов и документов: по профилям этого ПК, по выбранным папкам и по сетевым компьютерам, со встроенным проводником.

## Features / Возможности

- Three search scopes: **This PC** (Desktop, Downloads, Documents and Pictures of every registered user profile), **By folders** (checked folders, local or UNC, optionally with subfolders) and **By computers** (list of network computer names, checked via `\\computer\c$\Users`).
- Search by file name, by file content, or both; case-insensitive; optional **exact phrase** (whole-word boundaries).
- Content search in text formats (TXT, LOG, CSV, JSON, XML, HTML, scripts, source code and more; UTF-8 with fallback to Windows-1251) and in Office Open XML documents: DOCX, XLSX, PPTX.
- Parallel search: several network computers at once and several threads for network folders (1–16, default 4).
- Computer list import from TXT/CSV (UTF-8 or Windows-1251), status table per computer, retry of unfinished computers.
- Folder tree with check marks and status colours (queued, running, completed, errors, interrupted).
- Live progress: current folder, counters of folders, files and hits; **Stop** button.
- Results grouped and selected by folder, server/drive or extension; **Select all**.
- Open a found file, reveal it in the built-in explorer or in Windows Explorer, delete selected files (with confirmation, permanently).
- Errors tab listing inaccessible paths with the reason.
- Single `.exe`, no installer, no external dependencies beyond .NET Framework.

## Build / Сборка

Requires .NET Framework 4.7.2 or later (Windows 10/11 include it).

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /codepage:65001 /out:FileSearch.exe ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /r:System.IO.Compression.dll /r:System.Xml.dll FileSearch.cs
```

The build also runs automatically in GitHub Actions (see `.github/workflows/build.yml`).

## License

[MIT](LICENSE) © 2026 GUK

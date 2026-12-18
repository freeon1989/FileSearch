<p align="center">
  <img src="assets/icon_preview.png" alt="FileSearch" width="104" height="104">
</p>

<h1 align="center">FileSearch — Поиск файлов</h1>

<p align="center">
  Портативный поиск файлов и документов для Windows.<br>
  A portable Windows utility for file and document search.
</p>

<p align="center">
  <a href="https://github.com/freeon1989/FileSearch/releases/latest"><img src="https://img.shields.io/badge/download-latest%20release-38BDF8?style=for-the-badge" alt="Download the latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-111C33?style=for-the-badge" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/.NET%20Framework-4.x-0EA5E9?style=for-the-badge" alt=".NET Framework 4.x">
  <img src="https://img.shields.io/badge/platform-Windows-06B6D4?style=for-the-badge" alt="Windows">
</p>

<p align="center">
  <a href="https://github.com/freeon1989/FileSearch/releases/latest"><strong>Скачать FileSearch.exe</strong></a>
  ·
  <a href="https://github.com/freeon1989/FileSearch/releases/latest"><strong>Download FileSearch.exe</strong></a>
</p>

<p align="center">
  <img src="assets/heroine_bg.jpg" alt="Киберпанк-героиня на обсидиановом фоне окна FileSearch" width="260">
</p>

<p align="center">
  <a href="#русский">Русский</a> · <a href="#english">English</a>
</p>

---

## Русский

**FileSearch** — портативная программа для Windows с тёмным неоновым интерфейсом. Ищет файлы по имени и по содержимому: на этом ПК, в выбранных папках и на сетевых компьютерах. Один файл `FileSearch.exe`, без установки и без сторонних библиотек.

Версия сборки — `1.0.0.0`.

### Возможности

Три области поиска:

| Область | Что просматривается |
|---|---|
| Этот ПК | Рабочий стол, Загрузки, Документы и Изображения каждого профиля из `ProfileList` |
| По папкам | Отмеченные локальные и сетевые папки, при необходимости вместе с подпапками |
| По компьютерам | Список имён ПК, проверка через `\\компьютер\c$\Users` |

- Поиск по имени файла, по содержимому или по обоим сразу. Сравнение без учёта регистра, с необязательной точной фразой.
- Текстовые форматы (TXT, LOG, CSV, JSON, XML, HTML, исходный код и другие) читаются как UTF-8, а при ошибке кодировки — как Windows-1251.
- Документы Office Open XML: DOCX, XLSX и PPTX. XML разбирается без внешних сущностей (защита от XXE).
- Несколько потоков: одновременно несколько компьютеров и несколько потоков для сетевых папок (от 1 до 16, по умолчанию 4). Остановка поиска не оставляет «висящих» задач.
- Список компьютеров можно вставить вручную или загрузить из TXT/CSV. Для каждого ПК есть состояние, ошибки и повторная проверка незавершённых.
- Дерево папок показывает очередь, проверку, успешное завершение, ошибку и отмену. Те же цвета — в таблице «Состояние ПК».
- Встроенный проводник: открыть файл, показать папку в программе или в Проводнике Windows.
- «Выбрать группы…» отмечает результаты по папке, диску/серверу или расширению. Есть «Выбрать все».
- «Удалить…» перед удалением показывает полные пути и просит подтверждение. Файлы удаляются без корзины.
- Вкладки «Ошибки» и «Состояние ПК» собирают недоступные пути и ход проверки.
- Окно 1280×780, тёмная шапка Windows 10/11, значок `assets/FileSearch.ico` и боковая панель с иллюстрацией. Панель скрывается кнопкой в заголовке и сама убирается, если ширина окна меньше 860 px.

### Интерфейс

<p align="center">
  <img src="assets/screenshot.png" alt="Главное окно FileSearch: вкладки «Этот ПК», «По папкам», «По компьютерам», поле поиска, таблица результатов и кнопки действий, справа — героиня в полный рост" width="900">
  <br><sub>Главное окно FileSearch 1.0.0</sub>
</p>

### Требования

- Windows 10 или Windows 11
- .NET Framework 4.7.2 или новее (входит в состав Windows 10/11)

### Как пользоваться

1. Скачайте `FileSearch.exe` из [последнего релиза](https://github.com/freeon1989/FileSearch/releases/latest) и запустите его.
2. Выберите область: «Этот ПК», «По папкам» или «По компьютерам».
3. Введите слово или фразу. Оставьте нужные флажки: «В имени файла», «В содержимом», «Точная фраза».
4. Нажмите «Найти». «Остановить» прерывает поиск, не дожидаясь конца обхода.
5. В «Результатах» откройте файл, его расположение или удалите отмеченные файлы после подтверждения.

### Скачать

| Файл | Описание |
|---|---|
| [FileSearch.exe](https://github.com/freeon1989/FileSearch/releases/latest) | Готовая программа для Windows |
| [FileSearch.exe.sha256](https://github.com/freeon1989/FileSearch/releases/latest) | Контрольная сумма SHA-256, перевод строки LF |

Проверка SHA-256 в PowerShell:

```powershell
Get-FileHash .\FileSearch.exe -Algorithm SHA256
Get-Content .\FileSearch.exe.sha256
```

В Linux или macOS:

```bash
sha256sum -c FileSearch.exe.sha256
```

Строка в `FileSearch.exe.sha256` имеет вид `<хеш>  FileSearch.exe` и заканчивается одним символом LF.

### Сборка из исходника

Компилятор `csc.exe` уже есть в .NET Framework. Команда запускается из корня репозитория, рядом должны лежать `FileSearch.cs` и каталог `assets`:

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /codepage:65001 /out:FileSearch.exe /win32icon:assets\FileSearch.ico /resource:assets\heroine_bg.jpg,FileSearch.heroine_bg.jpg /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.Xml.dll FileSearch.cs
```

Та же сборка выполняется в GitHub Actions на `windows-latest` (см. [`.github/workflows/build.yml`](.github/workflows/build.yml)). При отправке тега `v*` публикуется релиз с `FileSearch.exe` и `FileSearch.exe.sha256`.

Синтаксис исходника — C# 5. Отдельные пакеты NuGet не нужны.

### Лицензия

[MIT](LICENSE) © 2026 GUK

---

## English

**FileSearch** is a portable Windows utility with a dark neon interface. It searches by file name and by content on this PC, in chosen folders, and on network computers. The whole program is a single `FileSearch.exe`: no installer and no third-party libraries.

The assembly version is `1.0.0.0`.

### Features

Three search scopes:

| Scope | What is scanned |
|---|---|
| This PC | Desktop, Downloads, Documents, and Pictures of every `ProfileList` profile |
| By folders | Checked local and UNC folders, optionally including subfolders |
| By computers | Computer names, scanned through `\\computer\c$\Users` |

- Search file names, file contents, or both. Matching is case-insensitive, with an optional exact phrase.
- Text formats (TXT, LOG, CSV, JSON, XML, HTML, source code, and others) are read as UTF-8, then Windows-1251 if UTF-8 fails.
- Office Open XML documents: DOCX, XLSX, and PPTX, parsed with external entities disabled (XXE-safe).
- Parallel scan of several computers and several threads for network folders (1–16, default 4), with a Stop button.
- Import a computer list from TXT/CSV, watch per-PC status, and retry unfinished computers.
- Folder-tree and PC-status colors: queued, scanning, done, error, and canceled.
- Built-in explorer, plus Open file and Reveal in Windows Explorer.
- Select result groups by folder, drive/server, or extension, or select all.
- Delete asks for confirmation and shows the full paths. Files are removed without using the Recycle Bin.
- Errors and PC status tabs collect inaccessible paths.
- Default window 1280×780, dark Windows 10/11 title bar, `assets/FileSearch.ico`, and a side panel with the heroine artwork. The panel toggles from the header and hides automatically when the window is narrower than 860 px.

### Interface

<p align="center">
  <img src="assets/screenshot.png" alt="FileSearch main window: This PC, By folders, and By computers tabs, the search field, the results table, and action buttons, with the full-body heroine on the right" width="900">
  <br><sub>FileSearch 1.0.0 main window</sub>
</p>

### Requirements

- Windows 10 or Windows 11
- .NET Framework 4.7.2 or later (included with Windows 10/11)

### Usage

1. Download `FileSearch.exe` from the [latest release](https://github.com/freeon1989/FileSearch/releases/latest) and run it.
2. Choose This PC, By folders, or By computers.
3. Enter a word or phrase and keep the name, content, and exact-phrase options you need.
4. Click Find. Stop cancels the walk.
5. From Results, open a file, reveal it, or delete the selection after confirmation.

### Download

| File | Description |
|---|---|
| [FileSearch.exe](https://github.com/freeon1989/FileSearch/releases/latest) | Ready-to-run Windows program |
| [FileSearch.exe.sha256](https://github.com/freeon1989/FileSearch/releases/latest) | SHA-256 checksum, LF line ending |

Verify in PowerShell:

```powershell
Get-FileHash .\FileSearch.exe -Algorithm SHA256
Get-Content .\FileSearch.exe.sha256
```

On Linux or macOS:

```bash
sha256sum -c FileSearch.exe.sha256
```

`FileSearch.exe.sha256` contains `<hash>  FileSearch.exe` followed by a single LF.

### Build from source

`csc.exe` ships with .NET Framework. Run this from the repository root, with `FileSearch.cs` and the `assets` folder in place:

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /codepage:65001 /out:FileSearch.exe /win32icon:assets\FileSearch.ico /resource:assets\heroine_bg.jpg,FileSearch.heroine_bg.jpg /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.Xml.dll FileSearch.cs
```

The same command runs in GitHub Actions on `windows-latest` (see [`.github/workflows/build.yml`](.github/workflows/build.yml)). A `v*` tag publishes a release containing `FileSearch.exe` and `FileSearch.exe.sha256`.

The source stays on C# 5. No NuGet packages are required.

### License

[MIT](LICENSE) © 2026 GUK

# Browser History Explorer

A Windows desktop app for examining the Google Chrome or Microsoft Edge browsing history of a user on any computer in the Active Directory domain.

## Requirements

- Windows (domain membership is needed for Active Directory lookup, not for opening saved files)
- .NET 10 SDK to build; the installer includes the runtime (running a non-self-contained developer build requires the .NET 10 Desktop Runtime)
- For remote access: an account with administrator rights on the target device, since profiles/history are read through its `c$` share
- For remote access: the target device must be switched on and reachable

## Build, run, test

```powershell
dotnet run --project BrowserHistoryExplorer
dotnet test
```

## Using it

1. Pick a **Device** from Active Directory. The **User** list then shows profile folders found on that device, excluding shared/template folders. Before selecting a device, the User list contains Active Directory logins. You can also type names; a typed device is looked up when you leave its box.
2. Pick the **Browser** and choose **Load History**.
3. Type in the box under any column heading to show only rows containing that text (not case-sensitive). Filters on several columns combine. Click a heading to sort.
4. Alternatively, choose **Open History File...** to open a saved Chrome/Edge database from a local drive, USB drive, or UNC path. The file may be named `History` or have another name/extension. The original is not modified. Keep its matching `-wal` file alongside it if the saved database depends on that file.
5. To print, choose **Entire history**, **Filtered history**, or **Selected rows**, then **Print...**. Ctrl+click or Shift+click selects multiple rows. Entire history ignores filters; the other scopes use the current grid view and all scopes follow its sort order. The standard print dialog supports installed printers, including Microsoft Print to PDF. Reports include the loaded source and every grid field, with long text wrapped across pages rather than clipped.
6. The **Print:** dropdown follows your most recent action: entering a filter chooses **Filtered history**; selecting rows chooses **Selected rows**; clearing the selection, clearing all filter text, or clicking **Clear Filters** chooses **Entire history**. Clearing a selection chooses Entire history even if filters remain. You can manually override the dropdown before printing. **Clear Selection** removes the selection without removing filters.
7. Click **Help (F1)** or press **F1** for the built-in, searchable beginner's guide. It covers loading histories, filtering, row selection, printing/PDF, every grid column, and troubleshooting. In particular, Typed Count is the browser's URL-level typed-navigation total, not proof of manually entering the full address that many times.

## Windows installer

The Inno Setup installer targets supported 64-bit Windows 10/11 systems (Windows 10 version 1809 or later is enforced by Setup; the OS must also be supported by .NET 10). It bundles the .NET runtime, WPF, and SQLite. No SDK, browser, or separate runtime installation is needed on the destination computer. It does not support macOS, Linux, or 32-bit Windows.

Install by running `artifacts\installer\BrowserHistoryExplorer-Setup-1.0.1-win-x64.exe`. It installs for the current Windows user, adds a Start menu shortcut, offers an optional desktop shortcut, and registers an uninstaller in Windows Settings > Apps. Setup does not require administrator privileges or grant access to remote devices. Domain connectivity and remote permissions are still required for remote history; saved files can be opened without a domain.

To rebuild, install Inno Setup 6.3 or later and run:

```powershell
.\installer\Build-Installer.ps1
# Optional custom compiler path/version:
.\installer\Build-Installer.ps1 -IsccPath 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe' -Version '1.0.2'
```

The script publishes a self-contained Release build, compiles the installer, and retains the published payload under `artifacts\publish\win-x64`. The setup executable is not digitally signed; Windows may display an unknown-publisher/SmartScreen warning. For organization-wide distribution, sign it with your organization's trusted code-signing certificate.

Documentation and test names are fictional. Builds map source paths to a neutral `C:\Source` location and disable Source Link/revision stamping so application assemblies/debug symbols do not disclose the developer's local source directory or repository mapping. The installer build checks application binaries/symbols for the current developer's source and user-profile paths before packaging. Build caches and Git metadata are not release deliverables; share the installer rather than an entire working-folder copy.

The app reads

```
\\{Device}\c$\Users\{User}\AppData\Local\Google\Chrome\User Data\Default\History
\\{Device}\c$\Users\{User}\AppData\Local\Microsoft\Edge\User Data\Default\History
```

## Notes

- The grid shows one row per visit, newest first, with times in this computer's local time zone. **Visit Count** and **Typed Count** are totals for the URL.
- Only the browser's `Default` profile is read.
- The profile folder on a device does not always match the login name (for example `sample.user.EXAMPLE`). If a history is not found, type the folder name into the **User** box.
- A running browser keeps `History` locked, so the app copies it to a temporary folder, reads the copy, and deletes it.

## Layout

- [BrowserHistoryExplorer/Services](./BrowserHistoryExplorer/Services): Active Directory lookup, UNC path building, and reading the History database
- [BrowserHistoryExplorer/Models](./BrowserHistoryExplorer/Models): browsers, history rows, and column filters
- [BrowserHistoryExplorer/MainWindow.xaml](./BrowserHistoryExplorer/MainWindow.xaml): the window and grid
- [BrowserHistoryExplorer.Tests](./BrowserHistoryExplorer.Tests): unit tests

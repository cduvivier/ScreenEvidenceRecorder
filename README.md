# Screen Evidence Recorder 0.1 (prototype)

Windows Forms, C#, .NET Framework 4.0; targets Windows 7 through Windows 11.

## Cloud build (no Visual Studio required)
1. Create a private GitHub repository.
2. Upload the contents of this folder, preserving `.github/workflows/build.yml` (use GitHub web UI or git).
3. Open Actions > Build Windows EXE > Run workflow.
4. Download the artifact `ScreenEvidenceRecorder-Windows`, extract, run EXE.

The workflow installs .NET 4.0 reference assemblies from NuGet on a Windows runner and compiles with MSBuild. It has not been executed or validated in this environment. If the workflow fails, inspect the Actions log.

## Operation
- Tray icon: pause/resume, capture, open captures, edit/reload settings, toggle startup, exit.
- Settings: `%APPDATA%\ScreenEvidenceRecorder\settings.ini`.
- Captures: `%USERPROFILE%\Documents\ScreenRecorder` by default.
- Default maximum 5120 MB; JPEG quality 65; 3-second periodic captures; mouse click and foreground-window-change triggers.
- Retention deletes oldest JPGs in the capture folder only. It does not delete subfolders. To preserve an image, move it to a different folder.
- To exclude programs, set `IgnoredProcesses=outlook;teams` using process names without `.exe`.
- Settings are reloaded via tray menu. The executable must run in the logged-in user's desktop session.

## Limitations / security
- Prototype, not yet tested on Windows 7 or 11. Test before relying on it for FAT evidence.
- Capture is of the *visible rectangle* of the active window, so overlapping windows may appear; protected/DRM surfaces may be blank.
- A 64-sample fingerprint filters identical-looking captures, not all near-duplicates.
- Every screenshot may contain confidential data. Pause when handling sensitive information, exclude apps, and use a restricted folder.
- Periodic captures may generate many files. The cap is enforced after each save, not a strict instantaneous quota.
- Protected evidence mode and CSV metadata are not included in this prototype.
- Windows 7 is unsupported by Microsoft and should only be used in an approved isolated environment.

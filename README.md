# Jellyfin Collection Manager 1.7.0-preview.1

Experimental transitional WPF shell hosting the v1.6.4 WinForms workspace. Existing artwork and collection functions are retained in source; Windows build and runtime are not verified. Use `--classic` to start the original workspace if the shell fails. The full native WPF migration, rename/merge/delete, restore, custom rules, installer and updater are not implemented.

Run Build-Windows.cmd with .NET 8 SDK. Keep the stable v1.6.4 separately. To create a private GitHub repository, install Git and GitHub CLI, then run `powershell -NoProfile -ExecutionPolicy Bypass -File .\Create-GitHub-Repository.ps1` from this folder. Git may require user.name and user.email configuration. The included Actions workflow builds Windows artifacts on pushes and tags; it does not publish releases or install updates. Never commit API credentials or library exports.

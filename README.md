# Jellyfin Collection Manager 2.0.0

Windows x64 desktop application for managing Jellyfin collections. Native WPF interface, dashboard with distinct media counts, collection membership editing, smart suggestions, overlap analysis, artwork management, manual and automatic collection backups, and GitHub release updates.

## Getting started
Download the executable from Releases and run it. Enter the Jellyfin server URL and API key in Settings. HTTPS or loopback HTTP is supported. Existing local settings are retained. Use --classic for the original WinForms interface or --legacy-shell for the transitional shell.

## Artwork and backups
Import local images, direct HTTPS image URLs, TMDB matches or ChatGPT artwork requests. Optional OpenAI image generation requires a separately billed API key. TPDb is browser-assisted. Review artwork before upload. Backups cover existing collection membership, posters and primary backdrops, not the complete Jellyfin database. Restores require matching server identity. Franchise suggestions are heuristic and require review.

## Privacy and updates
Keys are encrypted using Windows DPAPI in %LOCALAPPDATA%/JellyfinCollectionManager. Never commit keys, backups or library exports. Collection metadata may be visible to restricted users; review Jellyfin permissions separately. Updates use public GitHub releases and SHA-256 checksums; installation requires a writable executable directory. Restart and rollback still require end-to-end validation.

## Build
Use .NET 8 SDK on Windows: dotnet publish JellyfinCollectionManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish

GitHub Actions builds executable artifacts and publishes releases on matching version tags.

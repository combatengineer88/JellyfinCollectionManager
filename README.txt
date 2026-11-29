Jellyfin Collection Manager 1.6.4 — incremental source preview
Run Build-Windows.cmd with .NET 8 SDK installed.
New: comparison dialog, custom collection drafts, poster upload, member artwork viewer, right-click editing.
Keep v1.5.0 as fallback. Windows build and live API tests not performed. Poster upload endpoint requires live verification. No collection deletion or automatic merge included.

Artwork: select a collection and choose Find / Generate artwork. TMDB requires a read access bearer token. OpenAI requires separate API billing and access to gpt-image-1. Each paid generation requires confirmation. Free local covers use typography and geometric backgrounds, not AI. Approve to cache a draft or upload to an existing collection. New collections offer cached artwork only if the server reports no existing image. No automatic paid batches. ComfyUI, integrated member thumbnails and automatic composite covers are not included in this release. Windows build and live endpoints require testing.

ChatGPT Artwork Manager: select missing or check rows, export JSON, upload JSON to ChatGPT, save separate images using request ID filenames, import matching images or manually select a row. Each image requires approval. Existing artwork replacement requires separate confirmation. Export contains collection names and prompts only; review for private names. No direct ChatGPT connection. Suggested artwork is cached and offered on new collection creation. Windows compilation and live testing not performed.

1.6.4 hotfix: explicit STA entry point, owned export dialogs, classic Save dialog, asynchronous JSON writing and export confirmation. Windows runtime testing required.

1.6.4: Find / Generate artwork now includes Browse TPDb (opens default browser), Preview TPDb URL, Import image, and drag/drop onto the preview. Choose Backdrop before loading a landscape image. Approve / save artwork retains the existing Jellyfin confirmation or suggested collection cache workflow. TPDb requires no API key in this app; website access and asset availability depend on TPDb. If a direct URL fails, download manually and import the file. TMDB remains optional. No automated scraping or embedded browser. Windows build and live service tests not performed.

NTCU floating AI widget installer (fixed self-copy error).
1. Extract ZIP completely.
2. Run Install_AI_Widget.bat.
3. Open http://localhost:5080/ then Ctrl+F5.
4. Browser Console: document.querySelector("#ntcu-floating-assistant")
Installer skips copying an asset if source and destination are the same file.
No changes to app.js, backend, database or admin panel.

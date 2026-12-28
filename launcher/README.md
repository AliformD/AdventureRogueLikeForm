# Launcher art

Pictures for the game launcher (not used inside the game itself).

- `wallpaper-1920x1080.png` and `wallpaper-3840x2160.png`: the launcher wallpaper (hero on a cliff facing a dragon).
- `*-no-title.png`: the same wallpaper without the "Adventure Rogue-Like" title, for launchers that show their own title.
- `icon-1024.png`: the game icon, big. The game itself uses `godot/icon.png` (window icon) and `godot/icon.ico` (the .exe icon, set in the Windows export preset).
- `svg/`: the source pictures. Make them again with `tools/make_launcher_art.py`, then `node tools/render_svg.js launcher/svg/wallpaper.svg out.png 1920 1080`.

Silhouettes are from game-icons.net (CC BY 3.0): see `godot/CREDITS.md`.

PolarLVD op10 - plug and play package
https://github.com/polarix213/PolarLVD

PolarLVD runs the Xbox Series version of GTA VI natively on Windows.
You need YOUR OWN unpacked copy of the game. No game files are included.

HOW TO LAUNCH
1. Unzip this PolarLVD folder anywhere (not in Program Files), e.g. C:\Games\PolarLVD.
   Do NOT unzip the "Source code" zip into the same folder: the game refuses to start there.
2. Double-click "PolarLVD Launcher.exe".
   - It finds your game folder by itself (or click Browse and pick the folder with
     game_scarlett_master.exe) and shows your game version.
   - It offers a "GTA VI - PolarLVD" icon on your desktop: double-click it to start the game directly.
3. Pick a mode and press PLAY:
   - Standard (any card): DLSS on NVIDIA, FSR otherwise
   - 60 FPS (RTX 40 / 50): 30 fps rendered + DLSS frame generation 2x
     (our tested setup: RTX 5060 8 GB, i7-14700F, 32 GB RAM)
   NVIDIA cards: the first PLAY asks for admin rights once, to raise the NVIDIA shader heap
   (without it the game can crash after loading, 0x887A0005).

If Windows SmartScreen says "Windows protected your PC": click "More info" then "Run anyway"
(the launcher is not code-signed; its source is in the repo, package/launcher/Launcher.cs).

IN GAME
F10 settings, F9 fps panel, Alt+Enter fullscreen. Controller and keyboard/mouse both work.
The first session can show objects a moment late while shaders are prepared (no freezes).

WHERE THINGS GO (all inside this folder)
data\     your saves and settings
backups\  a copy of your saves at every start and exit (20 newest kept)
cache\    shader cache (grows on first sessions, can be deleted)
logs\     one log per session (attach it when you report a problem)

ADVANCED
bin\launch.ps1 (-Fg60, -Check) and bin\setup.ps1 do the same as the launcher from PowerShell.

REQUIREMENTS
Windows 10/11 64-bit, a DirectX 12 card with up-to-date drivers (NVIDIA RTX 20+ recommended),
16 GB RAM (32 GB better). Frame generation needs an RTX 40 or 50 card.

LICENSE
PolarLVD.exe, the launcher and the shaders in bin\shader-replace are GPL-3.0-or-later (LICENSE.txt),
built from https://github.com/polarix213/PolarLVD (based on LarpCity, VIctory and Darner).
Third-party files: see THIRD-PARTY.txt.

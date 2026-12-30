TIME CRISIS 3     /     LOCAL WINDOWS RELEASE

Run Time-Crisis-3-Windows-Setup.exe on Windows x64. Choose the folder
with your arcade card(s) and DVD. Choose the System 246 BIOS or leave
it blank to search for sys246.zip, sys246.7z or r27v1602f.7d. Select
a new writable folder for installation. Allow at least 8 GB of free
space. No separate compiler, Python installation or admin rights required.

0.1.3 stabilizes movies, gameplay and the HUD on progressive displays.
The film filter also follows diagonal edges when reducing comb artifacts.
Master volume now runs from 0 to 100 percent in both menus. The default
70 percent matches the old 203 percent. Start low if you had turned up
your speakers. Saved values up to 100 keep their percentage. Higher
values map to the nearest available level, capped at the new maximum.

Supported local program revisions
  TST1 A10    timecrs3
  TST2 A9     timecrs3e
  TST3 A9     timecrs3u

Check files verifies the BIOS, recognized program revisions and every
DVD sector in a temporary directory before you install. It does not
compile or start the game. Allow space for a temporary DVD copy.

For MAME, choose the roms folder or its parent. Example layout
  roms/sys246.zip
  roms/timecrs3.zip
  roms/timecrs3e.zip
  roms/timecrs3u.zip
  roms/timecrs3/tst1dvd0.chd
Merged archives may contain all three cards. Separate clone archives can
share one DVD. Also supported are chd/timecrs3 and chds/timecrs3 under
the selected folder. Use standard set names in a large collection.

Use PS2, IC002 or BIN card files, ZIP, or 7z with installed 64-bit 7-Zip.
The 8 MiB tstNvera.ic002 contains the card data. The separate _spr file
and I/O firmware are not used. Recognition checks the program inside
each card. MAME names alone do not guarantee a supported revision.
Archive layouts were tested with local A10/A9 card contents. Original
MAME checksums were compared with the catalogue only.

DVD formats include recognized CHD v5 and the verified NM00012 ISO.
Keep your originals separately.
This package contains no game, BIOS, card files or generated guest modules.
Setup builds all recognized boards. Adding another board requires a new
folder. Updating an existing installation replaces the host files and
the film filter. Your game data, profiles and calibration stay in place.

Open Play Time Crisis 3.exe. Use Startup to select solo or local co-op.
Use Co-op / LAN to assign controllers and guns. Press Esc for Input Test,
calibration, audio, chapters and settings. Hold Shift to restore the menu.
In Sveakungen Arcade select Time Crisis 3 and use Locate game if needed.

Updates checks for signed setup releases. For an offline update, keep
TC3-release.txt beside the setup and choose the local folder in Updates.
Close the game and launcher before updating. Profiles, SRAM and input
calibration are stored locally. Keep a backup before moving an installation.
No online release is assumed. The local signature covers the version and
SHA-256 of Setup. It is not a Windows Authenticode certificate.

Third party notices are in licenses, resources/fonts and Font-Awesome.txt.

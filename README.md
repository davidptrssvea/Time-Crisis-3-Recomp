# Time Crisis 3 Recomp

A Windows x64 launcher, installer and native runtime for your own Time Crisis 3 arcade media. Play solo as either player, use local split screen or connect two PCs over LAN. The game, card data, System 246 BIOS and generated game modules are excluded.

## Add TC3 to Sveakungen Arcade

1. In Arcade, open **Settings → Check versions**. If offered, choose **Update Arcade 0.2.6** and restart Arcade. Both editions work. You can leave TC3 uninstalled until you want to play.
2. Select **Time Crisis 3 → INSTALL → Check online**. Arcade verifies the signed release information and the installer before opening Setup. Follow steps 2 and 3 below using [your own supported media](#supported-media).
3. Already installed? Choose **Time Crisis 3 → Game Settings → Locate game** and select **Play Time Crisis 3.exe**. Use **Start** to open the launcher or **Direct Start** to play with your saved settings.

If Arcade cannot update or Windows blocked the older illustrated 0.2.5 build, leave protection enabled and any quarantined files in place. Close Arcade and extract the [matching 0.2.6 edition](#optional-sveakungen-arcade-026) into your existing portable Arcade folder. Keep your Data and Artwork folders. You do not need to install TC4.

## Install on Windows

1. Download [Windows Setup 0.1.3](https://github.com/davidptrssvea/Time-Crisis-3-Recomp/releases/download/v0.1.3/Time-Crisis-3-Windows-Setup.exe). It includes **Play Time Crisis 3.exe** and **TC3 Updates.exe**. No separate development tools are needed to play.
2. Select your program cards and DVD folder, then your System 246 BIOS. Use **Check files** to verify the media before installing.
3. Choose a new writable folder with at least 8 GB free. Setup builds each recognized board locally. Keep your original files.
4. Open **Play Time Crisis 3.exe**. Select a board and play mode in Startup. Assign controllers under Co-op / LAN. Press Esc in game for Input Test, calibration, chapter selection and audio settings. Hold Shift at launch to restore the menu.

**Start with your speakers low.** Master volume now runs from 0 to 100%. The default 70% corresponds to about 203% on the previous scale.

## Supported media

| Program card | MAME set name |
| --- | --- |
| TST1 A10 | timecrs3 |
| TST2 A9 | timecrs3e |
| TST3 A9 | timecrs3u |

Use a recognized CHD v5 or NM00012 ISO and a compatible card. Setup accepts loose card files, ZIP and, with 64-bit 7-Zip installed, 7z. Choose the roms folder or its parent for a MAME layout. Merged cards and separate clone archives can share the same DVD. The program inside each card determines compatibility. Archive layouts were tested with local A10/A9 data. Catalogue checksum comparisons alone do not establish compatibility with every dump.

See the [installation guide](dev/release/Readme.txt) for file names, BIOS detection and update instructions.

## Optional Sveakungen Arcade 0.2.6

Choose one portable launcher. Extract it to a writable folder and open **Sveakungen Arcade.exe**. Select Time Crisis 3 and use **Locate game** to point to **Play Time Crisis 3.exe** if necessary.

- [Illustrated edition](https://github.com/davidptrssvea/Time-Crisis-3-Recomp/releases/download/v0.1.3/Sveakungen-Arcade-Windows-x64.zip) with original AI-generated card artwork
- [No AI Artwork edition](https://github.com/davidptrssvea/Time-Crisis-3-Recomp/releases/download/v0.1.3/Sveakungen-Arcade-No-AI-Artwork-Windows-x64.zip) with text titles and optional custom images

Both editions use the same TC3 installer. You can also use the included game launcher on its own.

## Updating and testing

Close the game and launcher before updating. Back up profiles, calibration and SRAM. To update offline, put [TC3-release.txt](https://github.com/davidptrssvea/Time-Crisis-3-Recomp/releases/download/v0.1.3/TC3-release.txt) beside Setup and select the folder in TC3 Updates. The update signature authenticates the version and Setup digest. It is separate from Windows Authenticode. Download [SHA256SUMS.txt](https://github.com/davidptrssvea/Time-Crisis-3-Recomp/releases/download/v0.1.3/SHA256SUMS.txt) to check individual release files.

See [release notes and known issues](RELEASE.md) for the automated campaign results and a TST2 audio issue.

## Build from source

The easiest option is the [complete source package](https://github.com/davidptrssvea/Time-Crisis-3-Recomp/releases/download/v0.1.3/TC3-0.1.3-Source.zip). Extract it to a short ASCII path without spaces and follow [BUILD.md](BUILD.md).

A Git checkout or GitHub-generated source archive omits the large offline build dependency. Download the same complete source package first. From the project root, run the following with Python 3.12 or later, adjusting the archive path as needed.

```bat
python -B restore_sdk.py ..\TC3-0.1.3-Source.zip
python -B build.py --verify
```

Continue with the build instructions in [BUILD.md](BUILD.md). The restore script checks both hashes and extracts only the required dependency. It makes no network requests.

See the [shared code license](base/LICENSE), [upstream baselines](base/dependencies/BASELINES.md) and [third-party notices](base/installer/notices-review). This independent project is unaffiliated with the original game publisher. Please keep copyrighted game data and personal settings out of issues and pull requests.

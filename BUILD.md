# TC3 0.1.3 Windows sources

Extract to a short path such as C:\TC3src. Use the x64 Native Tools prompt from Visual Studio 2022 with MSVC, the Windows SDK and the .NET Framework C# compiler. Python 3.12 or newer, CMake, Ninja and Windows PowerShell must be on PATH.

Run the following commands in the extracted folder.

~~~bat
python -B build.py --verify
python -B build.py 2
~~~

The second argument is the number of compilation jobs. Use a fresh folder after editing headers. For an interrupted build with the same tools and headers, use `python -B build.py 2 --resume`.

The shared baseline in base includes the native source, SDL and libchdr archives, the offline Windows SDK bundle, license texts and a recompiler. The first step builds the shared libraries and tools. Intermediate host and transport files have names inherited from TC4. The Python and C++ source in dev applies the TC3 input, audio, graphics, storage and gameplay changes at build time. The launcher and setup are built with Roslyn. Intermediate files stay under base/out and build.

To test the dialogue filter with MSVC, run `cl /nologo /std:c++20 /EHsc dev\release\test_dialog.cpp` and then `test_dialog.exe`. The test uses no game data.

The resulting local setup is in release. No private signing key is needed. The updater contains only the release verification key. Local builds do not generate signed update metadata. Refer to dev/release/Readme.txt for local installation with your own media. Keep the installation, card data, generated guest modules, firmware and personal settings out of source archives.

The source manifest lists the input files before compilation. See base/LICENSE, base/dependencies/BASELINES.md and base/installer/notices-review for the shared code and third-party notices.

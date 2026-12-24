# ImageToText Panda

A panda that floats on the Windows desktop and converts files in one click. Select a file, click the panda, pick a tool.

- `src/Panda.Core`: the 33 tools. `Tools.cs` is the one list that everything uses.
- `src/Panda.App`: the panda, circle, More Tools panel, results, settings.
- `src/Panda.Tests`: runs every tool on sample files and checks the content of the result.
- `installer/panda.nsi`: the installer.

**Build on Windows:** run `build.ps1`. **Build on GitHub:** push this folder; the Actions tab then offers `PandaSetup` to download.

**Check the windows:** `ImageToTextPanda.exe --selftest folder` opens every window, saves pictures and writes `selftest.txt`.

Word, Excel and PowerPoint files use Microsoft Office when it is installed, then LibreOffice, then a built-in converter that needs Microsoft Edge. Old `.doc` and `.ppt` files need Office or LibreOffice.

Translation languages are downloaded once from Hugging Face when first used. Swahili works as a target language only.

Text in pictures is read with PP-OCRv6 (`assets/ocr`). A small model is built in; a larger one for difficult pictures can be downloaded in Settings. On 80 generated test pictures (blurred, tilted, sideways, upside down, small, shadowed) 99.8% of characters were right, against 63.0% with the Tesseract setup used in version 1.0. These pictures use computer fonts, so expect lower scores on handwriting and very poor photos.

Download Image searches Openverse and Wikimedia Commons for free-to-use pictures of at least 1600 pixels. Check the licence shown before publishing a picture.

Sign PDF adds a visible signature (drawn, typed or from a photo), dates and text. It is not a certificate-based digital signature. Saved signatures are encrypted for the current Windows user.

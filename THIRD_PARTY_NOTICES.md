# Third-party notices

COPE includes or depends on the following projects. Their licenses apply to
those components; the PolyForm Noncommercial license applies to COPE itself.

| Component | License | Link |
| --- | --- | --- |
| DemoFile.Net | MIT | https://github.com/saul/demofile-net |
| SharpCompress | MIT | https://github.com/adamhathcock/sharpcompress |
| SharpSevenZip | LGPL-3.0-or-later | https://github.com/JeremyAnsel/SharpSevenZip |
| 7-Zip native libraries (bundled with SharpSevenZip) | LGPL + unRAR restriction | https://www.7-zip.org/license.txt |
| ZstdSharp.Port | MIT | https://github.com/oleg-st/ZstdSharp |
| Vue | MIT | https://github.com/vuejs/core |
| Vite | MIT | https://github.com/vitejs/vite |
| Tailwind CSS | MIT | https://github.com/tailwindlabs/tailwindcss |

The bundled 7-Zip native library is used only to extract RAR archives. The
unRAR restriction applies to using the unRAR source to create a RAR compressor;
COPE only reads RAR files.

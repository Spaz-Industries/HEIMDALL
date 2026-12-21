# HEIMDALL artwork provenance

The raster artwork in `Masters/` was generated with OpenAI image generation at Scott McIntosh's direction for HEIMDALL, Simulation Control Manager. It includes the approved square tactical display, bridge H, product lockup, color icon, and monochrome icon. These are branding illustrations, not operational AEGIS displays or a claim of verified military symbology.

The approved artwork is resized without redrawing into production masters: 768-pixel product logo, 1200 × 400 banner, and 512-pixel icons. Full-resolution originals remain in the original generated-image collection. These production sizes keep repository transfers small. `python scripts/generate_heimdall.py` uses Pillow to resize, letterbox, and package committed PNG, Windows ICO, and installer BMP derivatives. There is no vector master. The banner is contained without distortion; installer images are 24-bit RGB. ICO frames use explicit 32-bit BGRA DIB payloads, one color plane, and DWORD-aligned AND masks. WPF window icons use PNG directly. Both icons contain 16, 20, 24, 32, 40, 48, 64, 128, and 256 pixel frames.

`manifest.json` records SHA-256 hashes for the generator, masters, and packaged artwork. `python scripts/check_branding_assets.py` validates committed assets without Pillow. Normal builds do not require image generation or Pillow. Distribution notices include this provenance. Free-edition artwork has separate provenance in `FreeEdition/PROVENANCE.md`.

Encoding references: [Microsoft icon guidance](https://learn.microsoft.com/en-us/windows/win32/uxguide/vis-icons) and [BITMAPINFOHEADER](https://learn.microsoft.com/en-us/previous-versions/dd183376(v=vs.85)). The uncompressed BI_RGB image-size field is zero; directory payload lengths and the frame regression test enforce complete bitmap/mask bounds.

## Simulator selection artwork

The five committed PNGs in `Simulators/` are lossless rectangular crops of the full-size top-row badges from Scott McIntosh's approved HEIMDALL Simulator Icon Concepts image (Image 2; source SHA-256 `04f4dddd2e291ce1846e43e00eba77783162166d52b937767f5d0bd5ac8fc10c`). The aircraft, spacecraft, colors, lettering, and frames are preserved without redrawing, resampling, or compositing. The filename is the simulator's stable backend ID. These are raster assets, not vector originals; the product artwork generator hashes but does not regenerate them. The application loads them from embedded WPF resources with no network access.

The artwork depicts recognizable third-party simulator names, imagery, and faction symbols. The selection UI identifies compatible simulators, not official affiliations or endorsements. The approved concept's copyright-safe label is not a verified rights clearance; review applicable trademark and artwork permissions before distributing the assets publicly.

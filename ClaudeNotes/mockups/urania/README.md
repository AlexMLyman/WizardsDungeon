# Constellation figures from Urania's Mirror (mockup, 2026-12-28)

For the amulet special, Constellation: each constellation's figure from *Urania's Mirror* (Sidney Hall, 1824, public domain; scans from Wikimedia Commons), lined up with the real stars and dithered in the game's teal.

- `out/` one PNG per constellation, 160 dots across the long side. `out_sheet.png` shows them all.
- `dbg/` each plate with red rings where the real stars land: use these to check the line-up.
- `allfigs.py` does it all (`python -I allfigs.py [plate name ...]`). `fetch.py` downloads the plates. `bsc5.dat.gz` is the Yale Bright Star Catalogue (public domain).
- The earlier hand-lined-up Leo and Scorpius are `render.py` / `urania_dither.png`.

How: star marks found on the plate, matched to the catalogue (a search over pairs of bright stars, then a fit that allows the plate's own distortion); the figure cut out by its hand colouring; on plates with several figures each pixel goes to the constellation with the nearest star.

Known gaps: white figures (Pegasus, Cygnus, Columba, Monoceros) aren't coloured, so the cut misses them; crowded plates (Hydra and its neighbours, Eridanus and Cetus, Hercules) split badly; small constellations on shared plates (Lacerta, Vulpecula, Equuleus, Sextans, Antlia, Coma Berenices, Caelum, Sculptor, Fornax, Microscopium, Telescopium, Corona Australis) didn't come out.

## The proposed set (2026-12-28)

`../constellation_set.png`, made by `sheet_iconic.py`. Three groups:
- **Familiar sky:** the well-known constellations. Ursa Major, Leo, Scorpius and Canis Major use the Urania figures. Orion and Cassiopeia are star patterns only, because their Urania figures didn't read. `real_rey.py` redraws the lines so the stick figure itself reads.
- **Wizard's sky:** made-up figures drawn in code (`iconic.py`, output in `iconic/`).
- **Zodiac signs:** the zodiac glyphs drawn as constellations, also in `iconic.py`.

`allfigs.py` `EXTRA` adds white, uncoloured parts of a figure back by hand. So far that's the two lions' snouts.

## Wizard's sky from old engravings (2026-12-28)

`figures2.py` cuts each figure from a public-domain scan in `sources/` and places the stars by hand, in source pixels. Output goes to `wizard/`; set `FIGARGS=--grid` and give an output folder to get gridded versions. All scans are from Wikimedia Commons and all are tagged public domain:
- `dragon.jpg`: Aldrovandi, *Serpentum et draconum historiae* (1640), "Draco Aethiopicus". File: Dragon 1 Aldrovandi.jpg
- `skulls.jpg`: Vesalius, *De humani corporis fabrica* (1543), the third skull. File: Vesalius Fabrica skulls.jpg
- `sunmoon.png`: *Nuremberg Chronicle* (1493), the moon. File: Nuremberg chronicles f 76r 3.png
- `owl.jpg`: Martinet, *Histoire des oiseaux*, "Grand duc". File: François-Nicolas Martinet - Histoire des oiseaux - IV - Grand duc.jpg
- `keys.jpg`: Deutsche Fotothek df_tg_0008576, a plate of keys, top-left key.
- `vessels.jpg`: Deutsche Fotothek df_tg_0000601, alchemical vessels, retort H.
- `ouroboros.jpg`: the ouroboros from a Greek alchemical manuscript. File: Serpiente alquimica.jpg
- `dragon2.jpg`: Aldrovandi (1640), "Draco alter Aethiopicus". File: Dragon 2 Aldrovdani.jpg. Replaces `dragon.jpg`.
- The flask is G on the same Fotothek vessels plate. It replaces the retort.

## One style for everything (2026-12-28)

`sky_set.py` draws every constellation in the Orion/Cassiopeia style: stars joined by thin dithered bands, with no figure fill. The real ones use catalogue positions. The zodiac signs are a handful of stars each, and the made-up figures are plain star patterns. The sheet is `../constellation_sky_set.png`, and each figure is also saved to `sky_set/`.

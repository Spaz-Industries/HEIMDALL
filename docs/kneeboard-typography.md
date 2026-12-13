# Kneeboard text settings

Open **Kneeboards > Text settings...** to preview the selected controller using the same renderer as exported PNGs. **Settings > Kneeboard text settings...** opens the same editor with a sample controller.

- **Preferred label size**: desired text size in pixels on the final 1200 x 1600 page (default 28).
- **Minimum readable size**: lower limit before the function moves to a continuation page (default 22).
- **Line spacing**: wrapped line-height multiplier (default 1.2).

Try 32 / 26 first if the defaults remain too small in your headset. Inspect the real exported PNG in DCS; window zoom changes only the displayed preview. Larger text can create more pages. Apply and save changes the active profile; Cancel leaves it unchanged. Preview defaults does not save until Apply.

Labels wrap inside their callout and may shrink only as far as the chosen minimum, measured after artwork scaling. Functions that still do not fit appear in readable continuation tables, identified by physical input and controller caption. A short input reference appears on the drawing where it fits. Blank unassigned artwork callouts remain blank. Existing base, UI Layer and modifier colors retain their shared configuration.

One `KneeboardTypography` value drives controller artwork, generic controller tables and continuation pages. Interactive assignment diagrams keep their own display sizing. Page headings, summary tables and legend typography are outside this controller-label setting.

The active data profile stores `kneeboard-typography.json`. DCS module exports pin the selected value into their portable snapshot under `config/kneeboard-typography.json`, so later package builds reproduce it without reading this computer's preferences. Changing preferences affects newly generated output; existing archives and exported snapshots retain their settings.

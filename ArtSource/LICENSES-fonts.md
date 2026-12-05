# Font sources

## Title font: Cinzel Decorative Black

Since version 2.15 the game's name ("PYRAMID" on the menus and in the intro film,
"THE PYRAMID IS WON" and "THE END") is drawn in Cinzel Decorative Black
(`Assets/Game/Scripts/TitleText.cs`).

| Item | Detail |
| --- | --- |
| Font | Cinzel Decorative Black |
| Files | `ArtSource/Fonts/CinzelDecorative-Black.ttf` (source copy) and `Assets/Resources/Title/CinzelDecorative-Black.ttf` (used by the game) |
| Source | Google Fonts repository, `ofl/cinzeldecorative` (https://github.com/google/fonts/tree/main/ofl/cinzeldecorative) |
| Copyright | Copyright (c) 2012 Natanael Gama, with Reserved Font Name 'Cinzel' |
| Licence | SIL Open Font License 1.1; full text in `ArtSource/Fonts/OFL-CinzelDecorative.txt` |

The OFL allows the font to be used, embedded and redistributed, including in a
commercial game sold on Steam and in this public repository. Its conditions:

- The licence text must go with the font. The installer copies
  `OFL-CinzelDecorative.txt` into the game's `Licenses` folder.
- The font cannot be sold on its own (it is only bundled with the game).
- It is shipped unchanged. A changed version could not use the name "Cinzel".

## Ankh beside the title

`Assets/Resources/Title/ankh.png` is the hieroglyph S34 (U+132F9) rendered from
Noto Sans Egyptian Hieroglyphs (SIL OFL 1.1, see `LICENSES-glyphs.md`) by
`ArtSource/make_title_art.py`. It is a rendered image, not the font itself.

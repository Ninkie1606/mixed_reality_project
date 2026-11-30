# Mixed Reality Project

Dit project combineert 3D-modellen uit Blender met een interactieve Unity Mixed Reality / VR applicatie (gericht op Meta Quest / OpenXR).

## Mappenstructuur

- **`mixed_reality/`**: Het Unity-project met de MR/VR-interacties, scènes en assets.
- **`blender/`**: De 3D-bronbestanden (`.blend`), textures en export-tools.
  - Modellen worden conform afspraak als FBX geëxporteerd naar `mixed_reality/Assets/Art/<Categorie>/` (prefabs in `Assets/Prefabs/<Categorie>/`).
  - Raadpleeg [`blender/README.md`](blender/README.md) voor de naamgevingsconventies, Git LFS locking en het exportscript.

## Git & Bestandsbeheer

- Grote binaire bestanden (`.blend`, `.fbx`, textures, audio) worden beheerd via **Git LFS**.
- Voer bij de eerste installatie eenmalig `git lfs install` uit.

## Credits

- Emoji in de berichten (`mixed_reality/Assets/_Project/UI/Emoji/`): [Twemoji](https://github.com/jdecked/twemoji) ("2764", "1f602", "1f605"), © 2022–present Jason Sofonia & Justine De Caires, © 2014–2021 Twitter, licentie [CC-BY 4.0](https://creativecommons.org/licenses/by/4.0/). Wijziging: de drie afbeeldingen zijn samengevoegd tot één atlas (`Emoji_Atlas.png`) voor TextMesh Pro.

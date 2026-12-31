# Third-party data and fonts

| Source | Used in | License |
|---|---|---|
| [SymSpell](https://github.com/wolfgarbe/SymSpell) (word and word-pair frequencies) | `src/words.bin` | MIT, `SymSpell-MIT.txt` |
| [wooorm/dictionaries](https://github.com/wooorm/dictionaries), English (SCOWL) | `src/words.bin`, `src/forms.tsv` | `Hunspell-en.txt` |
| [wooorm/dictionaries](https://github.com/wooorm/dictionaries), Persian (Lilak) | `src/words.bin` | Apache 2.0, `Lilak-fa.txt` |
| [FrequencyWords](https://github.com/hermitdave/FrequencyWords) by Hermit Dave | `src/words.bin`, `src/forms.tsv`, `src/finglish.tsv` | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| [Vazirmatn](https://github.com/rastikerdar/vazirmatn) | `assets/*.ttf` | OFL 1.1, `Vazirmatn-OFL.txt` |

The lists were filtered, merged and repacked by the scripts in `data-src/`. The three generated data files (`src/words.bin`, `src/forms.tsv`, `src/finglish.tsv`) contain adapted FrequencyWords content and are shared under CC BY-SA 4.0.

# CodeQL (GitHub)

A GitHub kódelemzője. Adatbázist épít a kódból, és lekérdezésekkel követi benne az adatot, típusokkal és teljes hívási gráffal. **Elemzési mélységben ez a mérce.** PHP-t nem támogat.

**Átvehető belőle:** a lekérdezések nyíltak (MIT), a gondolatmenetük forrásmegjelöléssel átültethető. A parancssori program nem: nem csomagolható a MANTIS mellé, és csak nyílt forrású kódon vagy kutatásra használható szabadon.

## Amit tud, és a MANTIS még nem

| Ő tudja | A MANTIS ma | Feladat |
|---|---|---|
| Kb. 100 biztonsági lekérdezés JS/TS-hez, 48 Pythonhoz, 110 Java/Kotlinhoz, 55 C#-hoz, 34 Góhoz | Lényegesen kevesebb; nincs összevetett lista arról, mi hiányzik | E1, E4 |
| Típusokkal dolgozik, az öröklést és az interfészeket is feloldja | JS/TS-ben részben; C#, PHP, Java, Go esetén egyáltalán nem | E9 |
| Teljes hívási gráf fájlok között minden nyelven | Csak JS, TS és Python | E5, E8 |
| A keretrendszerek leírása adatfájl (models as data), kód nélkül bővíthető | A források és veszélyes hívások az elemzők kódjába vannak írva | E2 |
| Kotlin, Ruby, Rust, Swift, C/C++ | Nincs | E6 |
| SARIF-kimenet, a találat a GitHub PR-jében jelenik meg | HTML, MD és saját JSON | T3, T4 |
| A Copilot Autofix javítást ír a találathoz | Általános minta a szabályhoz | T8 |

## Akkor értük utol

A JS/TS- és Python-lekérdezések minden sorához van MANTIS-szabály, vagy leírt indok, miért nem kell. A mérésen a CodeQL alapkészletétől legfeljebb 10 ponttal marad el.

Forrás (2026-12-23): [nyelvek](https://codeql.github.com/docs/codeql-overview/supported-languages-and-frameworks/) · [JS/TS-lekérdezések](https://docs.github.com/en/code-security/reference/code-scanning/codeql/codeql-queries/javascript-typescript-built-in-queries) · [a program feltételei](https://github.com/github/codeql-cli-binaries/blob/main/LICENSE.md)

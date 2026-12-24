# Technológiai döntés

**C# 5 + WPF, .NET Framework 4.8, a Windowsban lévő `csc.exe` fordítóval.**

| Szempont | Miért ez |
|---|---|
| LUMEN-folytonosság | A Hub és a Terminál C#/WPF: valódi kódként jött át, nem kellett újraírni |
| Telepítés | Nincs külső csomag, futtatókörnyezet vagy build-eszköz; a program kb. 1 MB |
| Izoláció | A Job Object, a tokenek és a ConPTY közvetlenül elérhetők |
| Támadási felület | Egy biztonsági eszköz ne hozzon be több száz idegen csomagot |

## Elvetett lehetőségek

| Lehetőség | Miért nem |
|---|---|
| Electron / Tauri + web | A LUMEN-modulokat újra kellene írni |
| Python-motor | Külön futtatókörnyezet, nehezebb folyamat-izoláció |
| .NET 8+ | Jobb nyelv, de SDK kell a fordításhoz. Későbbi váltás lehetséges: a motor nem használ keretrendszer-függő trükköt a Win32-hívásokon túl |

**Ára:** C# 5-ös nyelvtan (nincs `?.`, `$""`), és csak Windowson fut.

## Külső eszközök

Mind elhagyható; hiányukat a jelentés kiírja.

- **Python, Node.js:** szintaxis-ellenőrzés (elemzés, nem futtatás).
- **npm, PyPI, NuGet, OSV.dev:** elavult és sebezhető csomagok. Csak a csomag neve és változata megy ki. Egyedi npm-regiszternél az npm-frissítések lekérdezése kimarad.
- **AuriGPT (alapból kikapcsolva):** második vélemény a biztonsági találatokról. Az egyetlen hely, ahol kódrészlet hagyja el a gépet, csak külön kérésre és kitakart titkokkal. Részletek: [Auri véleménye](../02-modulok/README.md#auri-véleménye).

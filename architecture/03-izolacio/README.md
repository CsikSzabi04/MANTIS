# Izoláció

**Alapelv:** a vizsgálat csak olvas. Idegen kód csak külön jóváhagyás után fut, és akkor is eldobható másolatban.

## Rétegek (Docker nélkül, rendszergazdai jog nélkül)

| Réteg | Mit ad |
|---|---|
| Munkamásolat | `%LOCALAPPDATA%\Lumen\Mantis\work\<id>`; futás után törlődik. A junctionöknek csak a linkje törlődik, a céljuk nem |
| Alacsony integritású, jogfosztott token | A Windows megtagadja az írást a munkamásolaton kívül |
| Job Object | 3 GB memória, 96 folyamat; vágólap és rendszerbeállítás tiltva; a MANTIS leállásával minden gyerekfolyamat leáll |
| Tiszta környezet | A géped tokenjei és kulcsai nem öröklődnek; a `USERPROFILE` cserélve |
| Felfüggesztett indítás | A program a korlátok beállítása előtt egyetlen utasítást sem hajt végre |

## Mitől véd

| Veszély | Védve? | Ellenőrizve |
|---|---|---|
| A projekt vagy a saját fájljaid átírása | igen | `izolacio` teszt: `EPERM` |
| Elszabadult memória, folyamatok | igen | beállítva, külön teszt nincs |
| Környezeti változóban lévő titkok | igen | `izolacio` teszt |
| **Fájlok olvasása** a gépen | **nem** | – |
| **Hálózat**, adatok kiküldése | **nem**, csak naplózza a kapcsolatokat | – |
| Kernelhiba kihasználása | nem | – |

**Következmény:** a saját vagy ismert projektjeidhez jó. Ismeretlen vagy gyanús kódot így ne indíts; ahhoz virtuális gép kell.

A `.env` alapból átkerül a másolatba, különben sok projekt el sem indul. Az **Élő futás** fülön kikapcsolható.

## Következő szint

Docker- vagy Windows Sandbox-futtató, ha elérhető: ott az olvasás és a hálózat is zárható. Mindkettőhöz külön telepítés vagy bekapcsolás kell.

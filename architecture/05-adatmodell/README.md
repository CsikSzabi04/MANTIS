# Adatmodell

Forrás: `src/core/Model.cs`. Mentés: `dist/data/reports/<projekt>-<azonosító>/<időpont>/report.{html,md,json}` és `osszegzes.md`.

## Súlyosság

| Szint | Jelentése | Példa |
|---|---|---|
| Kritikus | Azonnal kihasználható, vagy kiszivárgott titok | SQL-befecskendezés, `.env` a gitben |
| Magas | Hibás működés vagy komoly kockázat | összeomlás, szintaktikai hiba, sebezhető csomag |
| Közepes | Javítandó, de feltételhez kötött | CORS `*`, visszavont csomag |
| Alacsony | Rendezendő | üres catch, maradék fájl |
| Infó | Tudnivaló | kisebb frissítés, TODO |

Tesztfájlban a biztonsági minta legfeljebb Alacsony, a többi találat egy szinttel enyhébb. A csak fejlesztéshez használt sebezhető csomag szintén egy szinttel enyhébb. **Bizonyosság:** biztos, valószínű, gyanú.

## Pontszám

Pont = 100 · e^(−súly / 60), így sok hiba esetén sem ragad le nullán. Súly találatonként: kritikus 25, magas 10, közepes 3, alacsony 0,5. A „valószínű” 0,6-szorosan, a „gyanú” és a fejlesztői csomag negyedannyit számít; szabályonként legfeljebb 3 találat. Tájékoztató érték, nem minősítés.

## report.json (`schema: 1`)

`root`, `score`, `counts`, `project`, `modules[]`, `findings[]` (benne `trace[]`: az érték útja lépésenként, `attack`: támadási példa, `ai`: Auri véleménye, ha megkérdezték: `verdict` = `real`, `false` vagy `unsure`), `connections[]`, `review[]` (amit embernek kell átnéznie), `dependencies[]`, `run`. A `findings[].id` nem függ a sorszámtól, így két vizsgálat összevethető.

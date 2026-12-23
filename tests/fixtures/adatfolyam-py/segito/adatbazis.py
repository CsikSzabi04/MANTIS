import sqlite3
conn = sqlite3.connect('x.db')
KULCS = 'nagyon-titkos-kulcs'
def keres(tabla, ertek):
    sql = "SELECT * FROM termek WHERE nev = '%s'" % ertek
    return conn.execute(sql).fetchall()  # RES: py.sql-injection
def biztos(ertek): return conn.execute("SELECT * FROM termek WHERE nev = ?", (ertek,)).fetchall()
def rendez(oszlop):
    if oszlop not in ('ar', 'nev'):
        raise ValueError(oszlop)
    return conn.execute(f"SELECT * FROM termek ORDER BY {oszlop}").fetchall()
class Tarolo:
    def __init__(self, tabla): self.tabla = tabla
    def torol_nev(self, nev):
        q = "DELETE FROM termek WHERE nev = '" + nev + "'"
        conn.execute(q)  # RES: py.sql-injection

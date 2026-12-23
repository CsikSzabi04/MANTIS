"""Leírás: eval(x) itt csak szöveg."""
import pickle, sqlite3


def keres(db, nev):
    return db.execute(f"SELECT * FROM t WHERE n = '{nev}'")


def betolt(b):
    return pickle.loads(b)


if __name__ == "__main__":
    print("indul")
    adat = {}
    print(adat["nincs"])

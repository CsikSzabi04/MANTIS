class Store:
    _COLS = "id, text, kind"

    def _q(self, sql, args=()):
        return self._db.execute(sql, args).fetchall()

    def facts(self, user_id):
        return self._q(f"SELECT {self._COLS} FROM facts WHERE user_id=?", (user_id,))

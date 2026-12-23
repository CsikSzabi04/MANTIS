from flask import Flask, request
from models import User, Account, session
app = Flask(__name__)

@app.post("/users")
def users():
    u = User(**request.json)  # RES: logic.mass-assign
    ok = User(name=request.json["name"])
    return str(u) + str(ok)

@app.post("/buy")
def buy():
    acc = session.get(Account, 1)
    acc.balance -= 10  # RES: logic.race
    session.commit()
    return "ok"

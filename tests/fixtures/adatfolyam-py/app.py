import os, pickle, subprocess, re, html
from pathlib import Path
import jwt, requests, yaml
from flask import Flask, request, redirect, send_file, render_template_string, jsonify, abort
from segito import adatbazis
from segito.adatbazis import Tarolo, KULCS
app = Flask(__name__)
app.secret_key = 'beegetett-kulcs'  # RES: crypto.static-key
GYOKER = os.path.realpath('feltoltes')

@app.route('/termek')
def termek():
    nev = request.args.get('nev')
    return jsonify(adatbazis.keres('termek', nev), adatbazis.biztos(nev), adatbazis.rendez(request.args['o']))

@app.route('/torol/<nev>', methods=['POST'])
def torol(nev):
    Tarolo('termek').torol_nev(nev)
    return 'ok'

@app.route('/ping')
def ping():
    cim = request.args['cim']
    subprocess.run(f'ping {cim}', shell=True)  # RES: py.shell
    subprocess.run(['ping', cim])
    if not re.fullmatch(r'[0-9.]+', cim): abort(400)
    subprocess.run(f'ping {cim}', shell=True)
    return 'ok'

@app.route('/fajl')
def fajl():
    f = request.args['f']
    return send_file(os.path.join(GYOKER, f))  # RES: py.path-traversal

@app.route('/fajl2')
def fajl2():
    ut = os.path.realpath(os.path.join(GYOKER, request.args['f']))
    if not ut.startswith(GYOKER + os.sep): abort(404)
    return send_file(ut)

@app.route('/lap/<int:szam>')
def lap(szam): return Path(f'lapok/{szam}.html').read_text()

@app.route('/udv')
def udv():
    nev = request.args.get('nev', '')
    if request.args.get('m'): return render_template_string('<h1>' + nev + '</h1>')  # RES: py.ssti
    if request.args.get('b'): return f'<h1>{html.escape(nev)}</h1>'
    return f'<h1>{nev}</h1>'  # RES: py.xss

@app.route('/be', methods=['POST'])
def be():
    adat = pickle.loads(request.data)  # RES: py.unsafe-load
    beall = yaml.safe_load(request.data)
    print('jelszó:', request.form['password'])  # RES: leak.log
    token = jwt.encode({'id': 1}, KULCS)  # RES: py.jwt-weak
    return jsonify(ok=bool(adat and beall), t=token)

@app.route('/tovabb')
def tovabb(): return redirect(request.args['cel'])  # RES: py.open-redirect

@app.route('/proxy')
def proxy():
    requests.get('https://api.pelda.hu/' + request.args['id'])
    return requests.get(request.args['url']).text  # RES: py.ssrf

@app.route('/szamol')
def szamol():
    try: return str(eval(request.args['k']))  # RES: py.eval
    except Exception as e: return jsonify(hiba=str(e)), 500  # RES: leak.response

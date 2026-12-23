# Python adatfolyam-követő: a veszélyes hívástól visszafelé megkeresi, honnan jön az érték, függvényeken és fájlokon át.
# Csak elemez (ast), a projekt kódjából semmi nem fut le. Bemenet (stdin): {files:[{rel,text}]}.
import sys, json, ast, re, time, warnings
warnings.simplefilter('ignore'); sys.setrecursionlimit(6000); T0 = time.time()
inp = json.loads(sys.stdin.buffer.read().decode('utf-8-sig')); MAXS = inp.get('maxMs', 90000) / 1000
FN = (ast.FunctionDef, ast.AsyncFunctionDef, ast.Lambda); mods, lines, analyzed = {}, {}, []
SENS = re.compile(r'^(password|passwd|pwd|jelszo|secret|client_secret|private_key|api_?key|access_token|refresh_token|auth_token|credit_card|card_number|cvv|ssn|pin_code)$', re.I); SENSENV = re.compile(r'(SECRET|PASSWORD|PASSWD|PRIVATE|TOKEN|API_?KEY|DATABASE_URL|_DSN$|CREDENTIAL)', re.I)

class Mod:
    def __init__(s, rel, tree): s.rel, s.tree, s.fns, s.classes, s.imports, s.assigns = rel, tree, {}, {}, {}, {}
TPL = [(f['rel'], f['text'].replace('\r\n', '\n')) for f in inp['files'] if not f['rel'].endswith('.py')]
for f in inp['files']:
    if not f['rel'].endswith('.py'): continue
    try: tree = ast.parse(f['text'].lstrip('\ufeff'))
    except Exception: continue
    m = Mod(f['rel'], tree); mods[f['rel']] = m; lines[f['rel']] = f['text'].split('\n'); analyzed.append(f['rel'])
modname = {}
for rel in mods: q = rel[:-3].replace('/', '.'); q = q[:-9] if q.endswith('.__init__') else q; modname[q] = mods[rel]
def findmod(name, cur, level=0):
    if level: base = cur.rel.split('/')[:-level]; name = '.'.join(base + ([name] if name else []))
    if name in modname: return modname[name]
    c = [m for q, m in modname.items() if q.endswith('.' + name)]; return c[0] if len(c) == 1 else None
methods, calls_by, returns = {}, {}, {}
def prep(m):
    def walk(n, fn, cls):
        for c in ast.iter_child_nodes(n):
            c.parent, c.fn, c.mod, c.cls = n, fn, m, cls; k = fn or m
            if isinstance(c, (ast.FunctionDef, ast.AsyncFunctionDef)):
                c.assigns = {}; (m.classes.setdefault(cls.name, {}) if cls and not fn else m.fns).__setitem__(c.name, c)
                if cls: methods.setdefault(c.name, []).append(c)
                for d in c.decorator_list + c.args.defaults + [x for x in c.args.kw_defaults if x]: d.parent, d.fn, d.mod, d.cls = c, fn, m, cls; walk(d, fn, cls)
                for a in ast.walk(c.args): a.parent, a.fn, a.mod, a.cls = c, c, m, cls
                for b in c.body: b.parent, b.fn, b.mod, b.cls = c, c, m, cls; one(b, c, cls); walk(b, c, cls)
                continue
            if isinstance(c, ast.Lambda): c.assigns = {}; walk(c, c, cls); one(c, fn, cls); continue
            if isinstance(c, ast.ClassDef): walk(c, None, c); continue
            one(c, fn, cls); walk(c, fn, cls)
    def add(k, name, node, val, kind, path=None): k.assigns.setdefault(name, []).append((node, val, kind, path))
    def tgt(k, t, node, val, kind):
        if isinstance(t, ast.Name):
            add(k, t.id, node, val, kind)
            if k is m and getattr(node, 'cls', None): m.assigns.setdefault(node.cls.name + '.' + t.id, []).append((node, val, 'attr', None))
        elif isinstance(t, (ast.Tuple, ast.List)):
            for i, e in enumerate(t.elts): (tgt(k, e, node, val.elts[i], kind) if isinstance(val, (ast.Tuple, ast.List)) and len(val.elts) == len(t.elts) else tgt(k, e, node, val, kind + ':el'))
        elif isinstance(t, ast.Attribute) and isinstance(t.value, ast.Name) and t.value.id == 'self' and getattr(node, 'cls', None): m.assigns.setdefault(node.cls.name + '.' + t.attr, []).append((node, val, 'attr', None))
        elif isinstance(t, ast.Subscript) and isinstance(t.value, ast.Name): add(k, t.value.id, node, val, 'weak')
        elif isinstance(t, ast.Starred): tgt(k, t.value, node, val, kind + ':el')
    def one(c, fn, cls):
        k = fn or m
        if isinstance(c, ast.Assign): [tgt(k, t, c, c.value, 'set') for t in c.targets]
        elif isinstance(c, ast.AnnAssign) and c.value: tgt(k, c.target, c, c.value, 'set')
        elif isinstance(c, ast.AugAssign): tgt(k, c.target, c, c.value, 'weak')
        elif isinstance(c, ast.NamedExpr): tgt(k, c.target, c, c.value, 'set')
        elif isinstance(c, (ast.For, ast.AsyncFor, ast.comprehension)): tgt(k, c.target, c, c.iter, 'for')
        elif isinstance(c, (ast.With, ast.AsyncWith)): [tgt(k, i.optional_vars, c, i.context_expr, 'set') for i in c.items if i.optional_vars]
        elif isinstance(c, ast.ExceptHandler) and c.name: add(k, c.name, c, None, 'err')
        elif isinstance(c, ast.Import):
            for a in c.names: m.imports[a.asname or a.name.split('.')[0]] = (a.name if a.asname else a.name.split('.')[0], None, 0)
        elif isinstance(c, ast.ImportFrom):
            for a in c.names: m.imports[a.asname or a.name] = (c.module or '', a.name, c.level)
        elif isinstance(c, ast.Return) and c.value is not None and fn is not None: returns.setdefault(id(fn), []).append(c.value)
        elif isinstance(c, ast.Call):
            n = c.func.attr if isinstance(c.func, ast.Attribute) else c.func.id if isinstance(c.func, ast.Name) else ''; calls_by.setdefault(n, []).append(c)
            if isinstance(c.func, ast.Attribute) and c.func.attr in ('append', 'extend', 'add', 'insert') and isinstance(c.func.value, ast.Name) and c.args: add(k, c.func.value.id, c, c.args[-1], 'weak')
    m.tree.fn = None; walk(m.tree, None, None)
for m in mods.values(): prep(m)

def src(n, k=140):
    try: s = ' '.join(ast.unparse(n).split())
    except Exception: s = ''
    return s if len(s) <= k else s[:k - 1] + '…'
def dotted(n):
    p = []
    while isinstance(n, (ast.Attribute, ast.Call, ast.Subscript)):
        if isinstance(n, ast.Attribute): p.append(n.attr); n = n.value
        elif isinstance(n, ast.Call): p.append('()'); n = n.func
        else: p.append('[]'); n = n.value
    return '.'.join(([n.id] if isinstance(n, ast.Name) else ['?']) + p[::-1]).replace('.()', '()').replace('.[]', '[]')
def full(n):
    """a név az importokat feloldva: sp.run → subprocess.run"""
    d = dotted(n); h, _, r = d.partition('.'); i = n.mod.imports.get(h.split('(')[0].split('[')[0])
    if not i or h != h.split('(')[0].split('[')[0]: return d
    return '.'.join(x for x in (i[0], i[1], r) if x)
class T:
    __slots__ = ('kind', 'n', 'note', 'path', 'san', 'syms', 'conf', 'label')
    def __init__(s, kind, n, note='', path=(), san=frozenset(), syms=frozenset(), conf=2, label=None): s.kind, s.n, s.note, s.path, s.san, s.syms, s.conf, s.label = kind, n, note, path, san, syms, conf, label or src(n, 60)
    def w(s, **k): return T(**{**{a: getattr(s, a) for a in T.__slots__}, **k})
class V:
    __slots__ = ('t', 'c', 'u', 'x', 'o')
    def __init__(s, t=(), c=False, u=(), x=None, o=None): s.t, s.c, s.u, s.x, s.o = list(t), c, list(u), x, o
CLEAN = V(c=True); CONST = lambda x: V(c=True, x=str(x)); unk = lambda n, why='': V(u=[(n, why)]); S = lambda k, n, note='', label=None: V([T(k, n, note, label=label)], x='\1')
def uniq(ts):
    o, s = [], set()
    for t in ts:
        k = (t.kind, t.n.mod.rel, t.n.lineno, t.n.col_offset)
        if k not in s: s.add(k); o.append(t)
    return o[:6]
def union(l):
    l = [a for a in l if a is not None]
    if not l: return CLEAN
    if len(l) == 1: return l[0]
    xs = list(dict.fromkeys((a.x if a.x is not None else '' if a.c else '\1') for a in l)); return V(uniq(t for a in l for t in a.t), all(a.c for a in l), [u for a in l for u in a.u][:4], '\2'.join(xs)[:4000], next((a.o for a in l if a.o), None))
def concat(l): return V(uniq(t for a in l for t in a.t), all(a.c for a in l), [u for a in l for u in a.u][:4], ''.join((a.x.split('\2')[0] if a.x is not None else '\1') for a in l)[:4000])
def via(v, n, m, sym=None): return V([t.w(path=t.path + ((n, m),) if len(t.path) < 16 else t.path, syms=t.syms | {sym} if sym else t.syms) for t in v.t], v.c, v.u, v.x, v.o) if v.t else v
def san(v, *k): return V([t.w(san=t.san | set(k)) for t in v.t], v.c, v.u, v.x if v.c else None)
def weak(v): return V([t.w(conf=1) for t in v.t], False, v.u)
def inside(n, a):
    while n is not None and n is not a: n = getattr(n, 'parent', None)
    return n is not None
WEB = ('flask', 'django', 'fastapi', 'starlette', 'aiohttp', 'bottle', 'sanic', 'tornado', 'quart', 'falcon', 'rest_framework')
def isweb(m): return any(i[0].split('.')[0] in WEB for i in m.imports.values())
REQ = {'args', 'form', 'values', 'json', 'data', 'headers', 'cookies', 'files', 'query_string', 'path', 'url', 'full_path', 'GET', 'POST', 'body', 'META', 'COOKIES', 'FILES', 'query_params', 'path_params', 'view_args', 'get_json', 'form_data', 'stream', 'params', 'query', 'match_info', 'rel_url', 'get_data', 'text', 'post', 'getlist', 'GET_', 'arguments'}
SAFEANN = re.compile(r'\b(int|float|bool|UUID|date|datetime|Decimal|Literal|\w*Enum)\b'); ROUTE = {'route', 'get', 'post', 'put', 'patch', 'delete', 'websocket', 'api_route'}
class Cx:
    n = 0
    def __init__(s, fn, call, up, off): Cx.n += 1; s.id, s.fn, s.call, s.up, s.off = Cx.n, fn, call, up, off
state = {'b': 0}; active, memo = {}, {}
def ev(n, cx=None, d=0):
    if n is None: return CLEAN
    state['b'] += 1
    if state['b'] > 20000 or d > 60: return unk(n, 'túl összetett')
    k = (id(n), cx.id if cx else 0)
    if k in memo: return memo[k]
    if k in active: active[k] = 2; return V(c=True, x='')
    active[k] = 1
    try: r = ev0(n, cx, d + 1)
    finally: hit = active.pop(k) == 2
    if not hit and 2 not in active.values(): memo[k] = r
    return r
def route(fn):
    for dc in getattr(fn, 'decorator_list', []):
        c = dc.func if isinstance(dc, ast.Call) else dc
        if isinstance(c, ast.Attribute) and c.attr in ROUTE: return (dc.args[0].value if isinstance(dc, ast.Call) and dc.args and isinstance(dc.args[0], ast.Constant) else '') or '/', dc
        if isinstance(c, ast.Name) and c.id == 'api_view': return '/', dc
def param(fn, name, n, cx, d):
    a = fn.args; ps = list(a.posonlyargs) + list(a.args); names = [p.arg for p in ps]; allp = {p.arg: p for p in ps + a.kwonlyargs}; p = allp.get(name); i = names.index(name) if name in names else -1; dfs = dict(zip(names[len(names) - len(a.defaults):], a.defaults)); dfs.update({q.arg: v for q, v in zip(a.kwonlyargs, a.kw_defaults) if v}); df = dfs.get(name)
    c = cx
    while c:
        if c.fn is fn:
            for k in c.call.keywords:
                if k.arg == name: return via(ev(k.value, c.up, d), k.value, 'átadva: %s(%s)' % (getattr(fn, 'name', 'lambda'), name), name)
            j = i - c.off
            if 0 <= j < len(c.call.args) and not any(isinstance(q, ast.Starred) for q in c.call.args): return via(ev(c.call.args[j], c.up, d), c.call.args[j], 'átadva: %s(%s)' % (getattr(fn, 'name', 'lambda'), name), name)
            return ev(df, None, d) if df is not None else CLEAN if not c.call.args and not c.call.keywords else union([ev(q, c.up, d) for q in c.call.args if isinstance(q, ast.Starred)] or [CLEAN])
        c = c.up
    ann = src(p.annotation) if p is not None and p.annotation else ''
    if name == 'self' or name == 'cls': return V(o='self')
    r = route(fn) if not isinstance(fn, ast.Lambda) else None
    if re.search(r'Request\b|WSGIRequest', ann) or name == 'request' and isweb(fn.mod): return V(o='req')
    if r:
        if df is not None and re.match(r'(\w+\.)?(Depends|Security|BackgroundTasks)\(', src(df)): return unk(n)
        if ann and SAFEANN.search(ann) or re.search(r'<(int|float|uuid):%s>' % re.escape(name), str(r[0])): return CLEAN
        if re.search(r'Session|Response|BackgroundTasks|WebSocket', ann): return unk(n)
        return S('http', p, 'route', name)
    if getattr(fn, 'name', '') in ('lambda_handler', 'handler') and i == 0: return S('http', p, '', name)
    if fn.cls and i > 0 and fn.name in ('get', 'post', 'put', 'patch', 'delete') and isweb(fn.mod): return S('http', p, '', name) if not (ann and SAFEANN.search(ann)) else CLEAN
    if i > 0 and names[0] == 'request' and 'django' in ' '.join(q[0] for q in fn.mod.imports.values()) and not (ann and SAFEANN.search(ann)): return V([T('http', p, 'route', conf=1, label=name)], x='\1')
    l = [] 
    for q in calls_by.get(getattr(fn, 'name', '?'), []):
        if inside(q, fn): continue
        t, off = target(q, d)
        if t is not fn: continue
        kv = next((k.value for k in q.keywords if k.arg == name), None); j = i - off; e = kv if kv is not None else q.args[j] if 0 <= j < len(q.args) else None
        l.append(via(ev(e, None, d), e, 'átadva: %s(%s)' % (fn.name, name), name) if e is not None else ev(df, None, d) if df is not None else CLEAN)
        if len(l) > 12: break
    return union(l) if l else unk(n, 'a(z) „%s” paraméter; a hívója nem látszik' % name)
def target(c, d=0):
    f, m = c.func, c.mod
    if isinstance(f, ast.Name):
        if f.id in m.fns: return m.fns[f.id], 0
        if f.id in m.classes: return m.classes[f.id].get('__init__'), 1
        i = m.imports.get(f.id)
        if i and i[1]: q = findmod(i[0], m, i[2]); return (q.fns.get(i[1]), 0) if q and i[1] in q.fns else (q.classes[i[1]].get('__init__'), 1) if q and i[1] in q.classes else (None, 0)
    elif isinstance(f, ast.Attribute):
        if isinstance(f.value, ast.Name):
            if f.value.id in ('self', 'cls') and c.cls: t = m.classes.get(c.cls.name, {}).get(f.attr); return t, 0 if t is not None and any(isinstance(q, ast.Name) and q.id == 'staticmethod' for q in t.decorator_list) else 1
            i = m.imports.get(f.value.id)
            if i: q = findmod(i[0] + ('.' + i[1] if i[1] else ''), m, i[2]) or (findmod(i[1], m, i[2]) if i[1] and i[2] else None); return (q.fns.get(f.attr), 0) if q else (None, 0)
        l = methods.get(f.attr, [])
        if len(l) == 1 and f.attr not in ('get', 'execute', 'query', 'run', 'open', 'read', 'write', 'save', 'post', 'format', 'join', 'find', 'filter', 'all'): return l[0], 0 if any(isinstance(q, ast.Name) and q.id == 'staticmethod' for q in l[0].decorator_list) else 1
    return None, 0
def dominates(a, use):
    p = a.parent
    while p is not None and not isinstance(p, FN + (ast.Module, ast.If, ast.For, ast.While, ast.Try, ast.ExceptHandler, ast.With)): p = p.parent
    while isinstance(p, ast.With): p = p.parent
    return inside(use, p)
def name(n, cx, d):
    N = n.id; f = getattr(n, 'fn', None); m = n.mod
    if N in ('True', 'False', 'None'): return CLEAN
    fs = f
    while fs is not None:
        has = N in fs.assigns; a = fs.args; isp = any(p.arg == N for p in list(a.posonlyargs) + list(a.args) + list(a.kwonlyargs) + ([a.vararg] if a.vararg else []) + ([a.kwarg] if a.kwarg else []))
        if has or isp:
            use = n; loop = None; p = n.parent
            while p is not None and p is not fs: loop = p if isinstance(p, (ast.For, ast.While, ast.AsyncFor)) else loop; p = getattr(p, 'parent', None)
            c = cx
            while c and c.fn is not fs: c = c.up
            out, stop = [], False
            for (an, val, kind, _) in sorted(fs.assigns.get(N, []), key=lambda q: (-getattr(q[0], 'lineno', getattr(q[1], 'lineno', 0)), 0)):
                al = getattr(an, 'lineno', getattr(val, 'lineno', 0)); comp = isinstance(an, ast.comprehension)
                if not comp and (al > n.lineno or al == n.lineno and inside(use, an) and kind not in ('for', 'for:el', 'err')):
                    if loop and inside(an, loop) and not inside(use, an): out.append(one(an, val, kind, N, c, d))
                    continue
                out.append(one(an, val, kind, N, c, d))
                if not comp and kind.split(':')[0] in ('set', 'for') and dominates(an, use): stop = True; break
            if isp and not stop: out.append(param(fs, N, n, cx, d))
            v = union(out) if out else unk(n)
            if len(out) > 1 and v.x and any(k[2] == 'weak' for k in fs.assigns.get(N, [])): v.x = v.x.replace('\2', '')
            if SENS.match(N) and not v.c: v = V(uniq(v.t + [T('secret', n, N)]), v.c, v.u, v.x, v.o)
            return v
        fs = getattr(fs, 'fn', None)
    if N in m.assigns: return union([one(a, v, k, N, None, d) for a, v, k, _ in m.assigns[N][:6]])
    i = m.imports.get(N)
    if i:
        if i[1] == 'request': return V(o='req')
        q = findmod(i[0], m, i[2]) if i[1] else None
        if q and i[1] in q.assigns: return union([one(a, v, k, i[1], None, d) for a, v, k, _ in q.assigns[i[1]][:6]])
        return unk(n, 'külső csomag')
    return CLEAN if N in m.fns or N in m.classes else unk(n)
def one(an, val, kind, N, c, d):
    if kind == 'err': return V(o='err')
    v = ev(val, c, d); at = an if hasattr(an, 'lineno') else val
    if kind.startswith('for'): v = V(v.t, v.c, v.u, None if not v.t else '\1', v.o if v.o in ('row',) else None)
    elif kind.endswith(':el'): v = V(v.t, v.c, v.u, None)
    return via(v, at, ('bejárás: ' if kind.startswith('for') else 'hozzáfűzve: ' if kind == 'weak' else 'változóba kerül: ') + N, N)
def ev0(n, cx, d):
    if isinstance(n, ast.Constant): return CONST(n.value if isinstance(n.value, str) else '' if n.value is None else n.value)
    if isinstance(n, ast.JoinedStr): return concat([CONST(p.value) if isinstance(p, ast.Constant) else ev(p.value, cx, d) for p in n.values])
    if isinstance(n, ast.Name): return name(n, cx, d)
    if isinstance(n, ast.BinOp):
        a, b = ev(n.left, cx, d), ev(n.right, cx, d)
        if isinstance(n.op, ast.Add): return concat([a, b])
        if isinstance(n.op, ast.Mod) and (a.x is not None or isinstance(n.left, (ast.Constant, ast.Name))) : v = concat([a, b]); v.x = re.sub(r'%\(?\w*\)?[sdr]', '\1', a.x or '\1') if not b.c else a.x; return v
        if isinstance(n.op, ast.Div): return concat([a, CONST('/'), b])
        return V(c=a.c and b.c) if not (a.t or b.t) else CLEAN
    if isinstance(n, (ast.Compare, ast.UnaryOp)): return CLEAN
    if isinstance(n, ast.BoolOp): return union([ev(v, cx, d) for v in n.values])
    if isinstance(n, ast.IfExp): return union([ev(n.body, cx, d), ev(n.orelse, cx, d)])
    if isinstance(n, (ast.Await, ast.Starred, ast.NamedExpr, ast.FormattedValue)): return ev(n.value, cx, d)
    if isinstance(n, (ast.List, ast.Tuple, ast.Set)): v = union([ev(e, cx, d) for e in n.elts]); return V(v.t, v.c, v.u, None, 'seq')
    if isinstance(n, ast.Dict): v = union([ev(e, cx, d) for e in n.values]); return V(v.t, v.c, v.u, None, n)
    if isinstance(n, (ast.ListComp, ast.SetComp, ast.GeneratorExp)): v = ev(n.elt, cx, d); return V(v.t, v.c, v.u, None, 'seq')
    if isinstance(n, ast.DictComp): v = ev(n.value, cx, d); return V(v.t, v.c, v.u, None)
    if isinstance(n, ast.Subscript):
        b = ev(n.value, cx, d); k = n.slice.value if isinstance(n.slice, ast.Constant) else None
        if full(n.value) == 'os.environ': return S('secret', n, str(k)) if k and SENSENV.search(str(k)) else unk(n, 'környezeti változó')
        if full(n.value) == 'sys.argv': return S('cli', n)
        if isinstance(b.o, ast.Dict):
            if k is not None:
                for q, v in zip(b.o.keys, b.o.values):
                    if isinstance(q, ast.Constant) and q.value == k: return ev(v, cx, d)
            return union([ev(v, None, d) for v in b.o.values])
        if b.t and k is not None: b = V([t.w(label=src(n, 60)) if not t.path else t for t in b.t], False, b.u, '\1', b.o)
        if isinstance(k, str) and SENS.match(k): b = V(uniq(b.t + [T('secret', n, k)]), False, b.u, '\1')
        return V(b.t, b.c, b.u, b.x if b.c else '\1' if b.t else None, b.o if b.o == 'row' else None)
    if isinstance(n, ast.Attribute):
        fu = full(n)
        if fu == 'sys.argv': return S('cli', n)
        if re.match(r'(flask|quart|bottle|sanic)\.request\.', fu) or fu.startswith('self.request.') or fu == 'self.kwargs' and isweb(n.mod): return S('http', n) if n.attr in REQ or fu == 'self.kwargs' else CLEAN
        b = ev(n.value, cx, d)
        if b.o == 'req': return S('http', n) if n.attr in REQ else CLEAN
        if b.o == 'err': return S('err', n, 'message')
        if b.o == 'self' and n.cls and n.cls.name + '.' + n.attr in n.mod.assigns: return union([one(a, v, 'set', 'self.' + n.attr, None, d) for a, v, k, _ in n.mod.assigns[n.cls.name + '.' + n.attr][:6]])
        if isinstance(n.value, ast.Name) and n.value.id in n.mod.imports:
            i = n.mod.imports[n.value.id]; q = findmod(i[0] + ('.' + i[1] if i[1] else ''), n.mod, i[2])
            if q and n.attr in q.assigns: return union([one(a, v, k, n.attr, None, d) for a, v, k, _ in q.assigns[n.attr][:6]])
        if b.o == 'resp' and n.attr in ('text', 'content'): return S('remote', n)
        v = V([t.w(label=src(n, 60)) if not t.path else t for t in b.t], False, b.u or [(n, '')], '\1' if b.t else None)
        if SENS.match(n.attr): v = V(uniq(v.t + [T('secret', n, n.attr)]), False, v.u, '\1')
        return v
    if isinstance(n, ast.Call): return call(n, cx, d)
    if isinstance(n, ast.Lambda): return CLEAN
    return unk(n)
NUM = {'int', 'float', 'bool', 'len', 'abs', 'round', 'ord', 'hash', 'id', 'isinstance', 'issubclass', 'any', 'all', 'range', 'hasattr', 'sum', 'min', 'max', 'uuid.UUID', 'decimal.Decimal', 'datetime.date', 'datetime.datetime.strptime', 'datetime.strptime', 'datetime.date.fromisoformat', 'secrets.token_hex', 'secrets.token_urlsafe', 'uuid.uuid4', 'werkzeug.security.generate_password_hash', 'werkzeug.security.check_password_hash', 'bcrypt.hashpw', 'bcrypt.checkpw', 'time.time', 'callable'}
STRM = {'strip', 'lstrip', 'rstrip', 'lower', 'upper', 'title', 'capitalize', 'split', 'rsplit', 'splitlines', 'decode', 'encode', 'replace', 'get', 'getlist', 'pop', 'items', 'values', 'keys', 'copy', 'to_dict', 'dict', 'model_dump', 'partition', 'removeprefix', 'removesuffix', 'zfill', 'ljust', 'rjust', 'center', 'expandtabs', 'casefold', 'swapcase', 'read', 'readline', 'getvalue', 'first', 'json', 'text', 'body', 'form', 'get_json', 'get_data', 'receive_text', 'receive_json', 'resolve', 'joinpath', 'as_posix', 'setdefault'}
def call(n, cx, d):
    f = full(n.func); at = n.func.attr if isinstance(n.func, ast.Attribute) else f; A = n.args; ev1 = lambda: ev(A[0], cx, d) if A else CLEAN; last = f.split('.')[-1]
    t, off = target(n, d)
    if t is not None and t.name != '__init__':
        c = cx; k = 0
        while c:
            if c.fn is t: return CLEAN
            c = c.up; k += 1
        if k < 6: c2 = Cx(t, n, cx, off); return union([via(ev(r, c2, d), r, 'visszaadja: %s()' % t.name) for r in returns.get(id(t), [])[:10]] or [CLEAN])
    if f in NUM or last in ('isdigit', 'isalnum', 'isnumeric', 'startswith', 'endswith', 'find', 'index', 'count', 'exists', 'is_file', 'is_dir', 'hexdigest', 'digest', 'strftime', 'isoformat') : return CLEAN
    if last in ('escape', 'escape_html', 'clean', 'conditional_escape', 'xhtml_escape', 'strip_tags') and not f.startswith('re.'): return san(ev1(), 'xss', 'ssti')
    if f == 're.escape': return san(ev1(), 'regex')
    if f in ('shlex.quote', 'pipes.quote'): return san(ev1(), 'cmd')
    if last in ('secure_filename', 'basename') : return san(ev1(), 'path')
    if last in ('quote', 'quote_plus', 'urlencode') and 'urllib' in f: return san(ev1(), 'redirect', 'ssrf', 'xss', 'path')
    if f in ('psycopg2.sql.Identifier', 'psycopg2.sql.Literal', 'psycopg.sql.Identifier', 'sql.Identifier', 'sql.Literal'): return CLEAN
    if f == 're.sub' and len(A) >= 3:
        v = ev(A[2], cx, d); p = A[0].value if isinstance(A[0], ast.Constant) and isinstance(A[0].value, str) else ''; m = re.match(r'^\[\^((?:\\.|[^\]\\])*)\]\+?$', p)
        if m: keep = m.group(1).replace('\\w', 'a').replace('\\d', '0').replace('\\s', ' '); k = [q for q, bad in (('sql', '[\'"\\\\;]'), ('eval', '[\'"\\\\;(]'), ('xss', '[<>"\']'), ('cmd', '[&|;`$<>\n"\' ]'), ('path', r'[\\/]')) if not re.search(bad, keep)]; return san(v, *k, 'regex')
        return V(v.t, v.c, v.u, None)
    if f == 'input': return S('cli', n)
    if f in ('os.getenv', 'os.environ.get'): k = A[0].value if A and isinstance(A[0], ast.Constant) else ''; return S('secret', n, k) if SENSENV.search(str(k)) else unk(n, 'környezeti változó')
    if f == 'traceback.format_exc': return S('err', n, 'stack')
    if re.match(r'(flask|quart|bottle|sanic)\.request\.(get_json|get_data|args|form|values|headers|cookies|files)', f): return S('http', n)
    if f in ('str', 'repr', 'bytes', 'list', 'tuple', 'set', 'dict', 'sorted', 'reversed', 'iter', 'next', 'enumerate', 'zip', 'filter', 'map', 'json.loads', 'json.dumps', 'ast.literal_eval', 'pathlib.Path', 'urllib.parse.unquote', 'copy.copy', 'copy.deepcopy', 'os.path.normpath', 'os.path.abspath', 'os.path.realpath', 'base64.b64decode', 'io.StringIO', 'typing.cast', 'getattr'):
        v = union([ev(a, cx, d) for a in A]); 
        if v.o == 'err': return S('err', n, 'message')
        return V(v.t, v.c, v.u, v.x if len(A) == 1 else None, v.o if f in ('list', 'dict', 'sorted') else None)
    if f == 'os.path.join': return concat([q for a in A for q in (ev(a, cx, d), CONST('/'))][:-1])
    if re.match(r'(requests|httpx)(\.Session\(\))?\.(get|post|put|patch|delete|request)$', f) or f in ('urllib.request.urlopen',): return V(o='resp', u=[(n, 'külső válasz')])
    if isinstance(n.func, ast.Attribute):
        b = ev(n.func.value, cx, d)
        if b.o == 'req': return S('http', n) if at in REQ or at in ('json', 'body', 'form', 'get') else CLEAN
        if b.o == 'resp': return S('remote', n) if at in ('json', 'read', 'text') else CLEAN
        if at == 'format': v = concat([b] + [ev(a, cx, d) for a in A] + [ev(k.value, cx, d) for k in n.keywords]); v.x = re.sub(r'\{[^{}]*\}', '\1', b.x or '\1'); return v
        if at == 'join': v = ev1(); return V(v.t, v.c, v.u, None if not v.t else '\1')
        if at in ('fetchone', 'fetchall', 'fetchmany', 'scalars', 'scalar_one', 'mappings'): return S('stored', n)
        if at in STRM:
            v = b
            if b.t and at in ('get', 'getlist', 'pop') and A and isinstance(A[0], ast.Constant): v = V([t.w(label=src(n, 60)) if not t.path else t for t in b.t], False, b.u, '\1'); v = V(uniq(v.t + [T('secret', n, A[0].value)]), False, v.u, '\1') if isinstance(A[0].value, str) and SENS.match(A[0].value) else v
            if isinstance(b.o, ast.Dict) and at == 'get' and A: return union([ev(q, None, d) for q in b.o.values] + ([ev(A[1], cx, d)] if len(A) > 1 else []))
            return V(v.t, v.c, v.u, v.x if at in ('strip', 'encode', 'decode') or v.t else None, None)
        return unk(n, 'a(z) %s() eredménye' % at)
    v = union([ev(a, cx, d) for a in A] + [ev(k.value, cx, d) for k in n.keywords]) if A or n.keywords else unk(n)
    return V([t.w(conf=1) for t in v.t], False, [(n, 'a(z) %s() belseje nem látszik' % last)]) if v.t and not re.match(r'(get|find|load|fetch|query|create|check|validate|verify|is_|has_)', last) else unk(n, 'a(z) %s() eredménye' % last)

# ---------------------------------------------------------------- őrfeltételek
def ment(n, syms, labels): return any(isinstance(q, ast.Name) and q.id in syms or isinstance(q, (ast.Attribute, ast.Subscript, ast.Call)) and src(q, 60) in labels for q in ast.walk(n))
def proves(c, sy, lb, pos):
    if isinstance(c, ast.UnaryOp) and isinstance(c.op, ast.Not): return proves(c.operand, sy, lb, not pos)
    if isinstance(c, ast.BoolOp):
        r = [proves(v, sy, lb, pos) for v in c.values]; return next((x for x in r if x), None) if isinstance(c.op, ast.And) == pos else r[0] if all(r) else None
    if isinstance(c, ast.Compare) and len(c.ops) == 1:
        o, l, r = c.ops[0], c.left, c.comparators[0]
        if isinstance(o, (ast.In, ast.NotIn)): return 'all' if isinstance(o, ast.In) == pos and ment(l, sy, lb) and not (isinstance(r, ast.Constant) and False) and not ment(r, sy, lb) else None
        if isinstance(o, (ast.Eq, ast.NotEq)): a, b = (l, r) if ment(l, sy, lb) else (r, l); return 'all' if isinstance(o, ast.Eq) == pos and ment(a, sy, lb) and not isinstance(a, ast.Call) and ev(b).c else None
    if isinstance(c, ast.Call) and pos:
        f = full(c.func); last = f.split('.')[-1]
        if last in ('isdigit', 'isalnum', 'isnumeric', 'isdecimal', 'isidentifier') and ment(c.func, sy, lb): return 'all'
        if last in ('fullmatch', 'match') and any(ment(a, sy, lb) for a in c.args): p = c.args[0].value if c.args and isinstance(c.args[0], ast.Constant) else ''; return 'all' if last == 'fullmatch' or str(p).endswith(('$', '\\Z')) else 'check'
        if last in ('startswith', 'is_relative_to') and (ment(c.func, sy, lb) or any(ment(a, sy, lb) for a in c.args)): return 'prefix'
        if re.match(r'(is_?safe|is_?valid|is_?allowed|validate|url_has_allowed_host)', last) and any(ment(a, sy, lb) for a in c.args): return 'check'
def leaves(b): return bool(b) and (isinstance(b[-1], (ast.Return, ast.Raise, ast.Continue, ast.Break)) or isinstance(b[-1], ast.Expr) and isinstance(b[-1].value, ast.Call) and full(b[-1].value.func).split('.')[-1] in ('abort', 'exit'))
def guards(at, sy, lb):
    out, n, p = [], at, getattr(at, 'parent', None)
    while p is not None:
        if isinstance(p, ast.If) and n is not p.test: g = proves(p.test, sy, lb, n in p.body); out += [(g, p.test)] if g else []
        if isinstance(p, ast.IfExp) and n is not p.test: g = proves(p.test, sy, lb, n is p.body); out += [(g, p.test)] if g else []
        for fld in ('body', 'orelse', 'finalbody'):
            b = getattr(p, fld, None)
            if isinstance(b, list) and n in b:
                for s in b[:b.index(n)]:
                    if isinstance(s, ast.If) and leaves(s.body): g = proves(s.test, sy, lb, False); out += [(g, s.test)] if g else []
        if isinstance(p, FN): break
        n, p = p, getattr(p, 'parent', None)
    return out
# ---------------------------------------------------------------- nyelők
out, seen = [], set(); line = lambda n: getattr(n, 'lineno', 0); step = lambda n, m: {'file': n.mod.rel, 'line': line(n), 'code': src(n), 'note': m}
def emit(rule, n, t=None, **x):
    at = x.get('at'); k = (rule, at[0] if at else n.mod.rel, at[1] if at else line(n), 0 if at else n.col_offset, t.kind if t else '')
    if k in seen: return
    seen.add(k); tr = []
    if t:
        tr.append(step(t.n, 'S:' + t.kind + (':' + t.note if t.note else '')))
        for q, m in t.path:
            s = step(q, m)
            if tr[-1]['file'] == s['file'] and tr[-1]['line'] == s['line'] and len(tr) > 1: tr[-1]['note'] += '; ' + m
            else: tr.append(s)
    out.append({'rule': rule, 'file': at[0] if at else n.mod.rel, 'line': at[1] if at else line(n), 'code': at[2] if at else src(n, 180), 'src': t.kind if t else '', 'srcNote': t.note if t else '', 'label': t.label if t else '', 'conf': x.get('conf', t.conf if t else 2), 'trace': tr + x.get('trace', []), 'sink': x.get('sink') or dotted(n.func).split('.')[-1] if isinstance(n, ast.Call) else x.get('sink', ''), 'server': isweb(n.mod), 'note': x.get('note', ''), 'unknown': x.get('unknown', '')})
RULE = {'sql': 'py.sql-injection', 'cmd': 'py.shell', 'eval': 'py.eval', 'path': 'py.path-traversal', 'ssrf': 'py.ssrf', 'redirect': 'py.open-redirect', 'ssti': 'py.ssti', 'xss': 'py.xss', 'deser': 'py.unsafe-load', 'regex': 'py.regex-injection', 'log': 'leak.log', 'resp': 'leak.response'}
def sink(kind, n, e, need=None, unknown=False, note='', name=None, v=None):
    if e is None: return
    state['b'] = 0; v = v or ev(e)
    if need and not need(v): return
    leak = kind in ('log', 'resp'); hit = False
    for t in v.t:
        if leak != (t.kind in ('secret', 'err')) or kind in t.san or kind == 'log' and t.kind == 'err': continue
        sy, lb, nt, drop, conf = set(t.syms), {t.label, src(t.n, 60)}, note, False, t.conf
        if t.n and isinstance(t.n, ast.arg): sy.add(t.n.arg)
        if not leak:
            for at in [n] + [p[0] for p in t.path]:
                for g, w in guards(at, sy, lb):
                    if g == 'all': drop = True
                    elif g == 'prefix':
                        if kind == 'path' and re.search(r'realpath|abspath|resolve\(|normpath|is_relative_to', src(at.fn, 100000) if getattr(at, 'fn', None) else ''): drop = True
                        elif kind == 'path': nt += ' Van startswith-ellenőrzés (%d. sor), de feloldatlan útvonalra: a „../” átjut rajta.' % line(w)
                        elif kind == 'redirect': nt += ' A startswith-ellenőrzés (%d. sor) a „//gonosz.hu” címet átengedi.' % line(w)
                    else: conf = 1; nt += ' Van ellenőrzés a(z) %d. sorban (%s); nézd meg, hogy elég szigorú-e.' % (line(w), src(w, 50))
        if drop: continue
        hit = True; emit(RULE[kind], n, t.w(conf=conf), note=nt.strip(), sink=name)
    if not hit and unknown and not leak and not v.t and not v.c and v.u and v.x and '\1' in v.x and v.x != '\1': emit(RULE[kind], n, None, conf=0, unknown=v.u[0][1] or src(v.u[0][0], 50), trace=[step(v.u[0][0], 'az eredete nem követhető: ' + (v.u[0][1] or src(v.u[0][0], 50)))], sink=name)
SQL = re.compile(r'\b(select\s[\s\S]*\bfrom\b|insert\s+into|update\s[\s\S]*\bset\b|delete\s+from|(create|alter|drop|truncate)\s+(table|view|index|user|database)|where\s|order\s+by|union\s+select|pragma\s)', re.I)
alts = lambda v: v.x.split('\2') if v.x is not None else ['\1']; fixed = lambda v: all(re.match(r'(https?|wss?)://[^/\1?#]+[/?#]|/(?![/\1\\])|$', s) for s in alts(v))
kw = lambda n, k: next((q.value for q in n.keywords if q.arg == k), None); istrue = lambda q: isinstance(q, ast.Constant) and q.value is True; isfalse = lambda q: isinstance(q, ast.Constant) and q.value is False
failed = 0
def check(n):
    f = full(n.func); last = f.split('.')[-1]; A = n.args; a0 = A[0] if A else None; h = getattr(n, 'fn', None)
    if last in ('execute', 'executemany', 'executescript', 'raw', 'read_sql', 'read_sql_query', 'mogrify', 'exec_driver_sql', 'text', 'RawSQL', 'extra') and a0 is not None and target(n)[0] is None: sink('sql', n, a0, need=lambda v: any(SQL.search(s) for s in alts(v)) or last.startswith('execute') and v.t and v.x == '\1', unknown=True)
    if f in ('os.system', 'os.popen', 'commands.getoutput', 'subprocess.getoutput', 'subprocess.getstatusoutput', 'asyncio.create_subprocess_shell'): sink('cmd', n, a0, unknown=True)
    if re.match(r'subprocess\.(run|call|check_call|check_output|Popen)$', f):
        sh = kw(n, 'shell')
        if istrue(sh): sink('cmd', n, a0 if a0 is not None else kw(n, 'args'), unknown=True, note='A shell=True miatt a parancsértelmező is feldolgozza.')
        elif isinstance(a0, (ast.List, ast.Tuple)) and a0.elts: sink('cmd', n, a0.elts[0])
    if f in ('eval', 'exec', 'compile', '__import__', 'importlib.import_module') and a0 is not None: sink('eval', n, a0, unknown=f in ('eval', 'exec'))
    if f in ('open', 'io.open', 'os.remove', 'os.unlink', 'os.listdir', 'os.rename', 'shutil.rmtree', 'shutil.copy', 'shutil.move', 'aiofiles.open') or last in ('send_file', 'FileResponse'): sink('path', n, a0)
    if last in ('read_text', 'read_bytes', 'write_text', 'write_bytes', 'unlink') and isinstance(n.func, ast.Attribute) or last == 'open' and isinstance(n.func, ast.Attribute) and f not in ('io.open', 'aiofiles.open', 'os.open', 'webbrowser.open'): sink('path', n, n.func.value)
    if re.match(r'(requests|httpx)\.(get|post|put|patch|delete|head|request)$', f) or f in ('urllib.request.urlopen', 'urllib.request.Request', 'urllib.request.urlretrieve') or last in ('get', 'post') and re.search(r'(session|client)\.(get|post)$', f): u = A[1] if last == 'request' and len(A) > 1 else a0; sink('ssrf', n, u if u is not None else kw(n, 'url'), need=lambda v: not fixed(v))
    if last in ('redirect', 'HttpResponseRedirect', 'RedirectResponse', 'HTTPFound'): sink('redirect', n, a0 if a0 is not None else kw(n, 'url'), need=lambda v: not fixed(v))
    if last in ('render_template_string', 'from_string') or f in ('jinja2.Template', 'mako.template.Template'): sink('ssti', n, a0, unknown=False)
    if last in ('Markup', 'mark_safe'): sink('xss', n, a0)
    if last in ('render_template', 'render', 'TemplateResponse') and TPL:
        tn = next((q.value for q in A if isinstance(q, ast.Constant) and isinstance(q.value, str)), None); dct = next((q for q in A if isinstance(q, ast.Dict)), None) or next((k.value for k in n.keywords if k.arg == 'context' and isinstance(k.value, ast.Dict)), None); given = {k.arg: k.value for k in n.keywords if k.arg}
        if dct is not None: given.update({k.value: v for k, v in zip(dct.keys, dct.values) if isinstance(k, ast.Constant)})
        for rel, text in TPL:
            if not tn or not (rel == tn or rel.endswith('/' + tn)): continue
            for m in re.finditer(r'\{\{\s*(\w+)[\w.]*\s*\|\s*safe\s*\}\}', text):
                if m.group(1) in given:
                    ln = text[:m.start()].count('\n') + 1; code = text.split('\n')[ln - 1].strip()[:160]
                    for t in ev(given[m.group(1)]).t:
                        if t.kind not in ('secret', 'err') and 'xss' not in t.san: emit('py.xss', n, t, at=(rel, ln, code), sink='|safe', trace=[step(n, 'a sablon megkapja: ' + tn), {'file': rel, 'line': ln, 'code': code, 'note': 'nyers kiírás, átalakítás nélkül'}], note='A |safe itt kikapcsolja az automatikus védelmet.')
    if f in ('lxml.etree.XMLParser',) and istrue(kw(n, 'resolve_entities')) and not isfalse(kw(n, 'resolve_entities')): emit('py.xxe', n, None)
    if last in ('HttpResponse', 'HTMLResponse', 'make_response') and a0 is not None: sink('xss', n, a0, need=lambda v: '<' in (v.x or '') or last == 'HTMLResponse')
    if last in ('JsonResponse', 'JSONResponse', 'jsonify', 'HttpResponse', 'make_response', 'HTTPException'): [sink('resp', n, e) for e in A[:2] + [q.value for q in n.keywords if q.arg != 'status_code']]
    if f in ('pickle.loads', 'pickle.load', 'cPickle.loads', 'dill.loads', 'marshal.loads', 'jsonpickle.decode', 'shelve.open') : sink('deser', n, a0); (None if any(o['rule'] == 'py.unsafe-load' and o['file'] == n.mod.rel and o['line'] == line(n) for o in out) or ev(a0).c else emit('py.unsafe-load', n, None, conf=0, unknown='az adat eredete nem külső bemenet', trace=[]))
    if f == 'yaml.load' and not any('Safe' in src(q) for q in A[1:] + [k.value for k in n.keywords]): v = ev(a0); t = next((q for q in v.t if q.kind != 'secret'), None); emit('py.unsafe-load', n, t) if t else emit('py.unsafe-load', n, None, conf=1, note='A yaml.load SafeLoader nélkül kódot is futtathat.')
    if f in ('re.compile', 're.match', 're.search', 're.fullmatch', 're.sub', 're.findall') and a0 is not None: sink('regex', n, a0, need=lambda v: any(t.kind == 'http' for t in v.t))
    if f == 'print' or re.search(r'(^|\.)(logging|logger|log)\.(debug|info|warning|error|critical|exception)$', f): [sink('log', n, a) for a in A]
    if f in ('jwt.decode', 'jose.jwt.decode'):
        o = kw(n, 'options')
        if isfalse(kw(n, 'verify')) or o is not None and re.search(r"verify_signature'?\"?: False", src(o)): emit('py.jwt-weak', n, None, note='Az aláírás ellenőrzése ki van kapcsolva.')
        if 'none' in src(kw(n, 'algorithms')).lower() if kw(n, 'algorithms') is not None else False: emit('py.jwt-weak', n, None, note='A „none” algoritmus aláírás nélküli tokent is elfogad.')
    if f in ('jwt.encode', 'jose.jwt.encode', 'jwt.decode', 'jose.jwt.decode', 'hmac.new'): 
        k = A[1] if len(A) > 1 and f != 'hmac.new' else a0 if f == 'hmac.new' else kw(n, 'key'); v = ev(k) if k is not None else None
        if v and v.c and v.x: emit('py.jwt-weak', n, None, note='Az aláírókulcs a kódban van: %s••••.' % v.x[:2], trace=[step(q, 'itt használja') | {'code': src(k, 40)} for q in [k]])
    if last == 'extractall' and re.search(r'tar', f + src(n.func), re.I) and kw(n, 'filter') is None: emit('py.archive', n, None)
    if last == 'set_cookie' and a0 is not None and re.search(r'sess|token|auth|jwt', ev(a0).x or '', re.I): miss = [k for k in ('httponly', 'secure', 'samesite') if kw(n, k) is None]; emit('js.cookie-flags', n, None, note='Hiányzik: ' + ', '.join(miss) + '. Süti: ' + ev(a0).x + '.') if miss else None
def handlers():
    for m in mods.values():
        if not isweb(m): continue
        for fn in list(m.fns.values()):
            r = route(fn)
            if not r: continue
            for e in returns.get(id(fn), []):
                q = e.elts[0] if isinstance(e, ast.Tuple) and e.elts else e
                if not isinstance(q, ast.Call): sink('xss', q, q, need=lambda v: '<' in (v.x or '') and any(i[0] == 'flask' for i in m.imports.values()), name='return'); sink('resp', q, q, name='return')
                elif full(q.func) == 'str': sink('resp', q, q, name='return')
for m in mods.values():
    for n in ast.walk(m.tree):
        if time.time() - T0 > MAXS: break
        try:
            if isinstance(n, ast.Call) and hasattr(n, 'mod'): check(n)
            elif isinstance(n, ast.Assign) and any(re.search(r'(^|\.)(secret_key|SECRET_KEY|JWT_SECRET\w*)(\[\])?$', dotted(t)) or isinstance(t, ast.Subscript) and re.search(r'SECRET_KEY', src(t)) for t in n.targets):
                v = ev(n.value)
                if v.c and v.x and len(v.x) > 2: emit('crypto.static-key', n, None, note='A titkos kulcs a kódban van: %s••••.' % v.x[:2]); out[-1]['code'] = src(n.targets[0]) + ' = "••••"'
        except Exception as e:
            failed += 1
            if __import__('os').environ.get('MANTIS_DEBUG') == '1': import traceback; print(m.rel, getattr(n, 'lineno', 0), traceback.format_exc()[-600:], file=sys.stderr)
try: handlers()
except Exception: failed += 1
sys.stdout.buffer.write(json.dumps({'findings': out, 'files': analyzed, 'failed': failed, 'truncated': time.time() - T0 > MAXS, 'ms': int((time.time() - T0) * 1000)}, ensure_ascii=False).encode('utf-8'))

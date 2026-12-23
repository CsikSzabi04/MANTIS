// Adatfolyam-elemző C#, PHP, Java és Go kódhoz. Függvényen belül, sorrendben követi a külső adatot (HTTP-kérés, parancssor)
// a veszélyes hívásig, és a saját függvényeken át is, ha a függvény neve egyedi. Ismeri a tisztítókat (htmlspecialchars, int.Parse…)
// és az ellenőrzéseket (in_array, Regex.IsMatch…). A projekt kódja nem fut le, csak szövegként olvassuk.
// Bemenet (stdin): {files:[{rel,text}], maxMs}; kimenet: ugyanaz a formátum, mint a js-flow.js-é.
'use strict';
const T0 = Date.now(); let RAW = '';
process.stdin.setEncoding('utf8'); process.stdin.on('data', d => RAW += d);
process.stdin.on('end', () => { let o; try { o = main(JSON.parse(RAW.replace(/^\uFEFF/, ''))); } catch (e) { o = { findings: [], files: [], failed: 1, error: String(e && e.stack || e) }; } process.stdout.write(JSON.stringify(o)); });

const LANG = { '.php': 'php', '.phtml': 'php', '.cs': 'cs', '.java': 'java', '.go': 'go' };
const OPS = ['?->', '===', '!==', '??=', '...', '->', '=>', '::', '?.', '.=', '+=', '-=', '??', '==', '!=', '<=', '>=', '&&', '||', '++', '--', ':=', '<<', '>>'];
const OPEN = '\u27e8', CLOSE = '\u27e9', PAIR = { '(': ')', '[': ']', '{': '}', [OPEN]: CLOSE }, SHUT = new Set([')', ']', '}', CLOSE]);
const RULE = { sql: 'sql.injection', cmd: 'inj.command', code: 'inj.code', include: 'inj.include', path: 'inj.path', redirect: 'inj.redirect', ssrf: 'inj.ssrf', xss: 'inj.xss', deser: 'inj.deserialize', xxe: 'inj.xxe', ldap: 'inj.ldap', xpath: 'inj.xpath', regex: 'inj.regex' };
const ASSIGN = new Set(['=', '.=', '+=', '??=', ':=']), CMP = new Set(['==', '===', '!=', '!==', '<', '>', '<=', '>=', 'instanceof', '!']);
const NUMT = /^(int|long|short|byte|sbyte|uint|ulong|ushort|bool|boolean|double|float|decimal|Guid|DateTime|DateTimeOffset|DateOnly|TimeOnly|TimeSpan|char|Int32|Int64|Boolean|Integer|Long|Short|Double|Float|UUID|LocalDate|LocalDateTime|Instant|BigDecimal|BigInteger|u?int(?:8|16|32|64)?|float(?:32|64)|time\.Time|uuid\.UUID)(\[\])?$/;
const CAST = /^(int|integer|float|double|bool|boolean|long|short|byte|decimal|uint|ulong)$/;
const SQLTEXT = /\b(where|and|or|having|limit|offset|order\s+by|values|set)\b/i;
const CLEANM = /^(Length|Count|LongLength|count|length|size|isEmpty|IsEmpty|equals|Equals|equalsIgnoreCase|StartsWith|EndsWith|Contains|ContainsKey|contains|containsKey|startsWith|endsWith|matches|IndexOf|indexOf|LastIndexOf|lastIndexOf|GetHashCode|hashCode|HasValue|Any|All|CompareTo|compareTo|isBlank|IsMatch|Exists|exists|has|Has|hasFile|filled|boolean|integer|toInt|intValue|longValue|getFileName)$/;
const KW = /^(if|for|foreach|while|switch|catch|using|lock|fixed|return|new|typeof|nameof|sizeof|default|checked|unchecked|synchronized|try|when|else|do|throw|await|base|this|super|get|set|init|add|remove|function|fn|func|match)$/;
const COMMON = /^(query|exec|execute|get|post|put|delete|send|write|read|open|close|run|start|find|save|update|create|insert|select|where|load|parse|format|render|redirect|print|log|add|set|has|map|filter|apply|call|invoke|handle|process|validate|check)$/i;

// ------------------------------------------------------------------ szabályok nyelvenként
// forrás: [minta, fajta]   nyelő: [hívásforma, minta, kategória, argumentum, beállítások]   tisztító: [minta, kategóriák]   ellenőrzés: [minta, argumentum, beállítások]
const SRC = {
  php: [['\\$_(?:GET|POST|REQUEST|COOKIE|FILES)', 'http'], ['\\$_SERVER\\["?(?:HTTP_\\w+|REQUEST_URI|QUERY_STRING|PHP_SELF|PATH_INFO|ORIG_PATH_INFO|REDIRECT_URL)"?\\]', 'http'], ['\\$HTTP_RAW_POST_DATA', 'http'], ['file_get_contents\\("php://input"\\)', 'http'],
    ['\\$(?:request|req)->(?:query|request|attributes|cookies|headers|files)->get', 'http'], ['\\$(?:request|req)->(?:input|get|query|post|all|only|except|json|route|header|cookie|file|string|str|getContent|getQueryParams|getParsedBody|getUploadedFiles|getCookieParams|getBody|getUri|getHeaderLine|getHeader|getAttribute|validated|safe)', 'http'],
    ['request\\(\\)->(?:input|get|query|post|all|only|json|route|header|cookie|string)', 'http'], ['request\\("', 'http'], ['(?:Request|Input)::(?:input|get|query|post|all|only|json|header|cookie)', 'http'], ['\\$argv', 'cli']],
  cs: [['(?:\\w+\\.)?(?:Request|request|req)\\.(?:Query|Form|QueryString|Params|Cookies|Headers|RouteValues|Path|PathBase|RawUrl|Url|UserAgent|UrlReferrer|Body|InputStream|Files|ServerVariables)', 'http'], ['(?:\\w+\\.)?Request\\[', 'http'], ['Environment\\.GetCommandLineArgs', 'cli']],
  java: [['(?:request|req|httpRequest|servletRequest|httpServletRequest)\\.(?:getParameter|getParameterValues|getParameterMap|getHeader|getHeaders|getQueryString|getRequestURI|getRequestURL|getPathInfo|getCookies|getInputStream|getReader|getPart|getParts|queryParams|params|body|headers|cookie|queryMap|pathParam|formParam|queryParam)', 'http']],
  go: [['(?:r|req|request)\\.(?:URL\\.Query\\(\\)|URL\\.Path|URL\\.RawQuery|URL\\.String\\(\\)|FormValue|PostFormValue|FormFile|Form|PostForm|MultipartForm|Body|Header\\.Get|Cookie|Referer|UserAgent|Host)', 'http'],
    ['(?:c|ctx|ec)\\.(?:Query|DefaultQuery|Param|Params|PostForm|DefaultPostForm|GetHeader|Cookie|GetQuery|GetPostForm|QueryArray|QueryMap|PostFormArray|FormFile|QueryParam|QueryParams|FormValue|FormParams|BodyParser|GetRawData|ShouldBind\\w*|BindJSON|BindQuery|Bind)', 'http'], ['mux\\.Vars', 'http'], ['chi\\.URLParam', 'http'], ['os\\.Args', 'cli']],
};
const GODB = /^(?:db|tx|conn|pool|sqlx|gorm|database|sqldb|store|repo)$|(?:DB|Db|Tx|Conn|Pool)$/;
const SINK = {
  php: [['f', 'mysqli_query|mysqli_multi_query|mysqli_real_query|mysql_query|pg_query|pg_send_query|sqlite_query|sqlsrv_query|odbc_exec|db2_exec|mssql_query|oci_parse', 'sql', '*'],
    ['m', 'query|evaluate', 'xpath', 0, { recv: /xpath/i }],
    ['m', 'query|exec|multi_query|real_query|prepare|unprepared|statement|raw|whereRaw|orWhereRaw|orderByRaw|havingRaw|selectRaw|groupByRaw|get_results|get_row|get_var|get_col', 'sql', 0],
    ['a', 'DB::(?:select|statement|unprepared|raw|insert|update|delete|affectingStatement)', 'sql', 0],
    ['f', 'system|exec|shell_exec|passthru|popen|proc_open|pcntl_exec', 'cmd', 0], ['f', 'eval|assert|create_function|call_user_func|call_user_func_array', 'code', '*'],
    ['f', 'file_get_contents|fopen|readfile|file|fpassthru|unlink|file_put_contents|copy|rename|rmdir|mkdir|opendir|scandir|highlight_file|show_source|parse_ini_file|simplexml_load_file|glob', 'path', 0], ['f', 'move_uploaded_file', 'path', 1],
    ['f', 'curl_init|fsockopen|get_headers|stream_socket_client', 'ssrf', 0], ['f', 'curl_setopt', 'ssrf', 2, { need: /CURLOPT_URL/ }], ['a', 'Http::(?:get|post|put|patch|delete|head)', 'ssrf', 0],
    ['f', 'printf|vprintf|die|exit', 'xss', '*'], ['f', 'header', 'redirect', 0, { need: /^"\s*Location\s*:/i }], ['f', 'redirect', 'redirect', 0], ['a', 'Redirect::(?:to|away)|redirect\\(\\)->(?:to|away)', 'redirect', 0],
    ['f', 'unserialize', 'deser', 0, { unless: /allowed_classes"=>false/ }], ['f', 'simplexml_load_string', 'xxe', 0, { need: /LIBXML_NOENT/ }], ['m', 'loadXML', 'xxe', 0, { need: /LIBXML_NOENT/ }],
    ['f', 'ldap_search|ldap_list|ldap_read', 'ldap', 2], ['f', 'preg_match|preg_match_all|preg_replace|preg_replace_callback|preg_split|preg_grep', 'regex', 0]],
  cs: [['n', 'SqlCommand|SqliteCommand|SQLiteCommand|NpgsqlCommand|MySqlCommand|OleDbCommand|OdbcCommand|OracleCommand|SqlDataAdapter|NpgsqlDataAdapter|MySqlDataAdapter|SQLiteDataAdapter', 'sql', 0, { init: /CommandText/ }],
    ['m', 'ExecuteSqlRaw|ExecuteSqlRawAsync|FromSqlRaw|SqlQueryRaw|ExecuteSqlCommand|ExecuteSqlCommandAsync', 'sql', 0], ['m', 'FromSql|SqlQuery|ExecuteSql|ExecuteSqlAsync', 'sql', 0, { composed: 1 }],
    ['m', 'Query|QueryAsync|QueryFirst|QueryFirstAsync|QueryFirstOrDefault|QueryFirstOrDefaultAsync|QuerySingle|QuerySingleAsync|QuerySingleOrDefault|QuerySingleOrDefaultAsync|QueryMultiple|QueryMultipleAsync|Execute|ExecuteAsync|ExecuteScalar|ExecuteScalarAsync|ExecuteReader|ExecuteReaderAsync', 'sql', 0, { recv: /conn|connection|^_?db$|cnn|sql|dapper/i }],
    ['a', 'Process\\.Start', 'cmd', '*'], ['n', 'ProcessStartInfo', 'cmd', '*', { init: /FileName|Arguments/ }],
    ['a', '(?:System\\.IO\\.)?File\\.(?:Copy|Move|Replace)', 'path', '*'], ['a', '(?:System\\.IO\\.)?File\\.(?:ReadAllText|ReadAllTextAsync|ReadAllBytes|ReadAllBytesAsync|ReadAllLines|ReadAllLinesAsync|ReadLines|OpenRead|OpenText|OpenWrite|Open|Create|Delete|WriteAllText|WriteAllTextAsync|WriteAllBytes|WriteAllBytesAsync|AppendAllText|AppendAllTextAsync)', 'path', 0],
    ['a', '(?:System\\.IO\\.)?Directory\\.(?:GetFiles|EnumerateFiles|GetDirectories|Delete|CreateDirectory|EnumerateFileSystemEntries)', 'path', 0], ['n', 'FileStream|FileInfo|DirectoryInfo|PhysicalFileResult', 'path', 0], ['f', 'PhysicalFile', 'path', 0],
    ['f', 'Redirect|RedirectPermanent|RedirectPreserveMethod|RedirectPermanentPreserveMethod', 'redirect', 0], ['a', '(?:\\w+\\.)?Response\\.Redirect|(?:Typed)?Results\\.Redirect', 'redirect', 0], ['n', 'RedirectResult', 'redirect', 0],
    ['m', 'GetAsync|GetStringAsync|GetByteArrayAsync|GetStreamAsync|PostAsync|PostAsJsonAsync|PutAsync|PutAsJsonAsync|DeleteAsync|PatchAsync|GetFromJsonAsync|SendAsync', 'ssrf', 0, { recv: /client|http/i }], ['a', '(?:Http)?WebRequest\\.Create', 'ssrf', 0],
    ['m', 'DownloadString|DownloadStringTaskAsync|DownloadData|DownloadDataTaskAsync|DownloadFile|DownloadFileTaskAsync|OpenRead|UploadString', 'ssrf', 0, { recv: /client|wc|web/i }],
    ['a', 'Html\\.Raw', 'xss', 0], ['n', 'HtmlString|MarkupString', 'xss', 0], ['a', '(?:\\w+\\.)?Response\\.(?:Write|WriteAsync)', 'xss', 0], ['f', 'Content', 'xss', 0, { need: /text\/html/ }],
    ['a', 'new(?:BinaryFormatter|SoapFormatter|LosFormatter|NetDataContractSerializer|ObjectStateFormatter)\\(\\)\\.Deserialize', 'deser', 0], ['m', 'Deserialize', 'deser', 0, { type: 'fmt' }],
    ['a', 'JsonConvert\\.DeserializeObject(?:<[^>]*>)?', 'deser', 0, { need: /TypeNameHandling\.(?:All|Auto|Objects|Arrays)/ }],
    ['n', 'DirectorySearcher', 'ldap', '*'], ['m', 'SelectNodes|SelectSingleNode', 'xpath', 0], ['n', 'Regex', 'regex', 0], ['a', 'Regex\\.(?:IsMatch|Match|Matches|Replace|Split)', 'regex', 1], ['a', 'CSharpScript\\.(?:EvaluateAsync|RunAsync|Create)', 'code', 0]],
  java: [['m', 'executeQuery|executeUpdate|executeLargeUpdate|addBatch|prepareStatement|prepareCall|createNativeQuery|createQuery|createSQLQuery|queryForList|queryForObject|queryForMap|queryForRowSet|batchUpdate', 'sql', 0],
    ['m', 'execute|update|query', 'sql', 0, { recv: /jdbc|template|stmt|statement|^st$|conn|connection|^db$|^em$|entityManager|session/i }],
    ['a', 'Runtime\\.getRuntime\\(\\)\\.exec', 'cmd', '*'], ['n', 'ProcessBuilder', 'cmd', '*'],
    ['n', 'File|FileInputStream|FileOutputStream|FileReader|FileWriter|RandomAccessFile', 'path', '*'], ['a', 'Paths\\.get|Path\\.of', 'path', '*'],
    ['a', 'Files\\.(?:readAllBytes|readAllLines|readString|newInputStream|newOutputStream|newBufferedReader|newBufferedWriter|delete|deleteIfExists|write|writeString|copy|move|lines|createFile|createDirectories)', 'path', 0],
    ['m', 'sendRedirect', 'redirect', 0], ['n', 'RedirectView', 'redirect', 0], ['n', 'URL', 'ssrf', 0], ['a', 'URI\\.create', 'ssrf', 0], ['m', 'getForObject|getForEntity|postForObject|postForEntity|exchange', 'ssrf', 0, { recv: /template|client|rest/i }],
    ['a', '(?:response|resp|res)\\.getWriter\\(\\)\\.(?:print|println|write|printf|append|format)', 'xss', '*'], ['m', 'print|println|write', 'xss', '*', { recv: /^(writer|pw|printWriter|out)$/, notAfter: 'System' }],
    ['n', 'ObjectInputStream|XMLDecoder', 'deser', 0], ['m', 'load|loadAs|loadAll', 'deser', 0, { recv: /yaml/i }], ['m', 'search', 'ldap', 1, { recv: /ctx|context|ldap/i }], ['m', 'evaluate|compile', 'xpath', 0, { recv: /xpath|^xp$/i }],
    ['a', 'Pattern\\.compile', 'regex', 0], ['m', 'eval', 'code', 0, { recv: /engine|script/i }], ['m', 'parseExpression', 'code', 0, { recv: /parser/i }]],
  go: [['m', 'Query|QueryRow|Exec|Prepare|Raw|Where|Order|Having|Joins|MustExec|Queryx|QueryRowx|NamedExec|NamedQuery', 'sql', 0, { recv: GODB }],
    ['m', 'QueryContext|QueryRowContext|ExecContext|PrepareContext|QueryxContext|QueryRowxContext|NamedExecContext', 'sql', 1, { recv: /db|tx|conn|sqlx|pool/i }], ['m', 'SelectContext|GetContext', 'sql', 2, { recv: /db|tx|conn|sqlx|pool/i }], ['m', 'Select|Get', 'sql', 1, { recv: GODB }],
    ['a', 'exec\\.Command(?:Context)?', 'cmd', '*', { sp: 'gocmd' }],
    ['a', 'os\\.(?:Open|OpenFile|ReadFile|WriteFile|Remove|RemoveAll|Create|ReadDir)|ioutil\\.(?:ReadFile|WriteFile|ReadDir)', 'path', 0], ['a', 'http\\.ServeFile', 'path', 2], ['m', 'File|FileAttachment|SendFile', 'path', 0, { recv: /^(c|ctx)$/ }],
    ['a', 'http\\.Redirect', 'redirect', 2], ['m', 'Redirect', 'redirect', 1, { recv: /^(c|ctx)$/ }], ['a', 'http\\.(?:Get|Post|Head|PostForm)', 'ssrf', 0], ['a', 'http\\.NewRequest', 'ssrf', 1], ['a', 'http\\.NewRequestWithContext', 'ssrf', 2],
    ['a', 'fmt\\.Fprint(?:f|ln)?', 'xss', '1+', { first: /^(w|rw|writer|resp|res)$/ }], ['a', 'io\\.WriteString', 'xss', 1, { first: /^(w|rw|writer|resp|res)$/ }], ['m', 'Write|WriteString', 'xss', 0, { recv: /^(w|rw|writer|resp)$/ }],
    ['a', 'template\\.(?:HTML|JS|HTMLAttr|URL)', 'xss', 0], ['m', 'Data', 'xss', 2, { recv: /^(c|ctx)$/, need: /text\/html/ }], ['a', 'regexp\\.(?:Compile|MustCompile|MatchString|CompilePOSIX|MustCompilePOSIX)', 'regex', 0]],
};
const ALL = 'all';
const SAN = {
  php: [['intval|floatval|boolval|abs|round|floor|ceil|count|sizeof|strlen|mb_strlen|isset|empty|is_numeric|is_int|is_string|is_array|ctype_digit|ctype_alnum|ctype_alpha|in_array|array_key_exists|array_search|is_file|file_exists|md5|sha1|hash|crc32|password_hash|password_verify|base64_encode|bin2hex|urlencode|rawurlencode|http_build_query|uniqid|date|strtotime|checkdate|preg_match|preg_match_all|str_contains|str_starts_with|str_ends_with|strpos|stripos|strcmp|strcasecmp|hash_equals|json_encode|number_format|max|min|gettype', ALL],
    ['filter_var', ALL, { need: /FILTER_VALIDATE_(?:INT|FLOAT|BOOL|BOOLEAN|IP)/ }], ['htmlspecialchars|htmlentities|strip_tags|e|esc_html|esc_attr|esc_url|esc_js|wp_kses|wp_kses_post|sanitize_text_field', ['xss']],
    ['mysqli_real_escape_string|mysql_real_escape_string|real_escape_string|addslashes|pg_escape_string|sqlite_escape_string|escapeString|esc_sql', ['sql', 'esc']], ['pg_escape_literal|pg_escape_identifier|quote', ['sql']], ['prepare', ['sql'], { recv: /wpdb/ }],
    ['escapeshellarg|escapeshellcmd', ['cmd']], ['basename', ['path', 'include']], ['preg_quote', ['regex']], ['ldap_escape', ['ldap']]],
  cs: [['(?:int|long|short|byte|uint|ulong|decimal|double|float|bool|Guid|DateTime|DateTimeOffset|DateOnly|TimeSpan|Enum|Int32|Int64)\\.(?:Parse|TryParse|ParseExact)|Convert\\.To(?:Int16|Int32|Int64|Decimal|Double|Single|Boolean|DateTime|Byte)|[Ss]tring\\.IsNullOrEmpty|[Ss]tring\\.IsNullOrWhiteSpace|Uri\\.EscapeDataString|Uri\\.EscapeUriString|WebUtility\\.UrlEncode|HttpUtility\\.UrlEncode|UrlEncoder\\.Default\\.Encode|Url\\.IsLocalUrl|nameof|typeof|sizeof|Math\\.\\w+', ALL],
    ['HtmlEncoder\\.Default\\.Encode|HttpUtility\\.HtmlEncode|HttpUtility\\.HtmlAttributeEncode|(?:System\\.Net\\.)?WebUtility\\.HtmlEncode|Encoder\\.HtmlEncode|AntiXssEncoder\\.HtmlEncode|JavaScriptEncoder\\.Default\\.Encode|Html\\.Encode', ['xss']],
    ['Path\\.GetFileName|Path\\.GetFileNameWithoutExtension|Path\\.GetExtension', ['path']], ['Regex\\.Escape', ['regex']], ['(?:Encoder\\.)?LdapFilterEncode', ['ldap']]],
  java: [['Integer\\.parseInt|Integer\\.valueOf|Long\\.parseLong|Long\\.valueOf|Double\\.parseDouble|Float\\.parseFloat|Boolean\\.parseBoolean|Short\\.parseShort|UUID\\.fromString|LocalDate\\.parse|URLEncoder\\.encode|Objects\\.equals|StringUtils\\.isNumeric|StringUtils\\.isBlank|StringUtils\\.isEmpty|Math\\.\\w+', ALL],
    ['StringEscapeUtils\\.escapeHtml4?|HtmlUtils\\.htmlEscape|Encode\\.forHtml\\w*|Jsoup\\.clean', ['xss']], ['FilenameUtils\\.getName|FilenameUtils\\.getBaseName', ['path']], ['Pattern\\.quote', ['regex']]],
  go: [['strconv\\.(?:Atoi|ParseInt|ParseUint|ParseFloat|ParseBool)|len|uuid\\.Parse|uuid\\.MustParse|url\\.QueryEscape|url\\.PathEscape|strings\\.(?:Contains|HasPrefix|HasSuffix|EqualFold|Index|Count)', ALL],
    ['html\\.EscapeString|template\\.HTMLEscapeString|template\\.JSEscapeString', ['xss']], ['filepath\\.Base|path\\.Base', ['path']], ['regexp\\.QuoteMeta', ['regex']]],
};
const VAL = {
  php: [['in_array|array_key_exists|ctype_digit|ctype_alnum|ctype_alpha|ctype_xdigit|is_numeric|is_int', 0], ['filter_var', 0, { need: /FILTER_VALIDATE_(?:INT|FLOAT|BOOL|BOOLEAN|IP)/ }], ['preg_match', 1, { anch: 0 }], ['isset', 'key'], ['strpos|stripos|str_contains', 0, { dots: 1 }]],
  cs: [['Contains|ContainsKey', 0, { m: 1, dotsRecv: 1 }], ['Regex\\.IsMatch', 0, { anch: 1 }], ['(?:int|long|short|Guid|decimal|double)\\.TryParse', 0], ['Url\\.IsLocalUrl', 0], ['Enum\\.IsDefined', 1]],
  java: [['contains|containsKey', 0, { m: 1, dotsRecv: 1 }], ['matches', 'recv', { m: 1 }], ['Pattern\\.matches', 1], ['StringUtils\\.(?:isNumeric|isAlphanumeric|isAlpha)', 0]],
  go: [['strings\\.Contains', 0, { dots: 1 }], ['MatchString', 0, { m: 1 }], ['slices\\.Contains', 1]],
};
const rx = s => new RegExp('(?:' + s + ')(?![\\w$])', 'y');
for (const L of Object.keys(SRC)) { SRC[L] = SRC[L].map(d => ({ re: rx(d[0]), src: d[1] })); SINK[L] = SINK[L].map(d => ({ kind: d[0], re: rx(d[1]), cat: d[2], arg: d[3], o: d[4] || {} })); SAN[L] = SAN[L].map(d => ({ re: rx(d[0]), cats: d[1], o: d[2] || {} })); VAL[L] = VAL[L].map(d => ({ re: rx(d[0]), arg: d[1], o: d[2] || {} })); }

// ------------------------------------------------------------------ szövegbontás: a karakterláncok beágyazott kifejezései ⟨ ⟩ közé kerülnek
function lex(src, lang, line0, nested) {
  const t = [], n = src.length; let i = 0, line = line0 || 1, code = lang !== 'php' || nested;
  const add = (k, v, l, x) => { const o = { k, v, l }; if (x) Object.assign(o, x); t.push(o); };
  const nl = (a, b) => { for (let k = a; k < b; k++) if (src.charCodeAt(k) === 10) line++; };
  const inner = (s, l, bare) => { const p = lex(s, lang, l, true); if (p.length) { add('op', OPEN, l, bare ? { bare: 1 } : null); for (const y of p) t.push(y); add('op', CLOSE, l); } };
  const match = (j, o, c) => { let d = 0; for (let k = j; k < n; k++) { const ch = src[k]; if (ch === '"' || ch === "'") { for (k++; k < n && src[k] !== ch; k++) if (src[k] === '\\') k++; continue; } if (ch === o) d++; else if (ch === c && --d === 0) return k; } return n - 1; };
  function csStr(j) {
    let ip = false, vb = false; while (src[j] === '$' || src[j] === '@') { if (src[j] === '$') ip = true; else vb = true; j++; }
    let q = 0; while (src[j + q] === '"') q++; const sl = line, parts = []; let buf = '';
    if (q >= 3) { const cl = '"'.repeat(q); j += q; while (j < n && !src.startsWith(cl, j)) { if (ip && src[j] === '{') { const e = match(j, '{', '}'); parts.push([src.slice(j + 1, e), line]); nl(j, e); j = e + 1; continue; } if (src[j] === '\n') line++; buf += src[j++]; } j += q; }
    else if (q === 2) j += 2;
    else { j++; while (j < n) { const ch = src[j]; if (ch === '\n') { if (!vb) break; line++; } if (!vb && ch === '\\') { buf += src[j + 1] || ''; j += 2; continue; } if (ch === '"') { if (vb && src[j + 1] === '"') { buf += '"'; j += 2; continue; } j++; break; } if (ip && ch === '{') { if (src[j + 1] === '{') { buf += '{'; j += 2; continue; } const e = match(j, '{', '}'); parts.push([src.slice(j + 1, e), line]); nl(j, e); j = e + 1; continue; } if (ip && ch === '}' && src[j + 1] === '}') { buf += '}'; j += 2; continue; } buf += ch; j++; } }
    add('str', buf, sl); for (const p of parts) inner(p[0].replace(/^([^:"]*?)(?::[^:"]*|,\s*-?\d+)$/, '$1'), p[1]); return j;
  }
  function phpParts(body, sl) {
    const ps = [], put = (c, k) => ps.push([c, l, (body.slice(0, k).split("'").length % 2 === 1) && SQLTEXT.test(body.slice(0, k))]); let l = sl;
    for (let k = 0; k < body.length; k++) {
      const ch = body[k]; if (ch === '\n') { l++; continue; } if (ch === '\\') { k++; continue; }
      if (ch === '{' && body[k + 1] === '$') { let d = 0, e = k; for (; e < body.length; e++) { if (body[e] === '{') d++; else if (body[e] === '}' && --d === 0) break; } put(body.slice(k + 1, e), k); k = e; continue; }
      if (ch === '$' && body[k + 1] === '{') { const e = body.indexOf('}', k), f = e < 0 ? body.length : e; put('$' + body.slice(k + 2, f), k); k = f; continue; }
      if (ch === '$' && /[A-Za-z_]/.test(body[k + 1] || '')) { const m = /^\$[A-Za-z_]\w*(?:\[[^\]\n]*\]|->[A-Za-z_]\w*)?/.exec(body.slice(k)); put(m[0], k); k += m[0].length - 1; }
    }
    return ps;
  }
  function phpQ(j, q, shell) { const s0 = j, sl = line; while (j < n && src[j] !== q) { if (src[j] === '\\') j++; j++; } const body = src.slice(s0, j); nl(s0, j); add('str', body.replace(/\\(.)/g, '$1'), sl, shell ? { shell: 1 } : null); for (const p of phpParts(body, sl)) inner(p[0], p[1], p[2]); return j + 1; }
  while (i < n) {
    if (!code) { const a = src.indexOf('<?', i); if (a < 0) break; nl(i, a); i = a + 2; if (src[i] === '=') { i++; add('id', 'echo', line); } else if (/^php/i.test(src.substr(i, 3))) i += 3; code = true; continue; }
    const c = src[i], d = src[i + 1];
    if (c === '\n') { if (lang === 'go' && t.length) { const p = t[t.length - 1]; if (p.k !== 'op' || /^(\)|\]|\}|\+\+|--)$/.test(p.v)) add('op', ';', line); } line++; i++; continue; }
    if (c <= ' ' || c === '\ufeff') { i++; continue; }
    if (lang === 'php' && !nested && c === '?' && d === '>') { add('op', ';', line); i += 2; code = false; continue; }
    if (c === '/' && d === '/' || lang === 'php' && c === '#' && d !== '[') { while (i < n && src[i] !== '\n' && !(lang === 'php' && src[i] === '?' && src[i + 1] === '>')) i++; continue; }
    if (c === '/' && d === '*') { const e = src.indexOf('*/', i + 2), end = e < 0 ? n : e + 2; nl(i, end); i = end; continue; }
    if (lang === 'cs' && c === '#' && (!t.length || t[t.length - 1].l < line)) { while (i < n && src[i] !== '\n') i++; continue; }
    if (lang === 'cs' && c === '@' && /[A-Za-z_]/.test(d || '')) { i++; continue; }
    if (lang === 'cs' && (c === '"' || (c === '$' || c === '@') && (d === '"' || (d === '$' || d === '@') && src[i + 2] === '"'))) { i = csStr(i); continue; }
    if (lang === 'php') {
      if (c === "'") { let j = i + 1, buf = ''; const sl = line; while (j < n && src[j] !== "'") { if (src[j] === '\\' && (src[j + 1] === "'" || src[j + 1] === '\\')) { buf += src[j + 1]; j += 2; continue; } if (src[j] === '\n') line++; buf += src[j++]; } add('str', buf, sl); i = j + 1; continue; }
      if (c === '"' || c === '`') { i = phpQ(i + 1, c, c === '`'); continue; }
      if (src.startsWith('<<<', i)) { const m = /^<<<[ \t]*(["']?)([A-Za-z_]\w*)\1\r?\n/.exec(src.slice(i, i + 120)); if (m) { const j = i + m[0].length, sl = line + 1, re = new RegExp('\\n[ \\t]*' + m[2] + '(?!\\w)', 'g'); re.lastIndex = j - 1; const e = re.exec(src), end = e ? e.index : n, body = src.slice(j, end); add('str', body, sl); if (m[1] !== "'") for (const p of phpParts(body, sl)) inner(p[0], p[1], p[2]); const stop = e ? e.index + e[0].length : n; nl(i, stop); i = stop; continue; } }
      if (c === '$' && /[A-Za-z_\x80-\uffff]/.test(d || '')) { let j = i + 1; while (j < n && /[\w\x80-\uffff]/.test(src[j])) j++; add('var', src.slice(i, j), line); i = j; continue; }
    }
    if (c === '"') { if (lang === 'java' && src.startsWith('"""', i)) { const e = src.indexOf('"""', i + 3), end = e < 0 ? n : e, sl = line; add('str', src.slice(i + 3, end), sl); nl(i, end); i = end + 3; continue; } let j = i + 1, buf = ''; while (j < n && src[j] !== '"' && src[j] !== '\n') { if (src[j] === '\\') { buf += src[j + 1] || ''; j += 2; continue; } buf += src[j++]; } add('str', buf, line); i = j + 1; continue; }
    if (c === '`' && lang === 'go') { const e = src.indexOf('`', i + 1), end = e < 0 ? n : e, sl = line; add('str', src.slice(i + 1, end), sl); nl(i, end); i = end + 1; continue; }
    if (c === "'") { let j = i + 1; while (j < n && src[j] !== "'" && src[j] !== '\n') { if (src[j] === '\\') j++; j++; } add('str', src.slice(i + 1, j), line); i = j + 1; continue; }
    if (/[0-9]/.test(c)) { let j = i + 1; while (j < n && /[\w.]/.test(src[j])) j++; add('num', src.slice(i, j), line); i = j; continue; }
    if (/[A-Za-z_\x80-\uffff]/.test(c)) { let j = i + 1; while (j < n && /[\w\x80-\uffff]/.test(src[j])) j++; add('id', src.slice(i, j), line); i = j; continue; }
    let op = c; for (const o of OPS) if (src.startsWith(o, i)) { op = o; break; } add('op', op, line); i += op.length;
  }
  return t;
}
function join(T) { let s = ''; const pos = new Array(T.length + 1); for (let k = 0; k < T.length; k++) { pos[k] = s.length; const x = T[k]; s += x.k === 'str' ? '"' + x.v.slice(0, 80).replace(/["\\\r\n]/g, ' ') + '"' : x.v; } pos[T.length] = s.length; return { s, pos }; }

// ------------------------------------------------------------------ állapot
let T, J, L, F, SKIP, SC, EMIT, PASS, MEMBER; const CALLED = new Set(), GRAVE = new Set(['sql', 'cmd', 'code', 'deser', 'include']), DEFS = new Map(), RET = new Map(), SUM = new Map(), OUT = new Map();
const text = (a, b) => J.s.slice(J.pos[a], J.pos[Math.min(b, T.length)]);
const code = l => (F.lines[l - 1] || '').trim().slice(0, 200);
const prevV = i => (T[i - 1] ? T[i - 1].v : '');
const recvOf = i => (MEMBER.has(prevV(i)) && T[i - 2] ? T[i - 2].v : '');
function closeTok(p) { const o = T[p].v, c = PAIR[o]; let d = 0; for (let k = p; k < T.length; k++) { if (T[k].k !== 'op') continue; if (T[k].v === o) d++; else if (T[k].v === c && --d === 0) return k; } return T.length - 1; }
function openTok(q) { const c = T[q].v, o = c === ')' ? '(' : c === ']' ? '[' : c === '}' ? '{' : OPEN; let d = 0; for (let k = q; k >= 0; k--) { if (T[k].k !== 'op') continue; if (T[k].v === c) d++; else if (T[k].v === o && --d === 0) return k; } return 0; }
function splitArgs(p) { const q = closeTok(p), out = []; let s = p + 1, d = 0; for (let k = p + 1; k < q; k++) { if (T[k].k !== 'op') continue; const v = T[k].v; if (PAIR[v]) d++; else if (SHUT.has(v)) d--; else if (d === 0 && v === ',') { out.push([s, k]); s = k + 1; } } if (q > s) out.push([s, q]); out.q = q; return out; }
function chainFrom(k) { for (;;) { const y = T[k]; if (!y || y.k !== 'op') return k; if (y.v === '(' || y.v === '[' || y.v === OPEN) { k = closeTok(k) + 1; continue; } if (MEMBER.has(y.v) && T[k + 1] && (T[k + 1].k === 'id' || T[k + 1].k === 'var')) { k += 2; continue; } if (y.v === '!' && L === 'cs' && T[k + 1] && T[k + 1].v === '.') { k++; continue; } return k; } }
function operandEnd(k) { return T[k] && (T[k].v === '(' || T[k].v === '[') ? chainFrom(closeTok(k) + 1) : chainFrom(k + 1); }
function gen(p) { if (!T[p] || T[p].v !== '<' || L === 'php') return p; let d = 0; for (let k = p; k < T.length && k < p + 24; k++) { const v = T[k].v; if (v === '<') d++; else if (v === '>') { if (--d === 0) return k + 1; } else if (v === '>>') { d -= 2; if (d <= 0) return k + 1; } else if (/^[;{}()]$/.test(v)) return p; } return p; }
function at(defs, i) {
  const pv = prevV(i), mem = MEMBER.has(pv);
  for (const d of defs) {
    if (d.kind === 'f' && (mem || pv === 'function' || pv === 'new' || pv === 'func')) continue; if (d.kind === 'm' && !mem) continue; if (d.kind === 'n' && pv !== 'new') continue; if ((d.kind === 'a' || !d.kind) && mem && !(d.o && d.o.m)) continue; if (d.o && d.o.m && !mem) continue; if (d.o && d.o.recv && !d.o.recv.test(recvOf(i))) continue;
    d.re.lastIndex = J.pos[i]; const m = d.re.exec(J.s); if (!m) continue; const end = J.pos[i] + m[0].length; let e = i + 1; while (e < T.length && J.pos[e] < end) e++; if (J.pos[e] !== end) continue; return { d, end: e };
  }
  return null;
}
const fnScope = () => { for (let k = SC.length - 1; k >= 0; k--) if (SC[k].k === 'fn') return SC[k]; return SC[0]; };
const clsScope = () => { for (let k = SC.length - 1; k >= 0; k--) if (SC[k].k === 'cls') return SC[k]; return null; };
const outer = () => { for (let k = SC.length - 1; k >= 0; k--) if (SC[k].k !== 'blk') return SC[k]; return SC[0]; };
function mk(src, label, i) { return { src, label, steps: [{ file: F.rel, line: T[i].l, code: code(T[i].l), note: 'S:' + src }], clean: new Set(), conf: 2 }; }
function via(t, line, note) { const s = t.steps, last = s[s.length - 1]; if (s.length >= 10 || last && last.file === F.rel && last.line === line) return t; return Object.assign({}, t, { steps: s.concat([{ file: F.rel, line, code: code(line), note }]) }); }
function clean(t, cats) { if (!cats || !cats.length) return t; const c = new Set(t.clean); for (const x of cats) c.add(x); return Object.assign({}, t, { clean: c }); }
function cmp(i, e) { const p = prevV(i), n = T[e] ? T[e].v : ''; if (CMP.has(p) || CMP.has(n) && n !== '!' || n === '?' || n === 'instanceof') return true; const ar = L === 'php' ? /^(\+|-|\*|\/|%|\*\*)$/ : /^(-|\*|\/|%)$/; return ar.test(p) || ar.test(n); }
function cleanChain(a, e) { for (let k = a + 1; k < e; k++) if (MEMBER.has(T[k].v) && T[k + 1] && CLEANM.test(T[k + 1].v)) return true; return false; }
function callable(i) { const pv = prevV(i); if (!MEMBER.has(pv)) return true; const r = T[i - 2] ? T[i - 2].v : ''; return /^(\$this|this|self|static|parent|base)$/.test(r) || !COMMON.test(T[i].v); }
function addTo(map, k, v) { const l = map.get(k) || []; const key = JSON.stringify([v.idx, v.cat, v.sink, v.src ? v.src.label : '', v.steps ? v.steps.length : 0]); if (!l.some(x => x._k === key)) { v._k = key; l.push(v); } map.set(k, l); }

// az escape-elt érték idézőjelek nélkül áll az SQL-ben: ott az escape nem véd (id = $id → 1 or 1=1)
function bare(i) { const p = T[i - 1], q = T[i - 2]; return !!p && (!!p.bare || L === 'php' && p.v === '.' && !!q && q.k === 'str' && SQLTEXT.test(q.v) && q.v.split("'").length % 2 === 1); }
function unesc(t, i) { if (!t.clean.has('esc') || !bare(i)) return t; const c = new Set(t.clean); c.delete('sql'); c.delete('esc'); return Object.assign(via(t, T[i].l, 'idézőjel nélkül kerül az SQL-be, ott az escape nem véd'), { clean: c }); }
// ------------------------------------------------------------------ kifejezés: milyen külső adat van benne, és mitől tisztult már meg
function ev(a, b, S, dep) {
  const out = []; dep = dep || 0; if (dep > 6) return out;
  for (let i = a; i < b && out.length < 6; i++) {
    if (SKIP[i]) continue; const x = T[i];
    if (x.k === 'op') { if (x.v === '(' && T[i + 1] && T[i + 1].k === 'id' && CAST.test(T[i + 1].v) && T[i + 2] && T[i + 2].v === ')' && T[i + 3] && (T[i + 3].k !== 'op' || T[i + 3].v === '(')) i = operandEnd(i + 3) - 1; continue; }
    if (x.k !== 'id' && x.k !== 'var') continue;
    const sz = at(SAN[L], i);
    if (sz && T[sz.end] && T[sz.end].v === '(' && (!sz.d.o.recv || sz.d.o.recv.test(recvOf(i)))) { const q = closeTok(sz.end); if (!sz.d.o.need || sz.d.o.need.test(text(sz.end, q))) { if (sz.d.cats !== ALL) for (const t of ev(sz.end + 1, q, S, dep + 1)) out.push(clean(t, sz.d.cats)); i = chainFrom(q + 1) - 1; continue; } }
    const sk = at(SINK[L], i); if (sk && !sk.d.o.type && T[gen(sk.end)] && T[gen(sk.end)].v === '(' && (!sk.d.o.recv || sk.d.o.recv.test(recvOf(i)))) { const s0 = at(SRC[L], i); if (!s0) { i = chainFrom(closeTok(gen(sk.end)) + 1) - 1; continue; } }
    const s = at(SRC[L], i); if (s) { const e = chainFrom(s.end); if (!cleanChain(s.end - 1, e) && !cmp(i, e)) out.push(mk(s.d.src, text(i, e), i)); i = e - 1; continue; }
    if (!MEMBER.has(prevV(i))) {
      let key = x.v, e0 = i; if ((x.v === '$this' || x.v === 'this') && T[i + 1] && (T[i + 1].v === '->' || T[i + 1].v === '.') && T[i + 2]) { key = x.v + '.' + T[i + 2].v; e0 = i + 2; }
      const ts = S.get(key); if (ts) { const e = chainFrom(e0 + 1); if (!cleanChain(e0, e) && !cmp(i, e)) for (const t of ts) out.push(unesc(t, i)); i = e - 1; continue; }
    }
    if (x.k === 'id' && T[i + 1] && T[i + 1].v === '(' && prevV(i) !== 'new') {
      const r = RET.get(x.v); if (r && DEFS.get(x.v) === 1 && callable(i)) { const args = splitArgs(i + 1); for (const rr of r) { if (rr.src) out.push(via(rr.src, x.l, 'ezt adja vissza: ' + x.v + '()')); else { const ar = args[rr.idx]; if (ar) for (const t of ev(ar[0], ar[1], S, dep + 1)) out.push(via(clean(t, rr.clean), x.l, 'átmegy ezen: ' + x.v + '()')); } } i = chainFrom(args.q + 1) - 1; continue; }
    }
  }
  return out;
}

// ------------------------------------------------------------------ találat, összefoglaló
function emit(f) { const k = f.rule + '|' + f.file + '|' + f.line, o = OUT.get(k); if (!o || o.conf < f.conf) OUT.set(k, Object.assign({ srcNote: '', server: true, note: '', unknown: '', weakOnly: false }, f)); }
function hit(ts, cat, tok, sink, conf) {
  const step = { file: F.rel, line: tok.l, code: code(tok.l), note: 'ide kerül: ' + sink.replace(/\($/, '') + (/[)`]$/.test(sink) ? '' : '()') }; let t = null;
  for (const q of ts) { if (q.clean.has(cat)) continue; if (q.param != null) { const fn = outer(); if (fn.k === 'fn' && fn.name) addTo(SUM, fn.name, { idx: q.param, cat, sink, first: q.steps[0], pname: q.label, steps: q.steps.slice(1).concat([step]) }); } else if (!t) t = q; }
  if (t && EMIT) emit({ rule: RULE[cat], file: F.rel, line: tok.l, code: code(tok.l), src: t.src, label: t.label, conf: conf == null ? t.conf : Math.min(conf, t.conf), trace: t.steps.concat([step]), sink });
}
function call(i, S) {
  const name = T[i].v, sm = SUM.get(name); if (!sm || DEFS.get(name) !== 1 || !callable(i)) return; CALLED.add(name); const args = splitArgs(i + 1);
  for (const s of sm) { const ar = args[s.idx]; if (!ar) continue; for (const t0 of ev(ar[0], ar[1], S)) { if (t0.clean.has(s.cat)) continue; const t = via(t0, T[i].l, 'átadva ennek: ' + name + '()');
    if (t.param != null) { const fn = outer(); if (fn.k === 'fn' && fn.name && fn.name !== name) addTo(SUM, fn.name, { idx: t.param, cat: s.cat, sink: s.sink, first: t.steps[0], pname: t.label, steps: t.steps.slice(1).concat(s.steps) }); continue; }
    const last = s.steps[s.steps.length - 1]; if (EMIT) emit({ rule: RULE[s.cat], file: last.file, line: last.line, code: last.code, src: t.src, label: t.label, conf: 1, trace: t.steps.concat(s.steps), sink: s.sink }); break; } }
}
function ret(ts) { const fn = outer(); if (fn.k !== 'fn' || !fn.name) return; for (const t of ts) { if (t.param != null) addTo(RET, fn.name, { idx: t.param, clean: [...t.clean] }); else if (t.src === 'http' || t.src === 'cli') addTo(RET, fn.name, { src: t }); } }

// ------------------------------------------------------------------ utasítások
function sinks(a, b, S) {
  const fn = fnScope();
  for (let i = a; i < b; i++) {
    if (SKIP[i]) continue; const x = T[i];
    if (x.k === 'str' && x.shell) { if (T[i + 1] && T[i + 1].v === OPEN) hit(ev(i + 1, closeTok(i + 1) + 1, S), 'cmd', x, '`…`'); continue; }
    if (x.k !== 'id' && x.k !== 'var') continue;
    const m = at(SINK[L], i);
    if (m) {
      const d = m.d, o = d.o, p = gen(m.end), r = recvOf(i);
      const ok = (!o.recv || o.recv.test(r)) && (!o.type || fn.types.get(r) === o.type) && !(o.notAfter && T[i - 4] && T[i - 4].v === o.notAfter);
      if (ok && T[p] && (T[p].v === '(' || o.init && T[p].v === '{')) {
        const args = T[p].v === '(' ? splitArgs(p) : Object.assign([], { q: p - 1 }), q = args.q, all = args.length ? text(args[0][0], args[args.length - 1][1]) : '';
        if ((!o.need || o.need.test(all)) && !(o.unless && o.unless.test(all)) && (!o.first || args[0] && o.first.test(text(args[0][0], args[0][1])))) {
          let rs = d.arg === '*' ? args : d.arg === '1+' ? args.slice(1) : args[d.arg] ? [args[d.arg]] : [];
          if (o.composed && rs[0] && !/\+|[Ss]tring\.(?:Format|Concat)/.test(text(rs[0][0], rs[0][1]))) rs = [];
          if (o.sp === 'gocmd') { const as = /Context$/.test(text(i, m.end)) ? args.slice(1) : args; rs = !as[0] ? [] : ev(as[0][0], as[0][1], S).length ? [as[0]] : T[as[0][0]].k === 'str' && /^(\/bin\/)?(sh|bash|zsh|dash|cmd|cmd\.exe|powershell|pwsh)$/.test(T[as[0][0]].v) ? as.slice(1) : []; }
          const ts = []; for (const rr of rs) for (const t of ev(rr[0], rr[1], S)) ts.push(t);
          if (o.init) { const ib = T[q + 1] && T[q + 1].v === '{' ? q + 1 : T[p].v === '{' ? p : -1; if (ib >= 0) { const ie = closeTok(ib); if (o.init.test(text(ib, ie))) for (const t of ev(ib + 1, ie, S)) ts.push(t); } }
          hit(ts, d.cat, x, text(i, m.end));
        }
      }
    }
    if (x.k === 'id' && T[i + 1] && T[i + 1].v === '(' && prevV(i) !== 'new') call(i, S);
  }
}
function varIn(r) { if (!r) return null; for (let k = r[0]; k < r[1]; k++) { const y = T[k]; if ((y.k === 'var' || y.k === 'id') && !MEMBER.has(prevV(k)) && !(T[k + 1] && T[k + 1].v === '(')) { if ((y.v === '$this' || y.v === 'this') && T[k + 2]) return y.v + '.' + T[k + 2].v; return y.v; } } return null; }
function negated(i, q) { let s = i; while (MEMBER.has(prevV(s)) && s > 1) s -= 2; const n1 = T[q + 1] ? T[q + 1].v : '', n2 = T[q + 2] ? T[q + 2].v : ''; return prevV(s) === '!' || /^(==|===)$/.test(n1) && n2 === 'false' || /^(!=|!==)$/.test(n1) && n2 === 'true'; }
function guard(a, b, S) {
  const scoped = [], kill = (nm, perm) => { if (!nm) return; for (const k of [...S.keys()]) if (k === nm || k.startsWith(nm + '.')) { if (!perm) scoped.push([k, S.get(k)]); S.delete(k); } else if (S.get(k).every(t => t.thru && t.thru.includes(nm))) { if (!perm) scoped.push([k, S.get(k)]); S.delete(k); } };
  if (L === 'go') { const tx = text(a, b), m = /:=\w+\[(\w+)\]/.exec(tx); if (m) kill(m[1], /;!\w+$/.test(tx)); }
  for (let i = a; i < b; i++) {
    if (SKIP[i] || T[i].k === 'op' || T[i].k === 'str') continue; const m = at(VAL[L], i); if (!m) continue; const d = m.d, o = d.o;
    if (d.arg === 'recv') { const q = T[m.end] && T[m.end].v === '(' ? closeTok(m.end) : m.end - 1; kill(recvOf(i), negated(i, q)); continue; }
    const p = m.end; if (!T[p] || T[p].v !== '(') continue; const args = splitArgs(p), all = text(p, args.q);
    if (o.need && !o.need.test(all)) continue;
    if (o.anch != null) { const pt = args[o.anch] && T[args[o.anch][0]]; if (!pt || pt.k !== 'str' || !/^(.?\^|\^).*\$.?[a-z]*$/s.test(pt.v)) continue; }
    const ng = negated(i, args.q);
    if (d.arg === 'key') { const r = args[0]; if (r) for (let k = r[0]; k < r[1]; k++) if (T[k].v === '[') { kill(varIn([k + 1, closeTok(k)]), ng); break; } continue; }
    const lit = r => r && T[r[0]].k === 'str' && T[r[0]].v.includes('..');
    if (o.dotsRecv && lit(args[0])) { kill(recvOf(i), !ng); continue; }
    if (o.dots) { if (lit(args[1])) kill(varIn(args[0]), !ng); continue; }
    kill(varIn(args[d.arg]), ng);
  }
  // $x == 'jpg' || $x == 'png': a blokkban az érték csak a felsorolt állandók egyike lehet
  const eq = new Map(); let ors = 0; for (let i = a; i < b; i++) { if (T[i].v === '||' && T[i].k === 'op') ors++; if (T[i].k !== 'op' || !/^(===?|!==?)$/.test(T[i].v)) continue; const l = T[i - 1], r = T[i + 1], lit = r && (r.k === 'str' || r.k === 'num'); if (!lit || !l) continue; const nm = l.v === ')' ? varIn([openTok(i - 1), i]) : l.v === ']' ? null : varIn([i - 1, i]); if (nm && S.has(nm) && r.v !== '' && r.v !== '0') { const e = eq.get(nm) || { p: 0, n: 0 }; e[T[i].v[0] === '!' ? 'n' : 'p']++; eq.set(nm, e); } }
  for (const [nm, e] of eq) { if (e.p > ors && !e.n) kill(nm, false); else if (e.n && !e.p && !ors) kill(nm, true); }
  return scoped;
}
function each(a, b, S) {
  const p = a + 1; if (!T[p] || T[p].v !== '(') return; const q = closeTok(p); let sep = -1, d = 0;
  for (let k = p + 1; k < q; k++) { const v = T[k].v; if (T[k].k === 'op' && PAIR[v]) d++; else if (T[k].k === 'op' && SHUT.has(v)) d--; else if (d === 0 && (v === 'as' || v === 'in' && L === 'cs' || v === ':' && L === 'java')) { sep = k; break; } }
  if (sep < 0) return; const [ea, eb, na, nb] = L === 'php' ? [p + 1, sep, sep + 1, q] : [sep + 1, q, p + 1, sep]; const ts = ev(ea, eb, S); if (!ts.length) return;
  for (let k = na; k < nb; k++) if (T[k].k === 'var' || T[k].k === 'id' && k + 1 === nb) S.set(T[k].v, ts.map(t => via(t, T[k].l, 'bejárva: ' + T[k].v)));
}
function binds(a, b, S) {
  const t = text(a, b);
  if (L === 'go' && /(?:ShouldBind\w*|BindJSON|BindQuery|BindUri|Bind|BodyParser|Decode|Unmarshal)\(/.test(t)) { const ts = ev(a, b, S); if (ts.length) for (let j = a; j < b; j++) if (T[j].v === '&' && T[j + 1] && T[j + 1].k === 'id' && /^[(,]$/.test(prevV(j))) S.set(T[j + 1].v, ts.map(x => via(x, T[j].l, 'ide kerül: ' + T[j + 1].v))); }
  if (L === 'php') for (let j = a; j < b; j++) if (T[j].v === 'parse_str' && T[j + 1] && T[j + 1].v === '(') { const as = splitArgs(j + 1); if (as.length > 1) { const ts = ev(as[0][0], as[0][1], S), nm = varIn(as[1]); if (ts.length && nm) S.set(nm, ts.map(x => via(x, T[j].l, 'ide kerül: ' + nm))); } }
}
function assign(a, b, S) {
  const fn = fnScope(); let k = -1, d = 0;
  for (let j = a; j < b; j++) { if (SKIP[j] || T[j].k !== 'op') continue; const v = T[j].v; if (PAIR[v]) d++; else if (SHUT.has(v)) d--; else if (d === 0 && ASSIGN.has(v)) { k = j; break; } }
  for (let j = a; j < b; j++) if (T[j].v === 'out' && T[j].k === 'id') { let e = j + 1; if (T[e + 1] && T[e + 1].k === 'id') e++; if (T[e] && T[e].k === 'id') S.delete(T[e].v); }
  binds(a, b, S); if (k <= a) return;
  const op = T[k].v, rhs = ev(k + 1, b, S), rt = text(k + 1, b), names = [];
  if (L === 'go' || op === ':=') { for (let j = a; j < k; j++) if (T[j].k === 'id' && !/^(_|err|var|const)$/.test(T[j].v) && (j === a || /^(,|var)$/.test(prevV(j)))) names.push([T[j].v, false]); }
  else if (L === 'php') { const x = T[a]; if (x.k === 'var') { if (x.v === '$this' && T[a + 1] && T[a + 1].v === '->' && T[a + 2]) names.push(['$this.' + T[a + 2].v, false]); else names.push([x.v, !!(T[a + 1] && T[a + 1].v === '[')]); } else if (x.v === 'list' || x.v === '[') { for (let j = a; j < k; j++) if (T[j].k === 'var') names.push([T[j].v, true]); } }
  else { const l = T[k - 1]; if (l && l.k === 'id') { if (T[k - 2] && MEMBER.has(T[k - 2].v)) { names.push([text(a, k), false]); if (T[a].k === 'id' && T[a].v !== 'this') names.push([T[a].v, true]); } else names.push([l.v, false]); } else if (l && l.v === ']' && T[a].k === 'id') names.push([T[a].v, true]); }
  for (const [nm, weak0] of names) {
    const weak = weak0 || op !== '=' && op !== ':=', add = rhs.map(t => Object.assign({}, via(t, T[k].l, 'változóba kerül: ' + nm.replace(/^\$this\./, '$this->')), { thru: (t.thru || []).concat(nm) }));
    if (weak) { if (add.length) S.set(nm, (S.get(nm) || []).concat(add).slice(0, 4)); } else if (add.length) S.set(nm, add.slice(0, 4)); else S.delete(nm);
    if (rt.includes('newProcessStartInfo')) fn.types.set(nm, 'psi'); else if (/new(?:BinaryFormatter|SoapFormatter|LosFormatter|NetDataContractSerializer|ObjectStateFormatter)\b/.test(rt)) fn.types.set(nm, 'fmt');
  }
  if (L === 'cs') { const lt = text(a, k); if (/\.CommandText$/.test(lt)) hit(rhs, 'sql', T[k], 'CommandText'); const m = /^(\w+)\.(FileName|Arguments)$/.exec(lt); if (m && fn.types.get(m[1]) === 'psi') hit(rhs, 'cmd', T[k], 'ProcessStartInfo.' + m[2]); }
}
function restore(S, r) { if (r) for (const [k, v] of r) if (!S.has(k)) S.set(k, v); }
function stmt(a, b, hdr) {
  while (a < b && SKIP[a]) a++;
  while (a < b && T[a].k === 'id' && (T[a].v === 'case' || T[a].v === 'default')) { let j = a, d = 0; for (; j < b; j++) { if (T[j].k !== 'op') continue; if (PAIR[T[j].v]) d++; else if (SHUT.has(T[j].v)) d--; else if (d === 0 && T[j].v === ':') break; } if (j >= b) break; a = j + 1; }
  if (a >= b) return null; const S = fnScope().vars, x0 = T[a].v; let rest = null;
  if (x0 === 'if' || x0 === 'elseif' || x0 === 'while' || x0 === 'else' && T[a + 1] && T[a + 1].v === 'if') { const cp = x0 === 'else' ? a + 2 : a + 1; rest = L !== 'go' && T[cp] && T[cp].v === '(' ? guard(cp, closeTok(cp) + 1, S) : guard(a, b, S); }
  if (L === 'cs' || L === 'java') {   // kifejezés-törzsű metódus: X(string q) => …;
    let e = -1, d = 0; for (let j = a; j < b; j++) { if (T[j].k !== 'op') continue; const v = T[j].v; if (PAIR[v]) d++; else if (SHUT.has(v)) d--; else if (d === 0 && v === '=>') { e = j; break; } }
    if (e > a) { const info = cFn(a, e); if (info) { enter(info, a, e, 1); sinks(e + 1, b, fnScope().vars); ret(ev(e + 1, b, fnScope().vars)); SC.pop(); return null; } }
  }
  const tmp = [];   // Minimal API kifejezés-lambda: app.MapGet("/x", (string q) => …)
  if (L === 'cs' && /\.Map(?:Get|Post|Put|Delete|Patch|Methods)\(/.test(text(a, b))) for (let j = a; j < b; j++) if (T[j].v === '=>' && T[j - 1] && T[j - 1].v === ')' && !(T[j + 1] && T[j + 1].v === '{')) for (const p of params(openTok(j - 1))) if (httpParam(p, { route: true }, null) && !S.has(p.name)) { S.set(p.name, [mk('http', p.name, p.tok)]); tmp.push(p.name); }
  sinks(a, b, S);
  if (L === 'php' && (x0 === 'echo' || x0 === 'print')) hit(ev(a + 1, b, S), 'xss', T[a], x0 + ' ');
  if (L === 'php' && /^(include|require)(_once)?$/.test(x0)) hit(ev(a + 1, b, S), 'include', T[a], x0 + ' ');
  if (x0 === 'return') { const r = ev(a + 1, b, S); ret(r); if (L === 'java' && T[a + 1] && T[a + 1].k === 'str' && /^redirect:/.test(T[a + 1].v)) hit(r, 'redirect', T[a], '"redirect:"'); }
  if (x0 === 'foreach' || x0 === 'for') each(a, b, S);
  assign(a, b, S);
  for (const n of tmp) S.delete(n);
  if (hdr) return rest; restore(S, rest); return null;
}

// ------------------------------------------------------------------ blokkfejek: osztály, függvény, lambda
function params(p) {
  const q = closeTok(p), out = []; let s = p + 1, d = 0;
  for (let k = p + 1; k <= q; k++) { const v = T[k].v, op = T[k].k === 'op'; if (k < q && op && (PAIR[v] || v === '<')) { d++; continue; } if (k < q && op && (SHUT.has(v) || v === '>')) { d--; continue; } if (k < q && op && v === '>>') { d -= 2; continue; } if (k === q || d === 0 && op && v === ',') { if (k > s) { const pr = param(s, k); if (pr) out.push(pr); } s = k + 1; } }
  return out;
}
function param(a, b) {
  let e = b; for (let k = a; k < b; k++) if (T[k].v === '=' && T[k].k === 'op') { e = k; break; }
  let attrs = '', k = a; while (k < e && T[k].k === 'op' && (T[k].v === '[' || T[k].v === '@' || T[k].v === '#')) { if (T[k].v !== '@') { const q = closeTok(T[k].v === '#' ? k + 1 : k); attrs += text(k, q + 1); k = q + 1; } else { let j = k + 2; while (j + 1 < e && T[j].v === '.') j += 2; if (T[j] && T[j].v === '(') j = closeTok(j) + 1; attrs += text(k, j); k = j; } }
  while (k < e && /^(this|ref|out|in|params|final|readonly|scoped)$/.test(T[k].v)) k++;
  let ni = -1; if (L === 'php') { for (let j = k; j < e; j++) if (T[j].k === 'var') { ni = j; break; } } else if (L === 'go') { if (T[k] && T[k].k === 'id') ni = k; } else { for (let j = e - 1; j >= k; j--) if (T[j].k === 'id') { ni = j; break; } }
  if (ni < 0) return null; const type = L === 'go' ? text(ni + 1, e) : text(k, ni).replace(/^(public|private|protected|readonly)/, ''); return { name: T[ni].v, type, attrs, tok: ni };
}
function httpParam(p, info, cls) {
  const ty = p.type.replace(/\?$/, ''), at = p.attrs;
  if (L === 'cs') { if (/FromServices|FromKeyedServices/.test(at)) return false; if (NUMT.test(ty)) return false; if (/From(?:Query|Body|Route|Form|Header)/.test(at)) return true; if (!(info.route || cls && cls.ctl && info.pub && !/NonAction/.test(info.pre || ''))) return false; if (/^I[A-Z]/.test(ty) && !/^IForm/.test(ty)) return false; return !/^(HttpContext|HttpRequest|HttpResponse|ClaimsPrincipal|CancellationToken|LinkGenerator)$/.test(ty) && !/(?:Context|Db|Service|Repository|Factory|Options|Logger|Configuration|Environment|Manager|Client)$/.test(ty); }
  if (L === 'java') { if (NUMT.test(ty)) return false; if (/@(?:RequestParam|PathVariable|RequestBody|RequestHeader|CookieValue|ModelAttribute|MatrixVariable|RequestPart|QueryParam|PathParam|FormParam|HeaderParam|BeanParam)/.test(at)) return true; return !!(cls && cls.ctl && /@(?:Get|Post|Put|Delete|Patch|Request)Mapping/.test(info.pre || '') && /^(String|String\[\]|List<String>|Optional<String>)$/.test(ty)); }
  if (L === 'php') { if (info.route && p.name === '$args') return true; if (!(info.route || cls && cls.ctl && info.pub && info.name !== '__construct')) return false; return /^(|string|array|mixed|\?string)$/.test(ty) && !/^\$(request|req|response|res|next|app|container)$/.test(p.name); }
  return false;
}
function phpFn(a, b) {
  let f = -1; for (let j = b - 1; j >= a; j--) if (T[j].k === 'id' && (T[j].v === 'function' || T[j].v === 'fn') && !MEMBER.has(prevV(j))) { f = j; break; } if (f < 0) return null;
  let j = f + 1; if (T[j] && T[j].v === '&') j++; let name = ''; if (T[j] && T[j].k === 'id') { name = T[j].v; j++; } if (!T[j] || T[j].v !== '(') return null;
  const q = closeTok(j), uses = []; if (T[q + 1] && T[q + 1].v === 'use' && T[q + 2] && T[q + 2].v === '(') { const uq = closeTok(q + 2); for (let k = q + 3; k < uq; k++) if (T[k].k === 'var') uses.push(T[k].v); }
  const pre = text(a, f); return { k: 'fn', name, ps: params(j), pub: !/private|protected/.test(pre), pre, closure: !name, uses, own: T[f].v === 'function', route: /Route::(?:get|post|put|patch|delete|any|match|options)\(|\$(?:app|router|group|r)->(?:get|post|put|patch|delete|map|any)\(/.test(pre) };
}
function goFn(a, b) {
  let f = -1; for (let j = b - 1; j >= a; j--) if (T[j].v === 'func' && T[j].k === 'id') { f = j; break; } if (f < 0) return null;
  let j = f + 1; if (T[j] && T[j].v === '(') { const c = closeTok(j); if (T[c + 1] && T[c + 1].k === 'id' && T[c + 2] && T[c + 2].v === '(') j = c + 1; }
  let name = ''; if (T[j] && T[j].k === 'id') { name = T[j].v; j++; } if (!T[j] || T[j].v !== '(') return null; return { k: 'fn', name, ps: params(j), closure: !name };
}
function cFn(a, b) {
  let k = b - 1; while (k >= a && T[k].v !== ')') { if (!(T[k].k === 'id' || /^(\.|,|<|>|\?|\[|\]|:|>>)$/.test(T[k].v))) return null; k--; } if (k < a) return null;
  let p = openTok(k); if (T[p - 1] && /^(base|this)$/.test(T[p - 1].v) && T[p - 2] && T[p - 2].v === ':') { k = p - 3; if (!T[k] || T[k].v !== ')') return null; p = openTok(k); }
  let ni = p - 1; if (T[ni] && T[ni].v === '>') { let d = 0; for (; ni >= a; ni--) { if (T[ni].v === '>') d++; else if (T[ni].v === '<' && --d === 0) break; } ni--; }
  const nm = T[ni]; if (!nm || ni < a || nm.k !== 'id' || KW.test(nm.v)) return null; const pv = T[ni - 1];
  if (ni - 1 >= a && pv && (MEMBER.has(pv.v) || !(pv.k === 'id' || /^(>|\]|\?|>>)$/.test(pv.v)) || pv.v === 'new' || pv.v === 'return')) return null;
  const pre = text(a, ni); return { k: 'fn', name: nm.v, ps: params(p), pub: /public/.test(pre), pre };
}
function lambda(a, b) {
  const lp = T[b - 1]; if (!lp || lp.v !== '=>' && lp.v !== '->') return null; let ps = []; const j = b - 2;
  if (T[j] && T[j].v === ')') ps = params(openTok(j)); else if (T[j] && T[j].k === 'id') ps = [{ name: T[j].v, type: '', attrs: '', tok: j }];
  return { k: 'fn', name: '', ps, closure: true, route: L === 'cs' && /\.Map(?:Get|Post|Put|Delete|Patch|Methods|Fallback)\(/.test(text(a, b)) };
}
function header(a, b) {
  while (a < b && SKIP[a]) a++;
  for (let j = a; j < b; j++) if (T[j].k === 'id' && /^(class|record|struct|interface|trait|enum)$/.test(T[j].v) && T[j + 1] && T[j + 1].k === 'id' && !MEMBER.has(prevV(j))) { const name = T[j + 1].v, rest = text(j + 2, b), pre = text(a, j); return { k: 'cls', name, ctl: /Controller$/.test(name) || /(?:^|[:,]|extends)(?:Controller|ControllerBase|ApiController|PageModel|AbstractController|BaseController)\b/.test(rest) || /@(?:Rest)?Controller(?:\(|@|public|final|abstract|class|$)|\[(?:ApiController|Controller)\b/.test(pre) }; }
  if (L === 'php') return phpFn(a, b) || { k: 'ctl' };
  if (L === 'go') return goFn(a, b) || { k: 'ctl' };
  return cFn(a, b) || lambda(a, b) || { k: 'ctl' };
}
function enter(info, a, b, depth) {
  if (info.k === 'cls') { SC.push({ k: 'cls', ctl: info.ctl, name: info.name }); return; }
  if (info.k === 'fn') {
    const par = fnScope(), cls = clsScope(), o = outer(), closure = info.closure || o.k === 'fn' && !o.top, vars = closure && !info.own ? new Map(par.vars) : new Map(), name = closure && !info.name ? '' : info.name || '';
    if (info.uses) for (const u of info.uses) { const t = par.vars.get(u); if (t) vars.set(u, t); }
    if (name) { if (PASS === 0) DEFS.set(name, (DEFS.get(name) || 0) + 1); if (!RET.has(name)) RET.set(name, []); }
    info.ps.forEach((p, k) => { if (httpParam(p, info, cls)) vars.set(p.name, [mk('http', p.name, p.tok)]); else if (name && !NUMT.test(p.type.replace(/^\?|\?$/g, ''))) vars.set(p.name, [Object.assign(mk('param', p.name, p.tok), { param: k })]); else vars.delete(p.name); });
    SC.push({ k: 'fn', name, vars, types: new Map() }); return;
  }
  SC.push({ k: 'blk', rest: depth ? null : stmt(a, b, true) });
}
function exprBrace(i, st, depth) {
  const p = prevV(i); if (p === '=>' || p === '->' || L === 'php') return false;
  if (L === 'go') { for (let k = i - 1; k >= st; k--) { if (T[k].v === 'func') return false; if (T[k].v === '{' || T[k].v === ';') break; } return !(depth === 0 && T[st] && /^(if|for|switch|select|else|func|type|go|defer|case|default)$/.test(T[st].v)); }
  if (/^(=|,|\(|return|\[|\?|:|\?\?)$/.test(p)) return true;
  let k = i - 1; if (T[k] && T[k].v === ')') k = openTok(k) - 1; while (k >= st && T[k] && (T[k].k === 'id' && T[k].v !== 'new' || /^(\.|<|>|,|\[|\]|\?|::|>>)$/.test(T[k].v))) k--;
  return !!T[k] && T[k].v === 'new';
}
function runFile(f, emitOn) {
  F = f; T = f.T; J = f.J; L = f.lang; EMIT = emitOn; SKIP = new Uint8Array(T.length + 1); MEMBER = new Set(L === 'php' ? ['->', '?->', '::'] : L === 'java' ? ['.', '::'] : L === 'go' ? ['.'] : ['.', '?.', '::', '->']);
  SC = [{ k: 'fn', name: '', vars: new Map(), types: new Map(), top: true }]; const bs = []; let st = 0, depth = 0;
  for (let i = 0; i < T.length; i++) {
    const x = T[i]; if (x.k !== 'op') continue; const v = x.v;
    if (v === '(' || v === '[' || v === OPEN) depth++;
    else if (v === ')' || v === ']' || v === CLOSE) { if (depth > 0) depth--; }
    else if (v === '{') { if (exprBrace(i, st, depth)) { bs.push('e'); depth++; continue; } const info = header(st, i); bs.push({ open: i, st, depth }); enter(info, st, i, depth); st = i + 1; depth = 0; }
    else if (v === '}') { const b = bs.pop(); if (b === 'e') { if (depth > 0) depth--; continue; } stmt(st, i); if (b) { const sc = SC.pop(); if (sc.rest) restore(fnScope().vars, sc.rest); for (let k = b.open; k <= i; k++) SKIP[k] = 1; if (b.depth > 0) { st = b.st; depth = b.depth; } else { st = i + 1; depth = 0; } } else { st = i + 1; depth = 0; } }
    else if (v === ';' && depth === 0) { stmt(st, i); st = i + 1; }
  }
  stmt(st, T.length);
}
// Szöveges paraméter jut el a veszélyes hívásig, de a hívót nem lehet követni (nem egyedi név vagy külső hívó): csak gyanú.
function suspects() {
  for (const [name, l] of SUM) { if (CALLED.has(name)) continue; for (const x of l) { if (!GRAVE.has(x.cat) || !x.first) continue; const last = x.steps[x.steps.length - 1]; if (x.cat === 'cmd' && /\.(cs|java|go)$/.test(last.file) && !/\b(cmd|powershell|pwsh|bash|sh)\b|"\/c\b/i.test(last.code)) continue; /* parancsértelmező nélkül csak programindítás */ const k = RULE[x.cat] + '|' + last.file + '|' + last.line; if (OUT.has(k)) continue; emit({ rule: RULE[x.cat], file: last.file, line: last.line, code: last.code, src: '', label: x.pname, conf: 0, trace: [Object.assign({}, x.first, { note: 'a függvény paramétere: ' + x.pname })].concat(x.steps), sink: x.sink, unknown: 'a(z) ' + name + '() hívóját nem lehet egyértelműen megtalálni' }); } }
}
function main(inp) {
  const files = [], maxMs = inp.maxMs || 90000; let failed = 0, truncated = false;
  for (const f of inp.files || []) { const m = /\.[^./]+$/.exec(f.rel), lang = m && LANG[m[0].toLowerCase()]; if (!lang) continue; try { const T = lex(f.text, lang); files.push({ rel: f.rel, lang, T, J: join(T), lines: f.text.split(/\r?\n/) }); } catch (e) { failed++; } }
  for (PASS = 0; PASS < 3 && !truncated; PASS++) for (const f of files) { if (Date.now() - T0 > maxMs) { truncated = true; break; } try { runFile(f, PASS === 2); } catch (e) { if (PASS === 2) failed++; } }
  suspects(); return { findings: [...OUT.values()], files: files.map(f => f.rel), failed, truncated, ms: Date.now() - T0 };
}

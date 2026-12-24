// Auri véleménye: OpenAI-formájú kiszolgáló kérdezése a találatokról, szavazással és idézet-ellenőrzéssel. Magától soha nem indul.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Mantis.Core
{
    /// <summary>A modell válasza egy találatról. Verdict: real, false, unsure; üres, ha nem sikerült megkérdezni (ilyenkor a Reason az ok).</summary>
    public class Opinion
    {
        public string Verdict = "", Reason = "", Fix = "", Evidence = "", Model = ""; public int Votes = 1; /// <summary>Gyengébb tartalékmodell is válaszolt.</summary>
        public bool Weak; public DateTime At = DateTime.Now;
        public bool Has { get { return Verdict.Length > 0; } }
        public string Label { get { return Verdict == "real" ? "Auri szerint valódi hiba" : Verdict == "false" ? "Auri szerint nem hiba" : "Auri nem tudja eldönteni"; } }
        public string Short { get { return Verdict == "real" ? "valódi" : Verdict == "false" ? "nem hiba" : "bizonytalan"; } }
        public Dictionary<string, object> ToMap() { return new Dictionary<string, object> { { "verdict", Verdict }, { "reason", Reason }, { "fix", Fix }, { "evidence", Evidence }, { "model", Model }, { "votes", Votes }, { "weak", Weak }, { "at", At.ToString("s") } }; }
        public static Opinion From(object o) { int n; DateTime t; Opinion p = new Opinion { Verdict = Json.Str(o, "verdict"), Reason = Json.Str(o, "reason"), Fix = Json.Str(o, "fix"), Evidence = Json.Str(o, "evidence"), Model = Json.Str(o, "model"), Weak = Json.Str(o, "weak") == "True" }; if (int.TryParse(Json.Str(o, "votes"), out n)) p.Votes = n; if (DateTime.TryParse(Json.Str(o, "at"), out t)) p.At = t; return p; }
    }

    /// <summary>A már megkapott válaszok a kérdés lenyomatával: ugyanarra a kódra nem kérdezünk rá újra.</summary>
    public class AiCache
    {
        const int Max = 5000; readonly string file; Dictionary<string, object> d;
        public AiCache(string f) { file = f; try { d = File.Exists(f) ? Json.Obj(File.ReadAllText(f)) : null; } catch { } if (d == null) d = new Dictionary<string, object>(); }
        public Opinion Get(string hash) { lock (d) { object o; if (!d.TryGetValue(hash, out o)) return null; Opinion p = Opinion.From(o); return p.Has ? p : null; } }
        public void Put(string hash, Opinion o) { lock (d) d[hash] = o.ToMap(); }
        public void Save() { lock (d) { if (d.Count > Max) { List<string> k = new List<string>(d.Keys); k.Sort(delegate (string a, string b) { return string.CompareOrdinal(Json.Str(d[a], "at"), Json.Str(d[b], "at")); }); for (int i = 0; i < k.Count - Max; i++) d.Remove(k[i]); } try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file + ".uj", Json.Write(d), new UTF8Encoding(false)); File.Delete(file); File.Move(file + ".uj", file); } catch { } } }
    }

    /// <summary>Stop: a többi találatot sincs értelme megkérdezni (rossz kulcs, elfogyott keret, nincs hálózat).</summary>
    public class AiError : Exception { public bool Stop; public AiError(string m, bool stop) : base(m) { Stop = stop; } }

    public class AiClient
    {
        public const string DefaultUrl = "https://aurigpt.vercel.app/api/v1"; const int MaxTokens = 2048, MinuteTokens = 6500, MinuteCalls = 9;
        readonly string url, key; readonly bool local; string model = ""; bool scan, fast; int perMinute; volatile bool stop; readonly List<HttpWebRequest> open = new List<HttpWebRequest>(); readonly List<KeyValuePair<DateTime, int>> used = new List<KeyValuePair<DateTime, int>>();
        /// <summary>Állapotszöveg a felületnek (várakozás, hányadik találat).</summary>
        public Action<string> Say; public int Sent; /// <summary>A kulcs mai maradék kerete; −1, ha a kiszolgáló nem közli.</summary>
        public int Left = -1; public string Model { get { return model; } }
        public AiClient(string u, string k) { url = u.Trim().TrimEnd('/'); key = (k ?? "").Trim(); string bad = BadUrl(url); if (bad.Length > 0) throw new AiError(bad, true); local = IsLocal(url); }
        public void Cancel() { stop = true; lock (open) foreach (HttpWebRequest q in open) try { q.Abort(); } catch { } }

        public static bool IsLocal(string u) { Uri x; return Uri.TryCreate(u.Trim(), UriKind.Absolute, out x) && x.IsLoopback; }
        /// <summary>A kulcs és a kód csak titkosítva mehet ki; titkosítás nélkül legfeljebb a saját gépre.</summary>
        public static string BadUrl(string u) { Uri x; if (!Uri.TryCreate((u ?? "").Trim(), UriKind.Absolute, out x) || x.Scheme != "https" && x.Scheme != "http") return "Ez nem webcím: " + u; return x.Scheme == "http" && !x.IsLoopback ? "Csak https:// cím adható meg; http:// legfeljebb a saját gépeden futó kiszolgálóhoz." : x.UserInfo.Length > 0 || x.Query.Length > 0 ? "A címben nem lehet jelszó vagy „?”." : ""; }

        // ------------------------------------------------------------------ hálózat
        class Reply { public int Status, Wait = -1; public object Body; public string Model = ""; }
        Reply Send(string verb, string path, string body)
        {
            if (stop) throw new Cancelled(); HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url + path); q.Method = verb; q.Timeout = q.ReadWriteTimeout = 90000; q.AllowAutoRedirect = false; /* a kulcs nem mehet át más címre */ q.UserAgent = "mantis"; q.Accept = "application/json"; q.ServicePoint.Expect100Continue = false; if (key.Length > 0) q.Headers["Authorization"] = "Bearer " + key; lock (open) open.Add(q);
            try
            {
                if (body != null) { byte[] b = Encoding.UTF8.GetBytes(body); q.ContentType = "application/json"; q.ContentLength = b.Length; using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); } HttpWebResponse a; try { a = (HttpWebResponse)q.GetResponse(); } catch (WebException ex) { a = ex.Response as HttpWebResponse; if (a == null) throw; }
                using (a) { Reply r = new Reply { Status = (int)a.StatusCode, Model = a.Headers["X-Auri-Model"] ?? "" }; int n; if (int.TryParse(a.Headers["Retry-After"], out n)) r.Wait = n; if (int.TryParse(a.Headers["X-RateLimit-Remaining-Day"], out n)) Left = n; if (int.TryParse(a.Headers["X-RateLimit-Limit-Minute"], out n)) perMinute = n; using (StreamReader sr = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) { char[] c = new char[400000]; int len = sr.ReadBlock(c, 0, c.Length); r.Body = Json.Obj(new string(c, 0, len)); } return r; }
            }
            catch (WebException ex) { if (stop) throw new Cancelled(); throw new AiError("Auri nem érhető el: " + ex.Message, true); }
            catch (IOException ex) { if (stop) throw new Cancelled(); throw new AiError("Megszakadt a kapcsolat Aurival: " + ex.Message, true); }
            finally { lock (open) open.Remove(q); }
        }
        void Pause(double sec, string why) { DateTime end = DateTime.Now.AddSeconds(sec); while (DateTime.Now < end) { if (stop) throw new Cancelled(); if (Say != null) Say(why + " (" + Math.Ceiling((end - DateTime.Now).TotalSeconds) + " mp)"); Thread.Sleep(200); } }
        /// <summary>Az ingyenes keret percenként kb. 8000 token: lassítunk, különben gyengébb modell válaszolna, vagy semmi.</summary>
        void Pace(int chars)
        {
            if (fast || local) return; int need = chars / 3 + 700; while (true) { double wait = 0; lock (used) { used.RemoveAll(delegate (KeyValuePair<DateTime, int> x) { return (DateTime.Now - x.Key).TotalSeconds > 61; }); int sum = 0; foreach (KeyValuePair<DateTime, int> x in used) sum += x.Value; if (used.Count > 0 && (sum + need > MinuteTokens || used.Count >= MinuteCalls)) wait = 61 - (DateTime.Now - used[0].Key).TotalSeconds; } if (wait <= 0) return; Pause(Math.Max(0.5, wait), "Várok Auri percenkénti keretére"); }
        }
        static AiError Refused(Reply p) { string code = Json.Str(p.Body, "error", "code"); return p.Status == 401 || p.Status == 403 ? new AiError("Auri nem fogadta el a kulcsot. Kérj újat az AuriGPT oldalán, és add meg a beállításnál.", true) : code == "daily_limit" ? new AiError("Elfogyott a kulcs mai kerete. Éjfélkor (UTC) indul újra.", true) : p.Status >= 300 && p.Status < 400 ? new AiError("A megadott cím átirányít, a kulcsot nem küldöm tovább.", true) : p.Status == 413 ? new AiError("A kódrészlet túl hosszú Aurinak.", false) : p.Status == 429 || p.Status == 503 ? new AiError("Auri most nem tud válaszolni, elfogyhatott a közös kerete. Próbáld később.", true) : new AiError("Auri hibát jelzett (" + p.Status + "). " + Clean(Json.Str(p.Body, "error", "message"), 200), true); }

        /// <summary>Kulcs és modell ellenőrzése. Nem fogyaszt a napi keretből.</summary>
        public void Connect()
        {
            Reply p = Send("GET", "/models", null); if (p.Status != 200) throw Refused(p); List<string> ids = new List<string>(); foreach (object o in Json.List(p.Body, "data")) ids.Add(Json.Str(o, "id")); if (ids.Count == 0) throw new AiError("Ezen a címen nem találok nyelvi modellt.", true);
            scan = ids.Contains("auri-scan"); model = scan ? "auri-scan" : ids.Contains("auri") ? "auri" : ids[0]; fast = scan && perMinute > 20; /* kis keretű kulcsnál a párhuzamos kérés csak a napi keretet égetné */
        }

        // ------------------------------------------------------------------ egy kérdés
        static object Schema() { Dictionary<string, object> s = new Dictionary<string, object> { { "type", "string" } }; return new Dictionary<string, object> { { "type", "json_schema" }, { "json_schema", new Dictionary<string, object> { { "name", "verdict" }, { "strict", true }, { "schema", new Dictionary<string, object> { { "type", "object" }, { "additionalProperties", false }, { "required", new string[] { "verdict", "evidence", "reason", "fix" } }, { "properties", new Dictionary<string, object> { { "verdict", new Dictionary<string, object> { { "type", "string" }, { "enum", new string[] { "real", "false", "unsure" } } } }, { "evidence", s }, { "reason", s }, { "fix", s } } } } } } } }; }
        Opinion Once(AiQuestion q, int seed)
        {
            for (int bad = 0, busy = 0; ;)
            {
                Pace(q.Text.Length + AiQuestion.System.Length); Dictionary<string, object> b = new Dictionary<string, object> { { "model", model }, { "temperature", 0 }, { "seed", seed }, { "max_tokens", MaxTokens }, { "messages", new object[] { new Dictionary<string, object> { { "role", "system" }, { "content", AiQuestion.System } }, new Dictionary<string, object> { { "role", "user" }, { "content", q.Text } } } } }; if (scan) { b["response_format"] = Schema(); b["reasoning_effort"] = "medium"; }
                Interlocked.Increment(ref Sent); DateTime at = DateTime.Now; Reply p = Send("POST", "/chat/completions", Json.Write(b)); int tok; if (!int.TryParse(Json.Str(p.Body, "usage", "total_tokens"), out tok)) tok = q.Text.Length / 3; lock (used) used.Add(new KeyValuePair<DateTime, int>(at, tok));
                if (Json.Str(p.Body, "error", "code") == "invalid_model_output") throw new AiError("Auri válasza nem volt értelmezhető.", false); /* a kiszolgáló már újrapróbálta */ if (p.Status != 200) { int w = p.Wait >= 0 ? p.Wait : local ? 1 : 25; if ((p.Status == 429 || p.Status >= 500) && Json.Str(p.Body, "error", "code") != "daily_limit" && w <= 90 && busy++ < (p.Status == 429 ? 3 : 1)) { Pause(w, "Auri foglalt, várok"); continue; } throw Refused(p); }
                List<object> c = Json.List(p.Body, "choices"); Opinion o = c.Count > 0 ? Parse(Json.Str(c[0], "message", "content"), q) : null; if (o == null) { if (bad++ < 1) { seed += 100; continue; } throw new AiError("Auri válasza nem volt értelmezhető.", false); }
                string m = Regex.Replace(p.Model.Length > 0 ? p.Model : model, @"[^\w.:/\-]", ""); o.Model = Util.Trunc(m.Substring(m.LastIndexOf('/') + 1), 60); o.Weak = !scan && Regex.IsMatch(o.Model, @"(?i)\b(20b|e2b|lite|mini|nano|gemma\w*)\b"); if (o.Weak && o.Verdict == "false") o.Verdict = "unsure"; return o;
            }
        }
        /// <summary>null, ha a válasz nem a kért JSON. Ha az idézet nincs benne az elküldött kódban, az állítás nem számít.</summary>
        static Opinion Parse(string t, AiQuestion q)
        {
            object j = Json.Obj(t); if (j == null) { int a = t.IndexOf('{'), z = t.LastIndexOf('}'); j = a >= 0 && z > a ? Json.Obj(t.Substring(a, z - a + 1)) : null; } string v = Json.Str(j, "verdict").Trim().ToLowerInvariant(); if (v != "real" && v != "false" && v != "unsure") return null;
            Opinion o = new Opinion { Verdict = v, Reason = Clean(Json.Str(j, "reason"), 400), Fix = Clean(Json.Str(j, "fix"), 400), Evidence = Clean(Json.Str(j, "evidence"), 300) }; if (v != "unsure" && !Quoted(Json.Str(j, "evidence"), q)) { o.Verdict = "unsure"; o.Evidence = ""; } return o;
        }
        static string Squash(string s) { return Regex.Replace(s, @"\s+", ""); }
        static bool Quoted(string e, AiQuestion q) { string all = Squash(q.Code), x = Squash(e).Trim('`', '…'); if (x.Length < 4) return false; if (all.Contains(x) || x.Length > 6 && all.Contains(x.Substring(1, x.Length - 2))) return true; string[] p = Regex.Split(x, @"…|\.\.\."); foreach (string y in p) if (y.Length > 0 && !all.Contains(y)) return false; return p.Length > 1 && x.Length >= 12; }
        /// <summary>A modelltől jövő szöveg: egy sor, vezérlő- és irányváltó karakterek nélkül.</summary>
        static string Clean(string s, int max) { return Util.Trunc(Regex.Replace(Regex.Replace(s ?? "", "[\u200B-\u200F\u202A-\u202E\u2066-\u2069\uFEFF]", ""), @"[\s\p{Cc}]+", " ").Trim(), max); }

        /// <summary>„Valódi” elsőre elég; a „nem hiba” és a „bizonytalan” választ még kétszer megkérdezzük. „Nem hiba” csak akkor marad, ha legalább ketten mondják, és senki sem mond ellent.</summary>
        public Opinion Judge(AiQuestion q)
        {
            List<Opinion> l = new List<Opinion>(); l.Add(Once(q, 7)); if (l[0].Verdict != "real") { l.Add(Once(q, 8)); if (!(l[0].Verdict == "unsure" && l[1].Verdict == "unsure")) l.Add(Once(q, 9)); }
            Func<string, int> n = delegate (string v) { return l.FindAll(delegate (Opinion o) { return o.Verdict == v; }).Count; }; string end = l.Count == 1 || n("real") >= 2 ? "real" : n("false") >= 2 && n("real") == 0 ? "false" : "unsure";
            Opinion r = l.Find(delegate (Opinion o) { return o.Verdict == end; }) ?? new Opinion { Model = l[0].Model, Reason = "Többször megkérdezve mást-mást válaszolt." }; r.Verdict = end; r.Votes = l.Count; r.Weak = l.Exists(delegate (Opinion o) { return o.Weak; }); return r;
        }

        // ------------------------------------------------------------------ több találat
        /// <summary>A gyorstárból ismert vélemények beírása, hálózat nélkül. Visszaadja a még nem ismert kérdéseket.</summary>
        public static List<KeyValuePair<Finding, AiQuestion>> Recall(ScanReport r, List<Finding> l, AiCache cache, bool again, Action<Finding> done)
        {
            Redactor red = new Redactor(r); List<KeyValuePair<Finding, AiQuestion>> left = new List<KeyValuePair<Finding, AiQuestion>>(); foreach (Finding f in l) { AiQuestion q = AiQuestion.Build(r, f, red, 7000); Opinion o = q.Why.Length > 0 || again || cache == null ? null : cache.Get(q.Hash); if (o != null) f.Ai = o; else if (q.Why.Length > 0) { if (AiQuestion.WhyNot(f).Length == 0) f.Ai = new Opinion { Reason = q.Why }; } else { left.Add(new KeyValuePair<Finding, AiQuestion>(f, q)); continue; } if (done != null) done(f); } return left;
        }
        /// <summary>Megkérdezi a találatokat, mindegyiket külön. Visszatérés: üres, ha végigért; különben az ok, amiért megállt.</summary>
        public string Run(ScanReport r, List<Finding> l, AiCache cache, bool again, Action<Finding> done)
        {
            Queue<KeyValuePair<Finding, AiQuestion>> todo = new Queue<KeyValuePair<Finding, AiQuestion>>(Recall(r, l, cache, again, done)); string end = ""; if (todo.Count == 0) return "";
            try { if (model.Length == 0) Connect(); } catch (Cancelled) { return "Megszakítva."; } catch (AiError ex) { return ex.Message; } catch (Exception ex) { return "Auri nem érhető el: " + ex.Message; }
            ThreadStart work = delegate
            {
                while (true)
                {
                    KeyValuePair<Finding, AiQuestion> x; lock (todo) { if (end.Length > 0 || todo.Count == 0) return; x = todo.Dequeue(); }
                    try { Opinion o = Judge(x.Value); x.Key.Ai = o; if (cache != null) cache.Put(x.Value.Hash, o); }
                    catch (Cancelled) { lock (todo) end = "Megszakítva."; return; }
                    catch (AiError ex) { if (ex.Stop) { lock (todo) if (end.Length == 0) end = ex.Message; return; } if (x.Key.Ai == null || !x.Key.Ai.Has) x.Key.Ai = new Opinion { Reason = ex.Message }; }
                    catch (Exception ex) { lock (todo) if (end.Length == 0) end = "Váratlan hiba Auri kérdezésekor: " + ex.Message; return; }
                    if (done != null) done(x.Key);
                }
            };
            List<Thread> ts = new List<Thread>(); for (int i = 1; i < (fast ? Math.Min(6, todo.Count) : 1); i++) { Thread t = new Thread(work) { IsBackground = true }; ts.Add(t); t.Start(); } work(); foreach (Thread t in ts) t.Join(); if (cache != null) cache.Save(); return end;
        }
    }
}

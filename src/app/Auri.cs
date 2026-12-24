// Auri véleménye a felületen: be- és kikapcsolás, kulcs, a kérdezés háttérszálon. Alapból ki van kapcsolva; kód csak a felhasználó kattintására megy ki.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Mantis.Core;

namespace Mantis.App
{
    class AuriHost
    {
        readonly Session s; readonly string file, cacheFile; AiCache cache; AiClient run; public bool On, Busy; public string Url = AiClient.DefaultUrl, Status = "", Error = ""; string key = ""; public int Done, Total;
        /// <summary>Állapotváltozás a felületnek; a paraméter az éppen megválaszolt találat, vagy null.</summary>
        public event Action<Finding> Changed;
        public bool HasKey { get { return key.Length > 0; } }
        public AuriHost(Session ss)
        {
            s = ss; cacheFile = Path.Combine(s.DataDir, "auri-cache.json"); /* nem a program mappájában: így egy új verzió letöltése után is megmarad, és a mappa továbbadásakor nem megy vele */ file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Lumen\Mantis\auri.json"); string old = Path.Combine(s.DataDir, "auri.json");
            try { if (File.Exists(old)) { Directory.CreateDirectory(Path.GetDirectoryName(file)); if (!File.Exists(file)) File.Copy(old, file); File.Delete(old); } } catch { }
            try { if (File.Exists(file)) { object o = Json.Parse(File.ReadAllText(file)); if (Json.Str(o, "url").Length > 0) Url = Json.Str(o, "url"); string k = Json.Str(o, "key"); if (k.Length > 0) key = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(k), Salt, DataProtectionScope.CurrentUser)); On = Json.Str(o, "on") == "True"; } } catch { key = ""; On = false; }
        }
        static readonly byte[] Salt = Encoding.UTF8.GetBytes("mantis-auri");
        /// <summary>A kulcsot a Windows a felhasználó fiókjához kötve titkosítja (DPAPI).</summary>
        void Store() { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, Json.Write(new Dictionary<string, object> { { "on", On }, { "url", Url }, { "key", key.Length > 0 ? Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key), Salt, DataProtectionScope.CurrentUser)) : "" } })); }
        void Raise(Finding f) { if (Changed != null) Changed(f); }
        static void Ui_(Action a) { Application.Current.Dispatcher.BeginInvoke(a); }
        AiCache Cache { get { if (cache == null) cache = new AiCache(cacheFile); return cache; } }

        /// <summary>Kipróbálja a címet és a kulcsot (kód nélkül), és csak siker után kapcsol be.</summary>
        public void TurnOn(string url, string newKey, Action<string> done)
        {
            url = url.Trim().TrimEnd('/'); newKey = newKey.Trim(); string k = newKey.Length > 0 ? newKey : key, bad = AiClient.BadUrl(url); Uri a, b; if (bad.Length == 0 && newKey.Length == 0 && key.Length > 0 && !(Uri.TryCreate(url, UriKind.Absolute, out a) && Uri.TryCreate(Url, UriKind.Absolute, out b) && a.Authority == b.Authority)) bad = "Új címhez add meg újra a kulcsot: a mentett kulcsot nem küldöm el más kiszolgálónak.";
            if (bad.Length == 0 && k.Length == 0 && !AiClient.IsLocal(url)) bad = "Add meg a kulcsot. Az AuriGPT oldalán a ☰ → API gombbal kérhetsz."; if (bad.Length == 0 && k.IndexOfAny(new char[] { ' ', '\r', '\n', '\t' }) >= 0) bad = "A kulcsban nem lehet szóköz vagy sortörés."; if (bad.Length > 0) { done(bad); return; }
            ThreadPool.QueueUserWorkItem(delegate { string e = ""; try { new AiClient(url, k).Connect(); } catch (Exception ex) { e = ex.Message; } Ui_(delegate { if (e.Length == 0) { Url = url; key = k; On = true; Error = ""; try { Store(); } catch (Exception ex) { e = "A beállítás nem menthető: " + ex.Message; } Raise(null); } done(e); }); });
        }
        public void TurnOff(bool forget) { Stop(); On = false; if (forget) { key = ""; cache = null; try { File.Delete(cacheFile); } catch { } } Store(); Raise(null); }
        public void Stop() { if (run != null) run.Cancel(); }

        /// <summary>Vizsgálat után: a változatlan kódról korábban kapott vélemények visszaírása, hálózat nélkül.</summary>
        public void Recall(ScanReport r) { if (!On || !File.Exists(cacheFile)) return; try { AiClient.Recall(r, r.Findings.FindAll(delegate (Finding f) { return AiQuestion.WhyNot(f).Length == 0; }), Cache, false, null); foreach (Finding f in r.Findings) if (f.Ai != null && !f.Ai.Has) f.Ai = null; } catch { } }

        public void Ask(List<Finding> l, bool again)
        {
            if (Busy || !On || l.Count == 0) return; ScanReport r = s.Report; AiClient c; try { c = new AiClient(Url, key); } catch (AiError ex) { Error = ex.Message; Raise(null); return; } run = c; Busy = true; Done = 0; Total = l.Count; Error = ""; Status = "Auri olvassa a kódot…"; DateTime said = DateTime.MinValue;
            c.Say = delegate (string t) { if ((DateTime.Now - said).TotalMilliseconds < 700) return; said = DateTime.Now; Ui_(delegate { Status = t; Raise(null); }); }; Raise(null);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string e; try { e = c.Run(r, l, Cache, again, delegate (Finding f) { Ui_(delegate { Done++; Status = "Auri olvassa a kódot…"; Raise(f); }); }); } catch (Exception ex) { e = ex.Message; }
                Ui_(delegate { Busy = false; run = null; Status = c.Left >= 0 ? "Mára maradt: " + c.Left + " kérés" : ""; Error = e; if (s.Report == r) { s.Save(); s.Note(); } Raise(null); });
            });
        }

        // ------------------------------------------------------------------ megjelenítés
        static readonly Color[] Tone = { Brand.High, Brand.Low, Brand.Medium };
        public static Color Of(Opinion o) { return Tone[o.Verdict == "real" ? 0 : o.Verdict == "false" ? 1 : 2]; }
        static TextBlock Small(string t, Brush b) { TextBlock x = Ui.Wrap(t, 11.5, b); x.Margin = new Thickness(0, 6, 0, 0); return x; }

        /// <summary>A doboz a találat alatt. A modell szövege sima szövegként jelenik meg: hivatkozás nem készül belőle.</summary>
        public UIElement Box(Finding f, Action settings, Action<AiQuestion> show)
        {
            string no = AiQuestion.WhyNot(f); StackPanel p = new StackPanel(); WrapPanel b = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; if (!On) { if (no.Length > 0) return null; b.Children.Add(Ui.Btn("✨ Auri véleménye…", 0, settings)); return b; }
            p.Children.Add(Ui.Head("Auri véleménye")); if (no.Length > 0) { p.Children.Add(Ui.Wrap(no, 12.5, Ui.Muted)); return p; } Opinion o = f.Ai; Action look = delegate { show(AiQuestion.Build(s.Report, f, new Redactor(s.Report), 7000)); };
            if (o != null && o.Has)
            {
                StackPanel c = new StackPanel(); WrapPanel w = new WrapPanel(); w.Children.Add(Ui.Pill(o.Label, Of(o))); if (o.Weak) { Border g = Ui.Pill("gyengébb modell", Brand.Info); g.ToolTip = "A fő modell kerete elfogyott, ezért tartalékmodell is válaszolt. A „nem hiba” válaszát nem fogadom el."; w.Children.Add(g); } c.Children.Add(w); c.Children.Add(Ui.Wrap(o.Reason, 13, Ui.Text));
                if (o.Evidence.Length > 0) { TextBlock e = Ui.Wrap(o.Evidence, 12, Ui.Muted); e.FontFamily = Ui.Mono; e.Margin = new Thickness(0, 6, 0, 0); c.Children.Add(e); } if (o.Fix.Length > 0) { TextBlock x = Ui.Wrap("Javaslata: " + o.Fix, 13, Brand.B(Brand.Soft)); x.Margin = new Thickness(0, 6, 0, 0); c.Children.Add(x); }
                c.Children.Add(Small(o.Model + (o.Votes > 1 ? " · " + o.Votes + " kérdésből" : "") + " · nyelvi modell, tévedhet; a súlyosságon nem változtat", Ui.Muted)); p.Children.Add(new Border { Background = Brand.B(Of(o), 18), BorderBrush = Brand.B(Of(o), 90), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 9), Child = c });
            }
            else if (o != null) p.Children.Add(Ui.Wrap(o.Reason, 12.5, Brand.B(Brand.Medium)));
            if (Busy) { p.Children.Add(Small(Status + (Total > 1 ? "  ·  " + Done + " / " + Total : ""), Brand.B(Brand.Soft))); b.Children.Add(Ui.Btn("■ Leállítás", 0, Stop)); } else b.Children.Add(Ui.Btn(o != null && o.Has ? "↻ Újra" : "✨ Megkérdezem", o != null && o.Has ? 0 : 1, delegate { Ask(new List<Finding> { f }, true); }));
            b.Children.Add(Ui.Btn("👁 Mit küld?", 0, look)); b.Children.Add(Ui.Btn("⚙ Beállítás", 0, settings)); p.Children.Add(b); if (!Busy && (Error.Length > 0 || Status.Length > 0)) p.Children.Add(Small(Error.Length > 0 ? Error : Status, Error.Length > 0 ? Brand.B(Brand.Medium) : Ui.Muted)); return p;
        }

        /// <summary>Pontosan az a szöveg, amely elhagyná a gépet.</summary>
        public UIElement Preview(AiQuestion q, Action back)
        {
            StackPanel p = new StackPanel(); p.Children.Add(Ui.Txt("Ezt küldöm el Aurinak", 17, Brushes.White, true)); if (q.Why.Length > 0) p.Children.Add(Small(q.Why, Brand.B(Brand.Medium)));
            else { p.Children.Add(Small("Cím: " + Url + "  ·  " + q.Text.Length + " karakter  ·  " + (q.Hidden > 0 ? q.Hidden + " helyen kitakarva (" + Redactor.Gap + ")" : "nem volt mit kitakarni") + ". Mellé csak egy állandó utasítás megy, a projekted nevét nem küldöm.", Ui.Muted)); TextBlock t = Ui.Wrap(q.Text, 11.5, Ui.Text); t.FontFamily = Ui.Mono; p.Children.Add(new Border { Background = Brand.B(Colors.Black, 130), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 10, 0, 10), Child = t }); }
            p.Children.Add(Ui.Btn("← Vissza a találathoz", 0, back)); return Ui.Box(p);
        }

        public UIElement Settings(Action back)
        {
            StackPanel p = new StackPanel(); p.Children.Add(Ui.Txt("Auri véleménye", 17, Brushes.White, true)); Action<string, Brush> say = delegate (string t, Brush c) { TextBlock x = Ui.Wrap(t, 13, c); x.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(x); };
            say("Auri nyelvi modell. Megnézi a találat körüli kódot, és megmondja, szerinte valódi-e a hiba, és hogyan javítható. Tévedhet, ezért a találatokat nem rejti el, a súlyosságukon és a pontszámon nem változtat.", Ui.Text); p.Children.Add(Ui.Head("Ami elhagyja a gépedet"));
            say("Csak amikor megkérdezed: a találat leírása és a hozzá tartozó kódrészlet (legfeljebb kb. 7000 karakter) megy a lenti címre, onnan pedig a mögötte lévő modell szolgáltatójához (AuriGPT esetén: Vercel és Groq).", Ui.Text); say("Küldés előtt kitakarom a felismert kulcsokat, jelszavakat, e-mail-címeket és a .env értékeit, a titkot jelző találatokról pedig nem kérdezek. A kitakarás nem tökéletes: ha egy projekt kódját nem adhatod ki, ott ne használd.", Brand.B(Brand.Medium));
            p.Children.Add(Ui.Head("Cím")); TextBox u = Ui.Field(Url); p.Children.Add(u); p.Children.Add(Ui.Head("Kulcs")); PasswordBox k = new PasswordBox { Background = Brand.B(Colors.Black, 110), Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Ui.CardLine, BorderThickness = new Thickness(1), Padding = new Thickness(8, 6, 8, 6), FontSize = 13 }; p.Children.Add(k); p.Children.Add(Small(HasKey ? "Van mentett kulcs, új verziónál is megmarad. Csak akkor írj be újat, ha cserélnéd." : "Az AuriGPT oldalán a ☰ → API gombbal kérhetsz. Csak ezen a gépen tárolom, a Windows-fiókodhoz kötve, titkosítva, és megjegyzem.", Ui.Muted));
            TextBlock st = Small("", Brand.B(Brand.Medium)); WrapPanel b = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; Button go = null; go = Ui.Btn(On ? "Mentés" : "Bekapcsolás", 1, delegate { go.IsEnabled = false; st.Text = "Ellenőrzöm a címet és a kulcsot…"; TurnOn(u.Text, k.Password, delegate (string e) { go.IsEnabled = true; st.Text = e; if (e.Length == 0) back(); }); }); b.Children.Add(go);
            if (On) b.Children.Add(Ui.Btn("Kikapcsolás", 0, delegate { TurnOff(false); back(); })); if (HasKey) b.Children.Add(Ui.Btn("🗑 Kulcs és válaszok törlése", 2, delegate { TurnOff(true); back(); })); b.Children.Add(Ui.Btn("← Vissza", 0, back)); p.Children.Add(b); p.Children.Add(st); return Ui.Box(p);
        }
    }
}

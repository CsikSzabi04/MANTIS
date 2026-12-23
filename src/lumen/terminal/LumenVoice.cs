// LUMEN AI – hang: helyi (offline) beszédfelismerés whisper.cpp-vel, mikrofon-felvétel (winmm waveIn) csendérzékeléssel,
// beszédszintézis a Windows saját hangjaival (WinRT, reflexióval hívva, így nincs fordítási függőség). A hang nem hagyja el a gépet:
// az AI-nak csak a felismert szöveg megy.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Media;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

namespace GlassTerm
{
    // ------------------------------------------------------------------------------------------ beállítások, útvonalak
    public class VoiceModel { public string Id, File, Url, Sha, Label; public long Size; public int AudioCtx = 768; }

    public static class VoiceConfig
    {
        // a letöltések rögzített verzióra és hash-re vannak kötve: más tartalom nem települ
        public const string ZipUrl = "https://github.com/ggml-org/whisper.cpp/releases/download/b5454/whisper-bin-x64.zip";
        public const string ZipSha = "6ba69e3482d7826214f90a6a9c84ca07782aec1e1d0c6a7c30c994fd5d816ccb";
        public const long ZipSize = 8928640L;
        public static readonly VoiceModel[] Models = {
            new VoiceModel { Id = "small", File = "ggml-small.bin", Url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small.bin", Sha = "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b", Size = 487601967L, Label = "Gyors (small, ~1 mp)" },
            new VoiceModel { Id = "turbo", File = "ggml-large-v3-turbo-q5_0.bin", Url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin", Sha = "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2", Size = 574041195L, Label = "Pontos (large-v3-turbo, ~5 mp)" } };
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Lumen\voice"); } }
        public static string ModelFile(VoiceModel m) { return Path.Combine(Dir, m.File); }
        public static string ServerExe { get { return Path.Combine(Dir, "whisper-server.exe"); } }
        public static bool BinReady { get { return File.Exists(ServerExe) && File.Exists(Path.Combine(Dir, "whisper.dll")) && File.Exists(Path.Combine(Dir, "ggml.dll")); } }
        public static bool Ready(VoiceModel m) { return BinReady && File.Exists(ModelFile(m)); }
        public static VoiceModel Stt { get { string id = Cfg.Get("ai.stt", "small"); foreach (VoiceModel m in Models) if (m.Id == id) return m; return Models[0]; } set { Cfg.Set("ai.stt", value.Id); Cfg.Save(); } }
        // 0 = soha, 1 = ha hangon kérdeztem, 2 = mindig
        public static int Speak { get { return Cfg.GetInt("ai.speak", 1); } set { Cfg.Set("ai.speak", value.ToString()); Cfg.Save(); } }
        public static string Mic { get { return Cfg.Get("ai.mic", ""); } set { Cfg.Set("ai.mic", value ?? ""); Cfg.Save(); } }
        // hívószó ("Hé Lumen"): folyamatos hallgatás, csak a felismert szöveg megy tovább
        public static bool Wake { get { return Cfg.GetBool("ai.wake", false); } set { Cfg.SetBool("ai.wake", value); Cfg.Save(); } }
        public static string ApprovalPrompt(string lang)
        {
            return lang == "hu" ? "Igen. Nem. Jöhet. Engedélyezem. Elutasítom. Mégsem." : lang == "de" ? "Ja. Nein. Mach das. Erlauben. Ablehnen. Abbrechen." : "Yes. No. Go ahead. Allow. Deny. Cancel.";
        }
        // a beszéd nyelve: alapból a Windows nyelve (nem a Lumen felületé), felülírható: ai.voicelang=hu|en|de
        public static string Lang
        {
            get { string l = Cfg.Get("ai.voicelang", ""); if (l.Length == 0) l = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; return l == "hu" || l == "en" || l == "de" ? l : "en"; }
        }
        public static string Prompt(string lang)
        {
            // a Whisper egy természetes mondatból tanulja meg a szókincset (a szólista kevésbé segít)
            // a "Lumen" szó szándékosan nincs benne: a prompt-ban szereplő szót a Whisper zajra is "kitalálja", ami hamis hívószó-riasztást adna
            return lang == "hu" ? "Szia! Futtasd a git status parancsot, nyiss egy új lapot a terminálban, állítsd át a témát Draculára, és szabadíts fel memóriát."
                : lang == "de" ? "Hallo! Führe git status aus, öffne einen neuen Tab im Terminal, wechsle zum Dracula-Design und gib Speicher frei."
                : "Hey! Run git status, open a new tab in the terminal, switch the theme to Dracula and free some memory.";
        }
    }

    // ------------------------------------------------------------------------------------------ letöltés és telepítés (hash-ellenőrzéssel)
    // hibakereséshez: ai.debug=1 a term.ini-ben → %TEMP%\lumen-voice.log (a felismert szöveg is bekerül, ezért alapból ki van kapcsolva)
    public static class VoiceLog
    {
        public static void W(string s) { try { if (Cfg.GetBool("ai.debug", false)) File.AppendAllText(Path.Combine(Path.GetTempPath(), "lumen-voice.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n"); } catch { } }
    }

    public static class VoiceSetup
    {
        public static volatile bool Cancel;
        static readonly string[] Needed = { "whisper-server.exe", "whisper.dll", "ggml.dll", "ggml-base.dll" };

        // háttérszálról hívandó; hibaszöveget ad vissza (null = kész). progress: (szöveg, 0..1)
        public static string Install(VoiceModel m, Action<string, double> progress)
        {
            Cancel = false;
            try
            {
                Directory.CreateDirectory(VoiceConfig.Dir); double zipShare = 0.03;
                if (!VoiceConfig.BinReady)
                {
                    string zip = Path.Combine(VoiceConfig.Dir, "whisper-bin.zip.part");
                    string err = Fetch(VoiceConfig.ZipUrl, zip, VoiceConfig.ZipSha, VoiceConfig.ZipSize, delegate (double f) { progress(Loc.T("Hangfelismerő program letöltése…"), f * zipShare); }); if (err != null) return err;
                    using (ZipArchive za = ZipFile.OpenRead(zip))
                        foreach (ZipArchiveEntry e in za.Entries)
                        {
                            string n = e.Name; if (n.Length == 0) continue;
                            if (Array.IndexOf(Needed, n) >= 0 || (n.StartsWith("ggml-cpu-") && n.EndsWith(".dll"))) e.ExtractToFile(Path.Combine(VoiceConfig.Dir, n), true);      // csak a fájlnév: nincs útvonal-bejárás
                        }
                    try { File.Delete(zip); } catch { }
                }
                if (!File.Exists(VoiceConfig.ModelFile(m)))
                {
                    string part = VoiceConfig.ModelFile(m) + ".part";
                    string err = Fetch(m.Url, part, m.Sha, m.Size, delegate (double f) { progress(string.Format(Loc.T("Nyelvi modell letöltése ({0} MB)…"), m.Size / 1048576L), zipShare + f * (1 - zipShare)); }); if (err != null) return err;
                    File.Move(part, VoiceConfig.ModelFile(m));
                }
                progress("", 1); return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        static string Fetch(string url, string dest, string sha, long expected, Action<double> prog)
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "Lumen-AI/1.0"; r.Timeout = 30000; r.ReadWriteTimeout = 60000;
            using (HttpWebResponse resp = (HttpWebResponse)r.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (FileStream fs = File.Create(dest))
            {
                long total = resp.ContentLength > 0 ? resp.ContentLength : expected, done = 0; byte[] buf = new byte[81920]; int n; DateTime lastP = DateTime.MinValue;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    if (Cancel) { fs.Close(); try { File.Delete(dest); } catch { } return "cancelled"; }
                    fs.Write(buf, 0, n); done += n; if ((DateTime.Now - lastP).TotalMilliseconds > 250) { lastP = DateTime.Now; prog(Math.Min(1.0, done / (double)total)); }
                }
            }
            prog(1.0);
            string h; using (SHA256 sh = SHA256.Create()) using (FileStream fs = File.OpenRead(dest)) h = BitConverter.ToString(sh.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
            if (h != sha) { try { File.Delete(dest); } catch { } return Loc.T("A letöltött fájl ellenőrző összege nem egyezik, ezért nem telepítem."); }
            return null;
        }

        public static void Remove() { try { if (Directory.Exists(VoiceConfig.Dir)) Directory.Delete(VoiceConfig.Dir, true); } catch { } }
    }

    // ------------------------------------------------------------------------------------------ whisper-server: csak localhoston, csak amíg kell
    public class WhisperServer
    {
        Process proc; int port; string loaded = ""; DateTime lastUse = DateTime.Now; readonly object lk = new object(); Timer idle; static IntPtr job;
        static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        static readonly string[] Junk = { "köszönöm a figyelmet", "köszönöm, hogy megnézted", "köszönöm a megtekintést", "feliratok", "thanks for watching", "thank you for watching", "untertitel", "amara.org", "vielen dank fürs zuschauen" };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr attr, string name);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int cls, IntPtr info, uint size);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);
        [StructLayout(LayoutKind.Sequential)] struct IOC { public ulong a, b, c, d, e, f; }
        [StructLayout(LayoutKind.Sequential)] struct JBASIC { public long u1, u2; public uint LimitFlags; public UIntPtr minWs, maxWs; public uint activeLimit; public UIntPtr affinity; public uint prio, sched; }
        [StructLayout(LayoutKind.Sequential)] struct JEXT { public JBASIC Basic; public IOC Io; public UIntPtr procMem, jobMem, peakProc, peakJob; }

        // a szerver a LUMEN-nel együtt áll le, akkor is, ha az összeomlik (job object: KILL_ON_JOB_CLOSE)
        static void Attach(Process p)
        {
            try
            {
                if (job == IntPtr.Zero)
                {
                    job = CreateJobObject(IntPtr.Zero, null); JEXT x = new JEXT(); x.Basic.LimitFlags = 0x2000; int size = Marshal.SizeOf(typeof(JEXT)); IntPtr mem = Marshal.AllocHGlobal(size);
                    try { Marshal.StructureToPtr(x, mem, false); SetInformationJobObject(job, 9, mem, (uint)size); } finally { Marshal.FreeHGlobal(mem); }
                }
                AssignProcessToJobObject(job, p.Handle);
            }
            catch { }
        }

        public bool Running { get { lock (lk) { return proc != null && !proc.HasExited; } } }
        static int FreePort() { TcpListener l = new TcpListener(IPAddress.Loopback, 0); l.Start(); int p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p; }
        bool Ping()
        {
            try { HttpWebRequest r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/"); r.Proxy = null; r.Timeout = 800; using (r.GetResponse()) { } return true; }
            catch (WebException ex) { return ex.Response != null; }
            catch { return false; }
        }

        // elindítja (vagy átváltja a modellt); blokkol, amíg a modell be nem töltődött. Hibaszöveg vagy null.
        public string EnsureStarted(VoiceModel m)
        {
            lock (lk)
            {
                if (proc != null && !proc.HasExited && loaded == m.Id) return null;
                StopLocked();
                try
                {
                    port = FreePort(); int threads = m.Id == "turbo" ? Math.Min(8, Environment.ProcessorCount) : Math.Max(2, Math.Min(6, Environment.ProcessorCount / 2));
                    ProcessStartInfo psi = new ProcessStartInfo(VoiceConfig.ServerExe, "-m \"" + VoiceConfig.ModelFile(m) + "\" -t " + threads + " --host 127.0.0.1 --port " + port + " -bs 1 -bo 1 -nt -ac " + m.AudioCtx) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = VoiceConfig.Dir };
                    proc = Process.Start(psi); Attach(proc); try { proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } loaded = m.Id;
                    DateTime end = DateTime.Now.AddSeconds(60);
                    while (DateTime.Now < end) { if (proc.HasExited) { int code = proc.ExitCode; proc = null; return Loc.T("A hangfelismerő nem indult el") + " (" + code + ")"; } if (Ping()) { lastUse = DateTime.Now; if (idle == null) idle = new Timer(delegate { CheckIdle(); }, null, 30000, 30000); return null; } Thread.Sleep(250); }
                    StopLocked(); return Loc.T("A hangfelismerő nem indult el időben.");
                }
                catch (Exception ex) { return ex.Message; }
            }
        }

        void CheckIdle() { lock (lk) { if (proc != null && !proc.HasExited && (DateTime.Now - lastUse).TotalMinutes >= 5) StopLocked(); } }     // 5 perc tétlenség után a modell kiürül a memóriából
        void StopLocked() { try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { } try { if (proc != null) proc.Dispose(); } catch { } proc = null; loaded = ""; }
        public void Stop() { lock (lk) StopLocked(); if (idle != null) { idle.Dispose(); idle = null; } }

        // wav (16 kHz, mono, 16 bit) → szöveg; hibaszöveg vagy null
        public string Transcribe(byte[] wav, string lang, string prompt, out string text)
        {
            text = ""; int p; lock (lk) { if (proc == null || proc.HasExited) return Loc.T("A hangfelismerő nem fut."); p = port; lastUse = DateTime.Now; }
            try
            {
                string b = "----lumen" + Guid.NewGuid().ToString("N"); MemoryStream body = new MemoryStream();
                Action<string> w = delegate (string s) { byte[] x = Encoding.UTF8.GetBytes(s); body.Write(x, 0, x.Length); };
                Action<string, string> field = delegate (string k, string v) { w("--" + b + "\r\nContent-Disposition: form-data; name=\"" + k + "\"\r\n\r\n" + v + "\r\n"); };
                field("response_format", "json"); field("language", lang); field("prompt", prompt ?? VoiceConfig.Prompt(lang)); field("temperature", "0.0");
                w("--" + b + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"speech.wav\"\r\nContent-Type: audio/wav\r\n\r\n"); body.Write(wav, 0, wav.Length); w("\r\n--" + b + "--\r\n");
                HttpWebRequest r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + p + "/inference"); r.Proxy = null; r.Method = "POST"; r.ContentType = "multipart/form-data; boundary=" + b; r.Timeout = 90000; r.ContentLength = body.Length;
                using (Stream rs = r.GetRequestStream()) rs.Write(body.GetBuffer(), 0, (int)body.Length);
                string json; using (WebResponse resp = r.GetResponse()) using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) json = sr.ReadToEnd();
                Dictionary<string, object> d = Js.DeserializeObject(json) as Dictionary<string, object>; object t;
                if (d != null && d.TryGetValue("text", out t) && t != null) text = Clean(Convert.ToString(t)); else if (d != null && d.TryGetValue("error", out t)) return Convert.ToString(t);
                lock (lk) lastUse = DateTime.Now; return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        // a Whisper csendre néha "kitalál" szöveget (pl. "Köszönöm a figyelmet"), és hangjelzéseket ír zárójelben: ezeket eldobjuk
        public static string Clean(string t)
        {
            t = Regex.Replace(t ?? "", @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*", " "); t = Regex.Replace(t, @"\s+", " ").Trim(' ', '-', '–');
            string low = t.ToLowerInvariant().TrimEnd('.', '!', ' '); foreach (string j in Junk) if (low.Length < j.Length + 8 && low.Contains(j)) return "";
            return t.Length < 2 ? "" : t;
        }
    }

    // ------------------------------------------------------------------------------------------ mikrofon: waveIn + csendérzékelés
    public class MicRecorder
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WAVEINCAPS { public ushort wMid, wPid; public uint vDriverVersion; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname; public uint dwFormats; public ushort wChannels, wReserved1; }
        [StructLayout(LayoutKind.Sequential)] struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }
        [StructLayout(LayoutKind.Sequential)] struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }
        [DllImport("winmm.dll")] static extern int waveInGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveInGetDevCaps(IntPtr dev, ref WAVEINCAPS caps, int size);
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int dev, ref WAVEFORMATEX f, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInStop(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

        public event Action<double> Level;                 // 0..1, háttérszálról
        public event Action<byte[], string> Done;          // (wav vagy null, ok | timeout | cancel | error:…), háttérszálról
        volatile bool cancel, finishNow; Thread th;
        public bool Active { get { return th != null && th.IsAlive; } }

        public static List<string> Devices()
        {
            List<string> l = new List<string>(); int n = 0; try { n = waveInGetNumDevs(); } catch { }
            for (int i = 0; i < n; i++) { WAVEINCAPS c = new WAVEINCAPS(); if (waveInGetDevCaps((IntPtr)i, ref c, Marshal.SizeOf(typeof(WAVEINCAPS))) == 0) l.Add(c.szPname); }
            return l;
        }
        // -1 = a rendszer alapértelmezett mikrofonja
        public static int FindDevice(string name) { if (string.IsNullOrEmpty(name)) return -1; List<string> l = Devices(); for (int i = 0; i < l.Count; i++) if (l[i] == name) return i; return -1; }

        public void Start(int device, double noSpeechSec, double maxSec) { cancel = false; finishNow = false; th = new Thread(delegate () { Run(device, noSpeechSec, maxSec); }) { IsBackground = true, Name = "lumen-mic" }; th.Start(); }
        public void Cancel() { cancel = true; }
        public void FinishNow() { finishNow = true; }

        void Run(int device, double noSpeechSec, double maxSec)
        {
            IntPtr h = IntPtr.Zero; const int N = 6, SIZE = 3200; IntPtr[] hdrs = new IntPtr[N], bufs = new IntPtr[N]; int hs = Marshal.SizeOf(typeof(WAVEHDR)); byte[] result = null; string reason = "cancel"; bool opened = false;
            try
            {
                WAVEFORMATEX f = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = 16000, wBitsPerSample = 16, nBlockAlign = 2, nAvgBytesPerSec = 32000 };
                int r = waveInOpen(out h, device, ref f, IntPtr.Zero, IntPtr.Zero, 0); if (r != 0) { Fire(null, "error: " + Loc.T("a mikrofon nem nyitható meg") + " (" + r + ")"); return; }
                opened = true;
                for (int i = 0; i < N; i++) { bufs[i] = Marshal.AllocHGlobal(SIZE); hdrs[i] = Marshal.AllocHGlobal(hs); WAVEHDR hd = new WAVEHDR { lpData = bufs[i], dwBufferLength = SIZE }; Marshal.StructureToPtr(hd, hdrs[i], false); waveInPrepareHeader(h, hdrs[i], hs); waveInAddBuffer(h, hdrs[i], hs); }
                waveInStart(h);
                DateTime t0 = DateTime.Now, lastVoice = DateTime.Now, speechStart = DateTime.Now; bool speaking = false; int voiced = 0; Queue<double> hist = new Queue<double>(); Queue<byte[]> pre = new Queue<byte[]>(); MemoryStream pcm = new MemoryStream(); double voicedSec = 0;
                while (!cancel)
                {
                    for (int i = 0; i < N; i++)
                    {
                        WAVEHDR hd = (WAVEHDR)Marshal.PtrToStructure(hdrs[i], typeof(WAVEHDR)); if ((hd.dwFlags & 1) == 0) continue;
                        int n = (int)hd.dwBytesRecorded; byte[] raw = new byte[n]; Marshal.Copy(bufs[i], raw, 0, n); hd.dwFlags &= ~1u; hd.dwBytesRecorded = 0; Marshal.StructureToPtr(hd, hdrs[i], false); waveInAddBuffer(h, hdrs[i], hs);
                        double sum = 0; for (int k = 0; k + 1 < n; k += 2) { short s = (short)(raw[k] | (raw[k + 1] << 8)); sum += s * (double)s; } double rms = Math.Sqrt(sum / Math.Max(1, n / 2)) / 32768.0;
                        Action<double> lv = Level; if (lv != null) lv(Math.Min(1.0, Math.Sqrt(rms) * 3.2));
                        hist.Enqueue(rms); if (hist.Count > 40) hist.Dequeue(); double floor = 1; foreach (double x in hist) floor = Math.Min(floor, x); floor = Math.Max(floor, 0.0002);
                        double hi = Math.Max(0.004, floor * 6), lo = Math.Max(0.0025, floor * 3.5); DateTime now = DateTime.Now;
                        if (!speaking)
                        {
                            pre.Enqueue(raw); if (pre.Count > 5) pre.Dequeue(); voiced = rms > hi ? voiced + 1 : 0;
                            if (voiced >= 2) { speaking = true; speechStart = now; lastVoice = now; voicedSec = 0; pcm = new MemoryStream(); foreach (byte[] c in pre) pcm.Write(c, 0, c.Length); }
                            else if ((now - t0).TotalSeconds > noSpeechSec) { reason = "timeout"; goto finish; }
                        }
                        else
                        {
                            pcm.Write(raw, 0, n); if (rms > lo) { lastVoice = now; voicedSec += 0.1; }
                            bool ended = (now - lastVoice).TotalSeconds > 1.1 || (now - speechStart).TotalSeconds > maxSec || finishNow;
                            if (ended) { if (voicedSec < 0.4 && !finishNow) { speaking = false; voiced = 0; pre.Clear(); } else { result = Wav(pcm.ToArray()); reason = "ok"; goto finish; } }
                        }
                    }
                    if (finishNow && !speaking) { reason = "cancel"; break; }
                    Thread.Sleep(15);
                }
            finish:;
            }
            catch (Exception ex) { reason = "error: " + ex.Message; result = null; }
            finally
            {
                if (opened) { try { waveInStop(h); waveInReset(h); for (int i = 0; i < N; i++) if (hdrs[i] != IntPtr.Zero) waveInUnprepareHeader(h, hdrs[i], hs); waveInClose(h); } catch { } }
                for (int i = 0; i < N; i++) { if (bufs[i] != IntPtr.Zero) Marshal.FreeHGlobal(bufs[i]); if (hdrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(hdrs[i]); }
            }
            Action<double> l2 = Level; if (l2 != null) l2(0);
            if (!reason.StartsWith("error")) Fire(result, reason); else Fire(null, reason);
        }
        void Fire(byte[] wav, string reason) { Action<byte[], string> d = Done; if (d != null) d(wav, reason); }

        // nyers 16 bites PCM → WAV; a halk mikrofonok jelét felerősíti (a Whisper így jobban érti)
        static byte[] Wav(byte[] pcm)
        {
            int peak = 1; for (int k = 0; k + 1 < pcm.Length; k += 2) { int s = Math.Abs((short)(pcm[k] | (pcm[k + 1] << 8))); if (s > peak) peak = s; }
            double gain = peak < 20000 ? Math.Min(8.0, 22000.0 / peak) : 1.0;
            if (gain > 1.05) for (int k = 0; k + 1 < pcm.Length; k += 2) { int s = (int)((short)(pcm[k] | (pcm[k + 1] << 8)) * gain); s = Math.Max(-32768, Math.Min(32767, s)); pcm[k] = (byte)(s & 255); pcm[k + 1] = (byte)((s >> 8) & 255); }
            MemoryStream ms = new MemoryStream(); BinaryWriter w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + pcm.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(16000); w.Write(32000); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(pcm.Length); w.Write(pcm); w.Flush(); return ms.ToArray();
        }
    }

    // ------------------------------------------------------------------------------------------ beszédszintézis: Windows (WinRT) hangok, mondatonként
    public class Speaker
    {
        public event Action<double> Level;        // 0..1, háttérszálról
        public event Action Idle;                 // a sor kiürült, a hang elhallgatott (háttérszálról)
        readonly Queue<string> q = new Queue<string>(); readonly object lk = new object(); Thread th; volatile int gen; SoundPlayer player; bool busy, running;
        readonly StringBuilder pending = new StringBuilder(), sentence = new StringBuilder(); bool inCode;
        object syn; string synLang = ""; static Type tSyn, tStream; static MethodInfo asTask, asRead;
        public string LastError = "";
        public bool Busy { get { lock (lk) return busy || q.Count > 0; } }

        // ---- szöveg-előkészítés: kódblokkok kihagyása, mondatokra bontás (a streamelt válasz közben is)
        public void Feed(string delta)
        {
            pending.Append(delta);
            while (true)
            {
                string s = pending.ToString();
                if (inCode) { int e = s.IndexOf("```", StringComparison.Ordinal); if (e < 0) { pending.Clear(); if (s.Length > 2) pending.Append(s.Substring(s.Length - 2)); else pending.Append(s); return; } pending.Clear(); pending.Append(s.Substring(e + 3)); inCode = false; continue; }
                int f = s.IndexOf("```", StringComparison.Ordinal);
                if (f >= 0) { Speakable(s.Substring(0, f)); pending.Clear(); pending.Append(s.Substring(f + 3)); inCode = true; continue; }
                int keep = 0; while (keep < 2 && keep < s.Length && s[s.Length - 1 - keep] == '`') keep++;      // félig érkezett kódkerítés
                Speakable(s.Substring(0, s.Length - keep)); pending.Clear(); if (keep > 0) pending.Append(s.Substring(s.Length - keep)); return;
            }
        }
        public void Flush() { if (!inCode) Speakable(pending.ToString()); pending.Clear(); inCode = false; string r = sentence.ToString(); sentence.Clear(); Enqueue(r); }
        public void Say(string text) { Enqueue(text); }

        void Speakable(string t)
        {
            sentence.Append(t);
            while (true)
            {
                string s = sentence.ToString(); int cut = -1;
                for (int i = 0; i < s.Length; i++) { char c = s[i]; if ((c == '.' || c == '!' || c == '?' || c == '…' || c == ':' || c == '\n') && (i + 1 < s.Length && (char.IsWhiteSpace(s[i + 1]) || c == '\n')) && i >= 12) { cut = i + 1; break; } }
                if (cut < 0) return; sentence.Clear(); sentence.Append(s.Substring(cut)); Enqueue(s.Substring(0, cut));
            }
        }
        static string CleanText(string s)
        {
            s = Regex.Replace(s ?? "", @"https?://\S+", " "); s = Regex.Replace(s, @"[`*_#>|~]", " "); s = Regex.Replace(s, @"[^\p{L}\p{N}\s.,;:!?'""()\-%/+=@€$]", " "); return Regex.Replace(s, @"\s+", " ").Trim();
        }
        void Enqueue(string text)
        {
            text = CleanText(text); if (text.Length < 2) return;
            lock (lk) { q.Enqueue(text); if (!running) { running = true; th = new Thread(Loop) { IsBackground = true, Name = "lumen-tts" }; th.Start(); } }
        }
        // megállítja a felolvasást és eldobja a sort (a gen számláló a már futó mondatot is leállítja)
        public void Stop() { lock (lk) { q.Clear(); gen++; } pending.Clear(); sentence.Clear(); inCode = false; try { SoundPlayer p = player; if (p != null) p.Stop(); } catch { } }

        void Loop()
        {
            while (true)
            {
                string text; int g;
                lock (lk) { if (q.Count == 0) { busy = false; running = false; break; } g = gen; text = q.Dequeue(); busy = true; }
                byte[] wav = Synth(text); if (wav != null && g == gen) Play(wav, g);
            }
            Action i = Idle; if (i != null) i();
        }

        // a "data" blokk helye a WAV-ban (a fejléc nem mindig pontosan 44 bájt)
        static int DataOffset(byte[] w)
        {
            int pos = 12; while (pos + 8 <= w.Length) { string id = Encoding.ASCII.GetString(w, pos, 4); int size = BitConverter.ToInt32(w, pos + 4); if (id == "data") return pos + 8; if (size < 0) break; pos += 8 + size + (size & 1); }
            return 44;
        }
        void Play(byte[] wav, int g)
        {
            try
            {
                double[] env = Envelope(wav, 50); int rate = Math.Max(8000, BitConverter.ToInt32(wav, 24)); double dur = (wav.Length - DataOffset(wav)) / (double)(rate * 2);
                using (SoundPlayer sp = new SoundPlayer(new MemoryStream(wav)))
                {
                    player = sp; sp.Load(); sp.Play(); Stopwatch sw = Stopwatch.StartNew(); Action<double> lv = Level;
                    while (sw.Elapsed.TotalSeconds < dur + 0.15 && g == gen) { int i = (int)(sw.Elapsed.TotalMilliseconds / 50); if (lv != null) lv(i < env.Length ? env[i] : 0); Thread.Sleep(30); }
                    if (g != gen) { try { sp.Stop(); } catch { } } if (lv != null) lv(0); player = null;
                }
            }
            catch (Exception ex) { LastError = ex.Message; player = null; }
        }
        static double[] Envelope(byte[] wav, int ms)
        {
            int off = DataOffset(wav), rate = Math.Max(8000, BitConverter.ToInt32(wav, 24)), win = rate * ms / 1000, n = (wav.Length - off) / 2 / Math.Max(1, win); double[] e = new double[Math.Max(1, n)]; double max = 0.0001;
            for (int w = 0; w < n; w++) { double sum = 0; for (int k = 0; k < win; k++) { int o = off + (w * win + k) * 2; if (o + 1 >= wav.Length) break; short s = (short)(wav[o] | (wav[o + 1] << 8)); sum += s * (double)s; } e[w] = Math.Sqrt(sum / win); max = Math.Max(max, e[w]); }
            for (int w = 0; w < n; w++) e[w] = Math.Min(1.0, e[w] / max * 0.9); return e;
        }

        // ---- Windows OneCore hang (WinRT) reflexióval: nincs fordítási függőség a Windows SDK-ra
        static Type Rt(string ns, string name) { return Type.GetType(ns + "." + name + ", " + ns + ", ContentType=WindowsRuntime"); }
        public static bool HasVoice(string lang)
        {
            try { Type t = Rt("Windows.Media.SpeechSynthesis", "SpeechSynthesizer"); if (t == null) return false; foreach (object v in (System.Collections.IEnumerable)t.GetProperty("AllVoices").GetValue(null, null)) if (((string)v.GetType().GetProperty("Language").GetValue(v, null)).StartsWith(lang, StringComparison.OrdinalIgnoreCase)) return true; }
            catch { }
            return false;
        }
        byte[] Synth(string text)
        {
            try
            {
                string lang = VoiceConfig.Lang;
                if (tSyn == null)
                {
                    tSyn = Rt("Windows.Media.SpeechSynthesis", "SpeechSynthesizer"); tStream = Rt("Windows.Media.SpeechSynthesis", "SpeechSynthesisStream");
                    Assembly wrt = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                    foreach (MethodInfo m in wrt.GetType("System.WindowsRuntimeSystemExtensions").GetMethods()) { ParameterInfo[] ps = m.GetParameters(); if (m.Name == "AsTask" && m.IsGenericMethodDefinition && ps.Length == 1 && ps[0].ParameterType.Name.StartsWith("IAsyncOperation`1")) asTask = m; }
                    foreach (MethodInfo m in wrt.GetType("System.IO.WindowsRuntimeStreamExtensions").GetMethods()) { if (m.Name == "AsStreamForRead" && m.GetParameters().Length == 1) asRead = m; }
                }
                if (syn == null || synLang != lang)
                {
                    syn = Activator.CreateInstance(tSyn); synLang = lang;
                    try { object opts = tSyn.GetProperty("Options").GetValue(syn, null); opts.GetType().GetProperty("SpeakingRate").SetValue(opts, 1.12, null); } catch { }      // kicsit gyorsabb, élőbb beszéd
                    foreach (object v in (System.Collections.IEnumerable)tSyn.GetProperty("AllVoices").GetValue(null, null)) if (((string)v.GetType().GetProperty("Language").GetValue(v, null)).StartsWith(lang, StringComparison.OrdinalIgnoreCase)) { tSyn.GetProperty("Voice").SetValue(syn, v, null); break; }
                }
                object op = tSyn.GetMethod("SynthesizeTextToStreamAsync", new Type[] { typeof(string) }).Invoke(syn, new object[] { text });
                Task task = (Task)asTask.MakeGenericMethod(tStream).Invoke(null, new object[] { op }); task.Wait();
                object stream = task.GetType().GetProperty("Result").GetValue(task, null);
                MemoryStream ms = new MemoryStream(); using (Stream s = (Stream)asRead.Invoke(null, new object[] { stream })) s.CopyTo(ms); byte[] wav = ms.ToArray();
                return wav.Length > 44 && Encoding.ASCII.GetString(wav, 0, 4) == "RIFF" ? wav : null;
            }
            catch (Exception ex) { LastError = ex.Message; return null; }
        }
    }

    // ------------------------------------------------------------------------------------------ a hang-vezérlő: hívószó → hallgatás → felismerés → (AI) → felolvasás → újra hallgatás; hangos jóváhagyás
    public class AiVoice
    {
        public Action<string> StateChanged;                     // idle | wake | listening | transcribing | installing | speaking
        public Action<double> Level;                            // 0..1 (mikrofon vagy felolvasott hang erőssége)
        public Action<string> Heard;                            // a felismert kérés
        public Action<string, double> Progress;                 // telepítés állapota
        public Action<string> Error;
        public Action<VoiceModel, Action<bool>> AskInstall;     // jóváhagyás a letöltéshez
        public readonly Speaker Speaker = new Speaker(); readonly WhisperServer server = new WhisperServer(); readonly Dispatcher ui;
        public static readonly Queue<byte[]> MockMic = new Queue<byte[]>(), MockWake = new Queue<byte[]>();      // tesztkapcsolók: kész WAV-ok a mikrofon helyett (külön sor a hívószó-figyelésnek és a beszélgetésnek / jóváhagyásnak)
        public bool Conversation, AiOn; string state = "idle", mode = "talk"; bool replyActive, waitingForSpeech, pendingApproval; Action<string> approvalCb; MicRecorder cur; int empties; static readonly Random Rnd = new Random();
        public string State { get { return state; } }
        public bool Active { get { return state == "listening" || state == "transcribing" || state == "installing" || state == "speaking" || Conversation; } }
        public bool Available { get { return VoiceConfig.Ready(VoiceConfig.Stt); } }

        public AiVoice(Dispatcher d)
        {
            ui = d;
            Speaker.Level += delegate (double v) { Post(delegate { if (Level != null) Level(v); }); };
            Speaker.Idle += delegate
            {
                Post(delegate
                {
                    if (Speaker.Busy) return;
                    if (pendingApproval) { BeginApproval(); return; }                // a jóváhagyás kérdése elhangzott: most jön a válaszod
                    if (replyActive) return;
                    if (state == "speaking") SetState("idle");
                    if (waitingForSpeech) { waitingForSpeech = false; ListenAgain(); } else if (!Conversation) ResumeWake();
                });
            };
        }
        void Post(Action a) { ui.BeginInvoke(a); }
        void SetState(string s) { if (state == s) return; state = s; if (s != "listening" && s != "speaking" && s != "wake" && Level != null) Level(0); if (StateChanged != null) StateChanged(s); }

        // ---- mikrofon-munkamenet: minden hallgatás új felvevő, a régi (elavult) eredmények eldobódnak
        void CancelMic() { MicRecorder r = cur; cur = null; if (r != null) r.Cancel(); }
        void BeginMic(double noSpeechSec, double maxSec)
        {
            CancelMic();
            Queue<byte[]> mq = mode == "wake" ? MockWake : MockMic;
            if (mq.Count > 0)
            {
                byte[] w = mq.Dequeue(); MicRecorder dummy = new MicRecorder(); cur = dummy; DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                t.Tick += delegate { t.Stop(); OnMicDone(dummy, w, "ok"); }; t.Start(); return;
            }
            MicRecorder r = new MicRecorder(); cur = r;
            r.Level += delegate (double v) { Post(delegate { if (r == cur && (state == "listening" || state == "wake") && Level != null) Level(v); }); };
            r.Done += delegate (byte[] w, string reason) { Post(delegate { OnMicDone(r, w, reason); }); };
            r.Start(MicRecorder.FindDevice(VoiceConfig.Mic), noSpeechSec, maxSec);
        }
        void Preload(VoiceModel m) { ThreadPool.QueueUserWorkItem(delegate { server.EnsureStarted(m); }); }       // a modell betöltése közben már beszélhetsz

        // ---- beszélgetés: mikrofon be; conversation = a válasz után magától újra hallgat
        public void StartListening(bool conversation)
        {
            if (state == "transcribing" || state == "installing" || (state == "listening" && mode == "talk")) return;
            Conversation = conversation; mode = "talk"; VoiceModel m = VoiceConfig.Stt;
            if (!VoiceConfig.Ready(m))
            {
                if (AskInstall == null) return;
                AskInstall(m, delegate (bool yes) { if (!yes) { Conversation = false; SetState("idle"); return; } Install(m, delegate { StartListening(conversation); }); }); return;
            }
            Speaker.Stop(); SetState("listening"); Preload(m); BeginMic(10, 15);
        }
        void EndConversation() { Conversation = false; empties = 0; mode = "talk"; SetState("idle"); ResumeWake(); }

        // ---- hívószó: folyamatos hallgatás, csak a beszédszakaszokat ismeri fel; a "Hé Lumen" után kezdődik a beszélgetés
        public void ResumeWake() { if (AiOn && VoiceConfig.Wake) ui.BeginInvoke(new Action(StartWake), DispatcherPriority.Background); }
        public void StartWake()
        {
            if (!AiOn || !VoiceConfig.Wake || replyActive || Conversation) return;
            if (state != "idle" && !(state == "wake" && cur == null)) return;
            VoiceModel m = VoiceConfig.Stt; if (!VoiceConfig.Ready(m)) return;
            mode = "wake"; SetState("wake"); Preload(m); BeginMic(1e9, 10);
        }
        // a menüből: be- vagy kikapcsolás (első bekapcsoláskor a modell letöltése jóváhagyást kér)
        public void EnableWake(bool on)
        {
            VoiceConfig.Wake = on;
            if (!on) { if (state == "wake") { CancelMic(); mode = "talk"; SetState("idle"); } return; }
            VoiceModel m = VoiceConfig.Stt;
            if (!VoiceConfig.Ready(m)) { if (AskInstall != null) AskInstall(m, delegate (bool yes) { if (!yes) { VoiceConfig.Wake = false; return; } Install(m, delegate { StartWake(); }); }); return; }
            StartWake();
        }
        void WakeSegment(byte[] wav, string reason)
        {
            if (state != "wake") return;
            if (reason.StartsWith("error")) { mode = "talk"; SetState("idle"); if (Error != null) Error(reason.Substring(6).Trim()); return; }
            BeginMic(1e9, 10);                                      // a felismerés közben is tovább hallgat: a következő mondat nem vész el
            if (wav == null) return; double dur = (wav.Length - 44) / 32000.0; VoiceLog.W("wake segment " + dur.ToString("0.0") + " s"); if (dur < 0.5 || dur > 10.5) return;
            Transcribe(wav, null, delegate (string text, string err)
            {
                VoiceLog.W("wake heard [" + text + "] err=" + err + " state=" + state + " mode=" + mode);
                if (state != "wake" || mode != "wake" || err != null || text.Length == 0) return;
                string rest; if (WakeWord.Find(text, out rest)) { VoiceLog.W("wake word found, rest=[" + rest + "]"); OnWake(rest); }
            });
        }
        void OnWake(string rest)
        {
            CancelMic(); mode = "talk"; Conversation = true; empties = 0;
            if (rest.Length >= 5) { SetState("idle"); replyActive = true; if (Heard != null) Heard(rest); return; }       // a kérés ugyanabban a mondatban volt: "Hé Lumen, nyiss egy új lapot"
            string[] acks = { "Igen?", "Tessék?", "Hallgatlak.", "Itt vagyok." };
            SetState("idle"); waitingForSpeech = true; Speaker.Say(Loc.TL(acks[Rnd.Next(acks.Length)], VoiceConfig.Lang)); Speaking();
        }

        // ---- hangos jóváhagyás: a kérdés elhangzása után egyetlen rövid válaszra figyel (igen / nem)
        public void ListenForApproval(Action<string> cb)
        {
            approvalCb = cb; if (Speaker.Busy) { pendingApproval = true; return; }
            BeginApproval();
        }
        void BeginApproval()
        {
            pendingApproval = false; Action<string> cb = approvalCb; if (cb == null) return;
            if (!Available) { approvalCb = null; cb(""); return; }
            CancelMic(); mode = "approval"; SetState("listening"); Preload(VoiceConfig.Stt); BeginMic(9, 6);
        }
        void ApprovalDone(byte[] wav, string reason)
        {
            if (state != "listening") return; Action<string> cb = approvalCb;
            if (wav == null) { approvalCb = null; mode = "talk"; SetState("idle"); if (cb != null) cb(""); return; }
            SetState("transcribing");
            Transcribe(wav, VoiceConfig.ApprovalPrompt(VoiceConfig.Lang), delegate (string text, string err)
            {
                VoiceLog.W("approval heard [" + text + "] err=" + err);
                if (state != "transcribing" || mode != "approval") return;
                approvalCb = null; mode = "talk"; SetState("idle"); if (cb != null) cb(err == null ? text : "");
            });
        }
        public void CancelApproval()
        {
            approvalCb = null; pendingApproval = false;
            if (mode == "approval") { CancelMic(); mode = "talk"; if (state == "listening" || state == "transcribing") SetState("idle"); }
        }

        // ---- közös: felismerés háttérszálon, az eredmény a UI szálon
        void Transcribe(byte[] wav, string prompt, Action<string, string> done)
        {
            VoiceModel m = VoiceConfig.Stt; string lang = VoiceConfig.Lang;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = server.EnsureStarted(m), text = ""; if (err == null) err = server.Transcribe(wav, lang, prompt, out text);
                Post(delegate { done(text, err); });
            });
        }

        void OnMicDone(MicRecorder r, byte[] wav, string reason)
        {
            if (r != cur) return;                                   // elavult felvétel
            if (mode == "wake") { WakeSegment(wav, reason); return; }
            if (mode == "approval") { ApprovalDone(wav, reason); return; }
            if (state != "listening") return;
            if (reason == "timeout") { EndConversation(); return; }
            if (wav == null) { EndConversation(); if (reason.StartsWith("error") && Error != null) Error(reason.Substring(6).Trim()); return; }
            SetState("transcribing");
            Transcribe(wav, null, delegate (string text, string err)
            {
                VoiceLog.W("talk heard [" + text + "] err=" + err);
                if (state != "transcribing" || mode != "talk") return;
                if (err != null) { EndConversation(); if (Error != null) Error(err); return; }
                if (text.Length == 0)       // csend / értelmetlen zaj: beszélgetésben tovább hallgat, de háromszor egymás után feladja
                {
                    SetState("idle"); if (Conversation && ++empties < 3) StartListening(true); else EndConversation();
                    return;
                }
                empties = 0; SetState("idle"); replyActive = true; if (Heard != null) Heard(text);
            });
        }

        void Install(VoiceModel m, Action ok)
        {
            SetState("installing");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = VoiceSetup.Install(m, delegate (string t, double f) { Post(delegate { if (Progress != null) Progress(t, f); }); });
                Post(delegate { if (err != null) { Conversation = false; SetState("idle"); if (Error != null) Error(err == "cancelled" ? Loc.T("A letöltés megszakadt.") : err); } else { SetState("idle"); ok(); } });
            });
        }

        // tesztkapcsolók: kész WAV-ok a mikrofon helyett (a sor a következő hallgatásoknál fogy el)
        public void TestEnqueue(byte[] wav, bool wake) { (wake ? MockWake : MockMic).Enqueue(wav); }
        public void TestKick() { if (state == "wake") BeginMic(1e9, 10); }      // a már hallgató hívószó-figyelés a sorból veszi a következő "hangot"
        public void TestFeed(byte[] wav) { MockMic.Enqueue(wav); StartListening(false); }

        // az AI válasza megérkezett (a szöveg már a felolvasóban); ha beszélgetés van, a felolvasás után újra hallgat
        public void ReplyFinished(bool ok)
        {
            replyActive = false;
            if (!ok) { EndConversation(); return; }
            if (Speaker.Busy) { waitingForSpeech = Conversation; return; }
            if (state == "speaking") SetState("idle");
            if (Conversation) ListenAgain(); else ResumeWake();
        }
        void ListenAgain() { if (!Conversation) return; ui.BeginInvoke(new Action(delegate { StartListening(true); }), DispatcherPriority.Background); }
        // a felolvasás elkezdődött: a hívószó-hallgatás szünetel (a saját hangunkra ne reagáljon)
        public void Speaking() { if (state == "wake") { CancelMic(); mode = "talk"; } if (state == "idle" || state == "wake") SetState("speaking"); }

        public void StopAll() { StopAll(true); }
        public void StopAll(bool resumeWake)
        {
            Conversation = false; waitingForSpeech = false; pendingApproval = false; approvalCb = null; replyActive = false; empties = 0; mode = "talk"; VoiceSetup.Cancel = true; CancelMic(); Speaker.Stop();
            if (state != "idle") SetState("idle");
            if (resumeWake) ResumeWake();
        }
        // kilépéskor nem várunk a szerverre: a job object úgyis leállítja a LUMEN-nel együtt
        public void Shutdown() { try { AiOn = false; StopAll(false); ThreadPool.QueueUserWorkItem(delegate { server.Stop(); }); } catch { } }
        public void StopServerNow() { server.Stop(); }
    }
}

// Izolált futtatás Docker nélkül: munkamásolat + alacsony integritású, jogfosztott token + Job Object + megtisztított környezet.
// Véd: írás a munkamásolaton kívülre, elszabadult folyamatok és memória, környezeti titkok. NEM véd: olvasás és hálózat (lásd architecture/03-izolacio).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Mantis.Core
{
    /// <summary>Eldobható munkamásolat a %LOCALAPPDATA%\Lumen\Mantis\work alatt.</summary>
    public class Workspace : IDisposable
    {
        public readonly string Base, App, Home, Tmp; public readonly string Source; public const long MaxBytes = 4L * 1024 * 1024 * 1024;
        public static string WorkRoot { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Lumen\Mantis\work"); } }
        public Workspace(string source) { Source = source; Base = Path.Combine(WorkRoot, Guid.NewGuid().ToString("N").Substring(0, 10)); App = Path.Combine(Base, "app"); Home = Path.Combine(Base, "home"); Tmp = Path.Combine(Base, "tmp"); }

        public void Prepare(bool withEnv, Action<string> say, Func<bool> cancelled)
        {
            foreach (string d in new string[] { Base, App, Home, Tmp }) Directory.CreateDirectory(d); Exec("icacls.exe", "\"" + Base + "\" /setintegritylevel (OI)(CI)L", 20000, 0);
            foreach (string d in new string[] { App, Home, Tmp }) Exec("icacls.exe", "\"" + d + "\" /setintegritylevel (OI)(CI)L", 20000, 0);
            foreach (string d in new string[] { @"AppData\Roaming", @"AppData\Local" }) Directory.CreateDirectory(Path.Combine(Home, d));
            long size = SizeOf(Source, 0, MaxBytes); if (size > MaxBytes) throw new InvalidOperationException("A projekt " + Util.Size(MaxBytes) + "-nál nagyobb, ezért nem készítek róla munkamásolatot."); say("Munkamásolat készül (" + Util.Size(size) + ")…");
            // /SJ: a junction junction marad, a célját nem másoljuk; /COPY:DAT: a jogosultság a munkamappáé
            Process p = Process.Start(new ProcessStartInfo("robocopy.exe", "\"" + Source.TrimEnd('\\') + (Source.Length <= 3 ? "\\\\" : "") + "\" \"" + App + "\" /E /SJ /COPY:DAT /DCOPY:T /MT:16 /R:0 /W:0 /NFL /NDL /NJH /NJS /NP /XD .git .turbo .cache __pycache__" + (withEnv ? "" : " /XF .env .env.*")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            p.OutputDataReceived += delegate { }; p.BeginOutputReadLine(); while (!p.WaitForExit(200)) if (cancelled()) { try { p.Kill(); } catch { } throw new Cancelled(); } if (p.ExitCode >= 16) throw new IOException("A munkamásolat nem készült el (robocopy " + p.ExitCode + ").");
        }
        static long SizeOf(string d, long s, long max) { try { foreach (FileInfo f in new DirectoryInfo(d).GetFiles()) s += f.Length; foreach (DirectoryInfo x in new DirectoryInfo(d).GetDirectories()) { if ((x.Attributes & FileAttributes.ReparsePoint) != 0 || x.Name == ".git") continue; s = SizeOf(x.FullName, s, max); if (s > max) return s; } } catch { } return s; }
        static void Exec(string exe, string a, int ms, int ok) { using (Process p = Process.Start(new ProcessStartInfo(exe, a) { UseShellExecute = false, CreateNoWindow = true })) { if (!p.WaitForExit(ms) || p.ExitCode != ok) throw new IOException(exe + " sikertelen; az izoláció nem állítható be."); } }

        public void Dispose() { for (int i = 0; i < 5; i++) { try { if (Directory.Exists(Base)) Wipe(@"\\?\" + Base); return; } catch { Thread.Sleep(400); } } }
        /// <summary>Törlés, amely a junctionöknek csak a linkjét távolítja el, a céljukhoz nem nyúl.</summary>
        static void Wipe(string d)
        {
            foreach (string x in Directory.GetDirectories(d)) { if ((File.GetAttributes(x) & FileAttributes.ReparsePoint) != 0) Directory.Delete(x, false); else Wipe(x); }
            foreach (string f in Directory.GetFiles(d)) { try { File.SetAttributes(f, FileAttributes.Normal); } catch { } File.Delete(f); } Directory.Delete(d, false);
        }
        /// <summary>Korábbi, megszakadt futások maradékának takarítása (1 napnál régebbiek).</summary>
        public static void Sweep() { try { if (Directory.Exists(WorkRoot)) foreach (string d in Directory.GetDirectories(WorkRoot)) if ((DateTime.Now - Directory.GetCreationTime(d)).TotalDays > 1) try { Wipe(@"\\?\" + d); } catch { } } catch { } }

        /// <summary>Csak a működéshez kellő változók; a felhasználó tokenjei és kulcsai nem öröklődnek.</summary>
        public SortedDictionary<string, string> CleanEnv(int port)
        {
            SortedDictionary<string, string> e = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string k in new string[] { "SystemRoot", "SystemDrive", "windir", "ComSpec", "PATHEXT", "NUMBER_OF_PROCESSORS", "PROCESSOR_ARCHITECTURE", "OS", "ProgramFiles", "ProgramFiles(x86)", "ProgramData", "CommonProgramFiles", "ALLUSERSPROFILE", "JAVA_HOME", "PUBLIC" }) { string v = Environment.GetEnvironmentVariable(k); if (v != null) e[k] = v; }
            e["Path"] = Environment.GetEnvironmentVariable("PATH"); e["USERPROFILE"] = e["HOME"] = Home; e["HOMEDRIVE"] = Home.Substring(0, 2); e["HOMEPATH"] = Home.Substring(2); e["APPDATA"] = Path.Combine(Home, @"AppData\Roaming"); e["LOCALAPPDATA"] = Path.Combine(Home, @"AppData\Local"); e["TEMP"] = e["TMP"] = Tmp; e["USERNAME"] = "mantis";
            e["PORT"] = port.ToString(); e["HOST"] = e["HOSTNAME"] = "127.0.0.1"; e["BROWSER"] = "none"; e["NO_COLOR"] = "1"; e["FORCE_COLOR"] = "0"; e["PYTHONUNBUFFERED"] = "1"; e["PYTHONIOENCODING"] = "utf-8"; e["PYTHONDONTWRITEBYTECODE"] = "1"; e["PYTHONUSERBASE"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Python");
            e["NEXT_TELEMETRY_DISABLED"] = e["DOTNET_CLI_TELEMETRY_OPTOUT"] = e["ASTRO_TELEMETRY_DISABLED"] = "1"; e["DOTNET_NOLOGO"] = "1"; e["DOTNET_CLI_HOME"] = Home; e["ASPNETCORE_URLS"] = "http://127.0.0.1:" + port; e["COREPACK_ENABLE_DOWNLOAD_PROMPT"] = "0"; e["CI"] = "1"; return e;
        }
    }

    /// <summary>Egy folyamatfa a homokozóban. A Job Object miatt a MANTIS leállásával minden gyereke is leáll.</summary>
    public class SandboxProcess : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SI { public int cb; public string r, desk, title; public int x, y, xs, ys, xc, yc, fill, flags; public short show, cb2; public IntPtr r2, hIn, hOut, hErr; }
        [StructLayout(LayoutKind.Sequential)] struct SIEX { public SI s; public IntPtr attr; } [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr hP, hT; public int pid, tid; } [StructLayout(LayoutKind.Sequential)] struct SA { public int n; public IntPtr sd; public int inherit; } [StructLayout(LayoutKind.Sequential)] struct SIDATTR { public IntPtr sid; public uint attr; }
        [StructLayout(LayoutKind.Sequential)] struct BASIC { public long perProc, perJob; public uint flags; public UIntPtr min, max; public uint active; public UIntPtr aff; public uint prio, sched; } [StructLayout(LayoutKind.Sequential)] struct IOC { public ulong a, b, c, d, e, f; } [StructLayout(LayoutKind.Sequential)] struct EXT { public BASIC b; public IOC io; public UIntPtr procMem, jobMem, peakProc, peakJob; } [StructLayout(LayoutKind.Sequential)] struct ACCT { public long user, kernel, pu, pk; public uint faults, total, active, term; }
        const string K = "kernel32.dll", A = "advapi32.dll";
        [DllImport(K, SetLastError = true)] static extern bool CreatePipe(out IntPtr r, out IntPtr w, ref SA sa, int n); [DllImport(K)] static extern bool SetHandleInformation(IntPtr h, int mask, int f); [DllImport(K)] static extern bool CloseHandle(IntPtr h); [DllImport(K)] static extern IntPtr GetCurrentProcess(); [DllImport(K)] static extern int ResumeThread(IntPtr h); [DllImport(K)] static extern bool TerminateProcess(IntPtr h, uint c); [DllImport(K)] static extern int WaitForSingleObject(IntPtr h, int ms); [DllImport(K)] static extern bool GetExitCodeProcess(IntPtr h, out int c);
        [DllImport(K, CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr a, string n); [DllImport(K, SetLastError = true)] static extern bool SetInformationJobObject(IntPtr j, int cls, IntPtr p, int n); [DllImport(K, SetLastError = true)] static extern bool QueryInformationJobObject(IntPtr j, int cls, IntPtr p, int n, IntPtr ret); [DllImport(K, SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p); [DllImport(K)] static extern bool TerminateJobObject(IntPtr j, uint c);
        [DllImport(K, SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr l, int c, int f, ref IntPtr size); [DllImport(K, SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr l, uint f, IntPtr a, IntPtr v, IntPtr n, IntPtr p, IntPtr r); [DllImport(K)] static extern void DeleteProcThreadAttributeList(IntPtr l); [DllImport(K)] static extern IntPtr LocalFree(IntPtr p);
        [DllImport(A, SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint acc, out IntPtr t); [DllImport(A, SetLastError = true)] static extern bool CreateRestrictedToken(IntPtr t, uint f, uint a, IntPtr b, uint c, IntPtr d, uint e, IntPtr g, out IntPtr n); [DllImport(A, SetLastError = true)] static extern bool SetTokenInformation(IntPtr t, int cls, ref SIDATTR i, int n); [DllImport(A, SetLastError = true, CharSet = CharSet.Unicode)] static extern bool ConvertStringSidToSid(string s, out IntPtr sid); [DllImport(A)] static extern int GetLengthSid(IntPtr s);
        [DllImport(A, SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcessAsUser(IntPtr t, string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inh, uint f, IntPtr env, string cwd, ref SIEX si, out PI pi);

        IntPtr job, hProc; readonly object gate = new object(); public int Pid; public Action<string, bool> Line; Thread[] rd = new Thread[2]; bool disposed;
        static void Ok(bool b, string w) { if (!b) throw new Win32Exception(Marshal.GetLastWin32Error(), "Az izoláció nem állítható be (" + w + ", hiba " + Marshal.GetLastWin32Error() + ")"); }
        static void SetJob(IntPtr j, int cls, object o) { int n = Marshal.SizeOf(o); IntPtr p = Marshal.AllocHGlobal(n); try { Marshal.StructureToPtr(o, p, false); Ok(SetInformationJobObject(j, cls, p, n), "job"); } finally { Marshal.FreeHGlobal(p); } }

        public void Start(string cmdLine, string cwd, SortedDictionary<string, string> env, int memMb, int maxProc)
        {
            job = CreateJobObject(IntPtr.Zero, null); Ok(job != IntPtr.Zero, "job"); EXT x = new EXT(); x.b.flags = 0x2000 | 0x200 | 0x8 | 0x400; x.b.active = (uint)maxProc; x.jobMem = (UIntPtr)((ulong)memMb << 20); SetJob(job, 9, x); SetJob(job, 4, (uint)(0x2 | 0x4 | 0x8 | 0x10 | 0x40 | 0x80));      // KILL_ON_CLOSE, memória, darabszám; vágólap, rendszerbeállítás, kiléptetés tiltva
            IntPtr tok = IntPtr.Zero, low = IntPtr.Zero, sid = IntPtr.Zero, or = IntPtr.Zero, ow = IntPtr.Zero, er = IntPtr.Zero, ew = IntPtr.Zero, ir = IntPtr.Zero, iw = IntPtr.Zero, al = IntPtr.Zero, hl = IntPtr.Zero, eb = IntPtr.Zero;
            try
            {
                Ok(OpenProcessToken(GetCurrentProcess(), 0x2 | 0x1 | 0x8 | 0x80, out tok), "token"); Ok(CreateRestrictedToken(tok, 0x1 | 0x4, 0, IntPtr.Zero, 0, IntPtr.Zero, 0, IntPtr.Zero, out low), "korlátozott token"); Ok(ConvertStringSidToSid("S-1-16-4096", out sid), "sid"); SIDATTR sa0 = new SIDATTR { sid = sid, attr = 0x20 }; Ok(SetTokenInformation(low, 25, ref sa0, Marshal.SizeOf(typeof(SIDATTR)) + GetLengthSid(sid)), "integritási szint");
                SA sa = new SA { n = Marshal.SizeOf(typeof(SA)), inherit = 1 }; Ok(CreatePipe(out or, out ow, ref sa, 0) && CreatePipe(out er, out ew, ref sa, 0) && CreatePipe(out ir, out iw, ref sa, 0), "cső"); SetHandleInformation(or, 1, 0); SetHandleInformation(er, 1, 0); SetHandleInformation(iw, 1, 0);
                IntPtr size = IntPtr.Zero; InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size); al = Marshal.AllocHGlobal(size); Ok(InitializeProcThreadAttributeList(al, 1, 0, ref size), "attr"); hl = Marshal.AllocHGlobal(IntPtr.Size * 3); Marshal.WriteIntPtr(hl, 0, ir); Marshal.WriteIntPtr(hl, IntPtr.Size, ow); Marshal.WriteIntPtr(hl, IntPtr.Size * 2, ew); Ok(UpdateProcThreadAttribute(al, 0, (IntPtr)0x20002, hl, (IntPtr)(IntPtr.Size * 3), IntPtr.Zero, IntPtr.Zero), "attr");      // csak ez a három leíró öröklődik
                StringBuilder sb = new StringBuilder(); foreach (KeyValuePair<string, string> kv in env) sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\0'); sb.Append('\0'); eb = Marshal.StringToHGlobalUni(sb.ToString());
                SIEX si = new SIEX(); si.s.cb = Marshal.SizeOf(typeof(SIEX)); si.s.flags = 0x100; si.s.hIn = ir; si.s.hOut = ow; si.s.hErr = ew; si.attr = al; PI pi;
                Ok(CreateProcessAsUser(low, null, new StringBuilder(cmdLine), IntPtr.Zero, IntPtr.Zero, true, 0x4 | 0x400 | 0x08000000 | 0x80000, eb, cwd, ref si, out pi), "indítás"); hProc = pi.hP; Pid = pi.pid;
                if (!AssignProcessToJobObject(job, pi.hP)) { int e = Marshal.GetLastWin32Error(); TerminateProcess(pi.hP, 1); CloseHandle(pi.hT); throw new Win32Exception(e, "A folyamat nem zárható a Job Objectbe."); } ResumeThread(pi.hT); CloseHandle(pi.hT);      // felfüggesztve indul, így a korlátok előtt semmi nem fut le
                rd[0] = Pump(or, false); rd[1] = Pump(er, true); or = er = IntPtr.Zero;
            }
            finally { foreach (IntPtr h in new IntPtr[] { tok, low, or, ow, er, ew, ir, iw }) if (h != IntPtr.Zero) CloseHandle(h); if (sid != IntPtr.Zero) LocalFree(sid); if (al != IntPtr.Zero) { DeleteProcThreadAttributeList(al); Marshal.FreeHGlobal(al); } if (hl != IntPtr.Zero) Marshal.FreeHGlobal(hl); if (eb != IntPtr.Zero) Marshal.FreeHGlobal(eb); }
        }
        Thread Pump(IntPtr h, bool err)
        {
            FileStream fs = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(h, true), FileAccess.Read, 4096, false); Thread t = new Thread(delegate () { try { using (StreamReader r = new StreamReader(fs, new UTF8Encoding(false))) { string l; while ((l = r.ReadLine()) != null) if (Line != null) Line(l, err); } } catch { } }) { IsBackground = true }; t.Start(); return t;
        }
        public bool Running { get { return hProc != IntPtr.Zero && WaitForSingleObject(hProc, 0) != 0; } }
        public int ExitCode { get { int c; return GetExitCodeProcess(hProc, out c) ? c : -1; } }
        public List<int> Pids() { List<int> l = new List<int>(); lock (gate) { if (disposed) return l; int n = 8 + 512 * IntPtr.Size; IntPtr p = Marshal.AllocHGlobal(n); try { if (QueryInformationJobObject(job, 3, p, n, IntPtr.Zero)) { int c = Marshal.ReadInt32(p, 4); for (int i = 0; i < c; i++) l.Add((int)Marshal.ReadIntPtr(p, 8 + i * IntPtr.Size)); } } finally { Marshal.FreeHGlobal(p); } } return l; }
        public double CpuSeconds() { lock (gate) { if (disposed) return 0; int n = Marshal.SizeOf(typeof(ACCT)); IntPtr p = Marshal.AllocHGlobal(n); try { if (!QueryInformationJobObject(job, 1, p, n, IntPtr.Zero)) return 0; ACCT a = (ACCT)Marshal.PtrToStructure(p, typeof(ACCT)); return (a.user + a.kernel) / 1e7; } finally { Marshal.FreeHGlobal(p); } } }
        public void Kill() { lock (gate) if (!disposed && job != IntPtr.Zero) TerminateJobObject(job, 1); }
        /// <summary>A kimenet végének megvárása a kilépés után.</summary>
        public void Drain() { foreach (Thread t in rd) if (t != null) t.Join(1500); }
        public void Dispose() { Kill(); Drain(); lock (gate) { if (disposed) return; disposed = true; if (hProc != IntPtr.Zero) CloseHandle(hProc); if (job != IntPtr.Zero) CloseHandle(job); } }
    }
}

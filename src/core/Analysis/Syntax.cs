// Szintaxis-ellenőrzés: a Python és a Node saját értelmezője csak ELEMZI a fájlokat, nem futtatja őket.
using System;
using System.Collections.Generic;
using System.Text;

namespace Mantis.Core
{
    public class SyntaxModule : IScanModule
    {
        public string Id { get { return "syntax"; } } public string Name { get { return "Szintaxis"; } }
        const string Py = "import sys,ast,json,warnings\nwarnings.simplefilter('ignore')\nfor p in sys.stdin.buffer.read().decode('utf-8-sig').split('\\n'):\n  if not p: continue\n  try:\n    ast.parse(open(p,'rb').read(),p)\n  except SyntaxError as e: print(json.dumps([p,e.lineno or 0,e.msg]))\n  except OSError: pass\n  except Exception as e: print(json.dumps([p,0,str(e)]))\n";
        const string Js = @"const fs=require('fs'),vm=require('vm'),m=require('module');process.removeAllListeners('warning');process.on('warning',()=>{});
for(const p of fs.readFileSync(0,'utf8').replace(/^\uFEFF/,'').split('\n')){if(!p)continue;let s;try{s=fs.readFileSync(p,'utf8')}catch(x){continue}s=s.replace(/^\uFEFF/,'').replace(/^#!.*/,'');let e=null,l=0;
const at=x=>{const k=/:(\d+)\r?\n/.exec(String(x.stack));return k?+k[1]:0};
if(/\.[mc]?ts$/.test(p)){if(!m.stripTypeScriptTypes)continue;try{m.stripTypeScriptTypes(s,{mode:'transform'})}catch(x){if(x.code==='ERR_INVALID_TYPESCRIPT_SYNTAX'&&!/decorator/i.test(x.message)){e=x;const k=/:(\d+)/.exec(String(x.stack).split('\n')[0]);l=k?+k[1]:0}}}
else{try{new vm.Script(m.wrap(s),{filename:'f.js'})}catch(x){e=x;l=at(x);if(!/\.cjs$/.test(p)){try{new vm.SourceTextModule(s,{identifier:'f.js'});e=null}catch(y){if(/\b(import|export|await)\b/.test(s)||/\.mjs$/.test(p)){e=y;l=at(y)}}}}
if(e&&(/Unexpected token '<'/.test(e.message)||/@flow/.test(s)))e=null}
if(e)console.log(JSON.stringify([p,l,e.message.split('\n')[0]]))}";

        public string Run(ScanContext c)
        {
            List<string> note = new List<string>(); int n = 0; Dictionary<string, SourceFile> by = new Dictionary<string, SourceFile>(StringComparer.OrdinalIgnoreCase); StringBuilder py = new StringBuilder(), js = new StringBuilder(); int pc = 0, jc = 0;
            foreach (SourceFile f in c.Files.All)
            {
                if (!f.Text || f.Minified) continue; by[f.Full] = f; if (f.Ext == ".py") { py.Append(f.Full + "\n"); pc++; } else if (f.Ext == ".js" || f.Ext == ".mjs" || f.Ext == ".cjs" || f.Ext == ".ts" || f.Ext == ".mts") { js.Append(f.Full + "\n"); jc++; }
                else if (f.Ext == ".json" && f.Size < 500000 && f.Name != "package-lock.json" && !f.Rel.Contains(".vscode/")) { n++; try { Json.Parse(Json.Relax(f.ReadAll())); } catch (Exception ex) { if (f.ReadAll().Trim().Length > 0 && f.Name != "package.json") Err(c, f, 0, Util.Trunc(ex.Message, 120), Severity.Medium); } f.Release(); }
            }
            if (pc > 0) { string t = Tools.Find("python"); if (t == null) note.Add("Python nincs telepítve"); else { Parse(c, by, Tools.Run(t, "-I -S -c \"exec(bytes.fromhex('" + Util.Hex(Encoding.UTF8.GetBytes(Py), int.MaxValue) + "'))\"", py.ToString(), 120000)); n += pc; } }
            if (jc > 0) { string t = Tools.Find("node"); if (t == null) note.Add("Node.js nincs telepítve"); else { Parse(c, by, Tools.Run(t, "--no-warnings --experimental-vm-modules -e \"eval(Buffer.from('" + Convert.ToBase64String(Encoding.UTF8.GetBytes(Js)) + "','base64').toString())\"", js.ToString(), 120000)); n += jc; } }
            foreach (string s in note) c.Project.Notes.Add("Szintaxis-ellenőrzés kimaradt: " + s); return n + " fájl" + (note.Count > 0 ? "; " + string.Join(", ", note.ToArray()) : "");
        }
        static void Parse(ScanContext c, Dictionary<string, SourceFile> by, string o) { foreach (string l in o.Split('\n')) { if (l.Trim().Length == 0) continue; List<object> a = Json.List(Json.Parse(l)); SourceFile f; if (by.TryGetValue(Convert.ToString(a[0]), out f)) Err(c, f, Convert.ToInt32(a[1]), Convert.ToString(a[2]), Severity.High); } }
        static void Err(ScanContext c, SourceFile f, int line, string msg, Severity s) { string[] l = f.Lines(); bool t = FileSet.IsTest(f.Rel); c.Add(new Finding { RuleId = "code.syntax", Category = Category.CodeError, Severity = t ? Severity.Low : s, File = f.Rel, Line = line, Title = "Szintaktikai hiba", Detail = "Az értelmező üzenete: " + msg, Fix = "Javítsd a jelzett sort: a fájl így betölteni sem fog.", Snippet = line > 0 && line <= l.Length ? SecretModule.MaskLine(Util.Trunc(l[line - 1].Trim(), 200)) : "" }); }
    }
}

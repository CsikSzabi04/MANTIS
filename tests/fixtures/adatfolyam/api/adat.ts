import { createClient } from '@supabase/supabase-js';
const supabase = createClient(process.env.SUPABASE_URL!, process.env.SUPABASE_ANON_KEY!);
export async function GET(request: Request): Promise<Response> {
  const q = new URL(request.url).searchParams.get('q') ?? '';
  const { data } = await supabase.from('jatekos').select('*').or(`nev.eq.${q},becenev.eq.${q}`); // RES: js.postgrest-filter
  const biztos = await supabase.from('jatekos').select('*').eq('nev', q);
  return Response.json({ data, biztos });
}
export async function POST(request: Request) {
  const { cim } = await request.json();
  const v = await fetch(cim); // RES: js.ssrf
  return new Response(`<p>${cim}</p>`, { status: v.status, headers: { 'content-type': 'text/html' } }); // RES: js.xss
}

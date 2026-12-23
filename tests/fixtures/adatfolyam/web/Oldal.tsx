import { useEffect, useState } from 'react';
import { supabase } from './kliens';
const ALAP = '<b>rögzített</b>';
function Hozzaszolas({ html }: { html: string }) {
  return <div dangerouslySetInnerHTML={{ __html: html }} />; // RES: react.dangerous-html
}
function Ikon({ svg }: { svg: string }) { return <span dangerouslySetInnerHTML={{ __html: svg }} />; }
export function Oldal() {
  const [uzenet, setUzenet] = useState('');
  useEffect(() => { supabase.from('uzenet').select('*').single().then(({ data }) => setUzenet(data.szoveg)); }, []);
  const vissza = new URLSearchParams(location.search).get('vissza') ?? '/';
  return (<main>
    <Hozzaszolas html={uzenet} />
    <Ikon svg={ALAP} />
    <p>{uzenet}</p>
    <a href={vissza}>Vissza</a> {/* RES: js.js-url */}
    <a href={'/lista?o=' + vissza}>Lista</a>
  </main>);
}

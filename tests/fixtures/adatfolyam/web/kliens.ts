import { createClient } from '@supabase/supabase-js';
export const supabase = createClient(import.meta.env.VITE_SUPABASE_URL, import.meta.env.VITE_SUPABASE_ANON_KEY);
export function belep(token: string) { localStorage.setItem('access_token', token); }
export function ment(jelszo: string) {
  localStorage.setItem('mentett', jelszo); // RES: leak.storage
}
window.addEventListener('message', (e) => { // RES: js.message-origin
  document.getElementById('x')!.innerHTML = e.data; // RES: js.xss
});
window.addEventListener('message', (e) => { if (e.origin !== 'https://sajat.hu') return; document.getElementById('x')!.innerHTML = e.data; });

import { createClient } from '@supabase/supabase-js';
const supabase = createClient('https://pelda.supabase.co', window.KULCS);
export async function finish(user, coins) {
  await supabase.from('profiles').update({ coins }).eq('id', user.id); // RES: logic.client-write
  await supabase.from('profiles').update({ nickname: user.nick }).eq('id', user.id);
  await supabase.from('scores').insert({ user_id: user.id, score: window.pont }); // RES: logic.client-write
  await supabase.from('vedett').update({ coins }).eq('id', user.id);
  await supabase.rpc('finish_run', { run: user.run });
}
export const admin = localStorage.getItem('is_admin') === 'true'; // RES: logic.client-trust
export const tema = localStorage.getItem('theme');

create table public.messages (id uuid primary key, user_id uuid not null, role text not null check (role in ('system', 'user', 'assistant')), content text);
alter table public.messages enable row level security;
create policy "own" on public.messages for all using (auth.uid() = user_id) with check (auth.uid() = user_id);
create table public.api_keys (user_id uuid primary key, key_hash text unique, used_today int not null default 0);
alter table public.api_keys enable row level security;
create function public.use_api_key(p_key text) returns boolean language plpgsql security definer set search_path = '' as $$
declare r public.api_keys;
begin
  select * into r from public.api_keys where key_hash = encode(sha256(convert_to(p_key, 'UTF8')), 'hex') for update;
  if not found then return false; end if;
  update public.api_keys set used_today = r.used_today + 1 where user_id = r.user_id; return true;
end; $$;
create function public.heartbeat() returns void language sql security definer set search_path = '' as $$ insert into public.beat (id) values (1) on conflict do nothing $$;
revoke all on function public.use_api_key(text) from public, anon, authenticated;
revoke all on function public.heartbeat() from public, anon, authenticated;
grant execute on function public.use_api_key(text) to anon, authenticated;
grant execute on function public.heartbeat() to anon;

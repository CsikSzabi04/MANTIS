create table public.notes (id uuid primary key, body text);
create table public.profiles (id uuid primary key, name text, role text default 'user');
alter table public.profiles enable row level security;
create policy "own" on public.profiles for update to authenticated using (auth.uid() = id) with check (auth.uid() = id);
create table public.posts (id bigint primary key, user_id uuid, body text);
alter table public.posts enable row level security;
create policy "edit any" on public.posts for update to authenticated using (true);
create function public.wipe_posts() returns void language sql security definer as $$ delete from public.posts; $$;
create view public.all_posts as select * from public.posts;
create function public.find(q text) returns setof public.posts language plpgsql as $$
begin
  return query execute 'select * from public.posts where body like ''%' || q || '%''';
end $$;
create table public.safe (id bigint primary key, owner uuid);
alter table public.safe enable row level security;
create policy "mine" on public.safe for all to authenticated using ((select auth.uid()) = owner) with check ((select auth.uid()) = owner);
create function public.ok_fn() returns void language sql security definer set search_path = '' as $$ select 1; $$;
revoke execute on function public.ok_fn() from public, anon, authenticated;

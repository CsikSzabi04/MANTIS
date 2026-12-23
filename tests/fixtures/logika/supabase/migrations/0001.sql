create table public.profiles (id uuid primary key, nickname text, coins int default 0);
alter table public.profiles enable row level security;
create policy "sajat" on public.profiles for update to authenticated using ((select auth.uid()) = id) with check ((select auth.uid()) = id);
create table public.scores (id bigint, user_id uuid, score int);
alter table public.scores enable row level security;
create policy "uj" on public.scores for insert to authenticated with check ((select auth.uid()) = user_id);
create table public.vedett (id uuid primary key, coins int, nickname text);
alter table public.vedett enable row level security;
create policy "sajat" on public.vedett for update to authenticated using ((select auth.uid()) = id) with check ((select auth.uid()) = id);
revoke update on public.vedett from authenticated;
grant update (nickname) on public.vedett to authenticated;
create function public.buy(cost int) returns void language plpgsql security definer set search_path = '' as $$
declare v int;
begin
  select coins into v from public.profiles where id = auth.uid(); -- RES: logic.race
  if v < cost then raise exception 'kevés'; end if;
  update public.profiles set coins = v - cost where id = auth.uid();
end $$;
create function public.buy_ok(cost int) returns void language plpgsql security definer set search_path = '' as $$
declare v int;
begin
  select coins into v from public.profiles where id = auth.uid() for update;
  update public.profiles set coins = v - cost where id = auth.uid();
end $$;

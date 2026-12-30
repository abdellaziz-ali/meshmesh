create table if not exists shares (
  id uuid primary key,
  key_hash bytea not null,
  name text not null,
  owner text not null,
  content jsonb not null,           -- the whole share, as the app sent it
  summary jsonb not null,           -- what the list shows of it
  created_at timestamptz not null,
  updated_at timestamptz not null,
  hidden boolean not null default false,   -- reported, waiting for a review
  trusted boolean not null default false,  -- reviewed: reports do nothing until it changes
  removed boolean not null default false   -- by the owner of the gallery; the words are gone, the id stays
);
create index if not exists shares_newest on shares (updated_at desc, id desc) where not hidden and not removed;

create table if not exists reports (
  share_id uuid not null references shares (id) on delete cascade,
  reporter_hash bytea not null,
  primary key (share_id, reporter_hash)
);

-- Counted apart from the shares, so deleting one does not give its place in the day back.
create table if not exists days (day date primary key, made int not null);

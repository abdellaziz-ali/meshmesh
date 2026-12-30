// What a share may look like. Everything that is not known here is refused.
export class Bad extends Error {}

export const MAX_NAME = 24;
const MAX_PET = 14, MAX_ISLANDS = 12, MAX_PETS = 4;

type Check = (value: unknown) => unknown;

// Control characters, and the invisible ones that change the direction of text or make a name look empty.
const UNSEEN = /[\u0000-\u001f\u007f-\u009f\u061c\u200b\u200e\u200f\u2028\u2029\u202a-\u202e\u2060\u2066-\u2069\ufeff]/g;

const text = (min: number, max: number): Check => (value) => {
  // Half an emoji cannot be stored.
  if (typeof value !== "string" || !value.isWellFormed()) throw new Bad();
  const clean = value.replace(UNSEEN, "").trim();
  if (clean.length < min || clean.length > max) throw new Bad();
  return clean;
};
// A choice from a list. Only its form is checked, so a new animal does not need a new version of the service.
const word: Check = (value) => {
  if (typeof value !== "string" || !/^[A-Za-z][A-Za-z0-9]{0,19}$/.test(value)) throw new Bad();
  return value;
};
const flag: Check = (value) => {
  if (typeof value !== "boolean") throw new Bad();
  return value;
};
const number = (min: number, max: number): Check => (value) => {
  if (typeof value !== "number" || !(value >= min && value <= max)) throw new Bad();
  return value;
};
const whole = (min: number, max: number): Check => (value) => {
  if (!Number.isInteger(value)) throw new Bad();
  return number(min, max)(value);
};
const orNull = (check: Check): Check => (value) => (value === null ? null : check(value));
const list = (min: number, max: number, check: Check): Check => (value) => {
  if (!Array.isArray(value) || value.length < min || value.length > max) throw new Bad();
  return value.map(check);
};
const fields = (known: Record<string, Check>, needed: string[] = []): Check => (value) => {
  if (typeof value !== "object" || value === null || Array.isArray(value)) throw new Bad();
  const clean: Record<string, unknown> = {};
  for (const [name, inner] of Object.entries(value)) {
    if (!Object.hasOwn(known, name)) throw new Bad();
    clean[name] = known[name](inner);
  }
  if (needed.some((name) => !Object.hasOwn(clean, name))) throw new Bad();
  return clean;
};

const pet = fields({ Species: word, Name: text(0, MAX_PET), Coat: orNull(whole(0, 2147483647)) }, ["Species"]);
const island = fields(
  {
    Id: whole(1, MAX_ISLANDS), Shown: flag, Tool: word, Pets: list(0, MAX_PETS, pet), Sky: word, Tint: word, Size: word, Scale: orNull(number(0.7, 1.75)),
    Opacity: number(0.4, 1), Sound: flag, Bar: flag, FocusMinutes: whole(1, 600), BreakMinutes: whole(1, 600),
    ZekrEvery: whole(0, 600), Azkar: fields({ Group: whole(0, 132), Minutes: whole(1, 600) }),
  },
  ["Tool", "Pets"],
);
const share = fields(
  {
    Name: text(1, MAX_NAME), Owner: text(1, MAX_NAME),
    Version: (value) => {
      if (typeof value !== "string" || !/^\d{1,5}(\.\d{1,5}){1,3}$/.test(value)) throw new Bad();
      return value;
    },
    Islands: list(1, MAX_ISLANDS, island),
    Party: fields({ Blast: word, Hours: number(0.25, 24), Once: flag, From: word, Sound: flag }),
  },
  ["Name", "Owner", "Version", "Islands", "Party"],
);

export interface Share {
  Name: string;
  Owner: string;
  Version: string;
  Islands: { Tool: string; ZekrEvery?: number; Pets: { Species: string }[] }[];
  Party: Record<string, unknown>;
}

/** A clean copy, or Bad. */
export const readShare = (value: unknown) => share(value) as Share;

export const summaryOf = (s: Share) => ({
  Islands: s.Islands.length,
  Pets: [...new Set(s.Islands.flatMap((i) => i.Pets.map((p) => p.Species)))],
  Azkar: s.Islands.some((i) => i.Tool === "Azkar" || (i.ZekrEvery ?? 0) > 0),
  Version: s.Version,
});

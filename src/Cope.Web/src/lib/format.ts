const mapNames: Record<string, string> = {
  ancient: "Ancient",
  anubis: "Anubis",
  cache: "Cache",
  dust2: "Dust II",
  inferno: "Inferno",
  italy: "Italy",
  mirage: "Mirage",
  nuke: "Nuke",
  office: "Office",
  overpass: "Overpass",
  train: "Train",
  vertigo: "Vertigo",
};

export function prettyMap(map: string): string {
  if (map === "Multiple maps") {
    return map;
  }

  const key = map.replace(/^(de|cs)_/, "").toLowerCase();
  return mapNames[key] ?? key.replace(/_/g, " ");
}

export function formatInt(value: number): string {
  return value.toLocaleString("en-US");
}

export function formatPercent(value: number | null): string {
  return value === null ? "—" : `${value.toFixed(1)}%`;
}

export function formatSpeed(value: number | null): string {
  return value === null ? "—" : `${Math.round(value).toLocaleString("en-US")}`;
}

export function formatApm(value: number | null): string {
  return value === null ? "—" : value.toFixed(1);
}

export function formatDecimal(value: number | null, digits = 2): string {
  return value === null ? "—" : value.toFixed(digits);
}

export function formatDuration(seconds: number): string {
  if (!Number.isFinite(seconds) || seconds <= 0) return "—";
  const total = Math.round(seconds);
  const minutes = Math.floor(total / 60);
  const rest = total % 60;
  return `${minutes}:${rest.toString().padStart(2, "0")}`;
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(0)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function formatParseTime(milliseconds: number): string {
  return milliseconds < 1000
    ? `${milliseconds} ms`
    : `${(milliseconds / 1000).toFixed(1)} s`;
}

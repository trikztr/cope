import type { PlayerStats } from "../types";
import { valueFor, type Column } from "./columns";

function number(value: number | null, decimals = 2): string {
  return value === null || !Number.isFinite(value) ? "" : value.toFixed(decimals);
}

function escapeCell(value: string): string {
  if (/[",\r\n]/.test(value)) {
    return `"${value.replace(/"/g, '""')}"`;
  }

  return value;
}

function formatCell(column: Column, player: PlayerStats): string {
  const value = valueFor(player, column.key);

  if (value === null) return "";

  switch (column.kind) {
    case "percent":
    case "speed":
    case "decimal":
      return number(value as number, 2);
    case "apm":
      return number(value as number, 1);
    case "int":
      return String(value);
    default:
      return String(value);
  }
}

export function buildCsv(players: PlayerStats[], columns: Column[]): string {
  const headers = columns.map((column) =>
    column.unit ? `${column.label} (${column.unit})` : column.label,
  );
  const rows = players.map((player) =>
    columns.map((column) => formatCell(column, player)),
  );

  const lines = [headers, ...rows].map((row) =>
    row.map((cell) => escapeCell(cell)).join(","),
  );

  // BOM keeps Excel from mangling player names with non-ASCII characters.
  return `\uFEFF${lines.join("\r\n")}\r\n`;
}

export function downloadCsv(
  players: PlayerStats[],
  columns: Column[],
  fileName: string,
): void {
  const csv = buildCsv(players, columns);
  const blob = new Blob([csv], { type: "text/csv;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement("a");
  anchor.href = url;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  URL.revokeObjectURL(url);
}

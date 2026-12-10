import type { PlayerStats } from "../types";

export type SortKey =
  | "name"
  | "team"
  | "demos"
  | "duels"
  | "won"
  | "winPercent"
  | "shotsFired"
  | "shotsHit"
  | "shotsMissed"
  | "hitPercent"
  | "inaccurateShots"
  | "accuracyPercent"
  | "missedPerDuel"
  | "wonDuelAccuracyPercent"
  | "lostDuelAccuracyPercent"
  | "inaccuratePercent"
  | "inaccurateHitPercent"
  | "firstShotInaccuratePercent"
  | "firstShotSpeedAvg"
  | "firstShotStoppedPercent"
  | "avgSpeed2s"
  | "apm";

export type ColumnKind = "text" | "int" | "percent" | "speed" | "apm" | "decimal";

export interface Column {
  key: SortKey;
  label: string;
  unit?: string;
  hint: string;
  kind: ColumnKind;
  width: number;
  mandatory?: boolean;
}

export const columns: Column[] = [
  {
    key: "team",
    label: "Team",
    hint: "Team A = players first seen on CT; Team B = players first seen on T. Mixed means the player appears in more than one demo.",
    kind: "text",
    width: 104,
    mandatory: true,
  },
  {
    key: "name",
    label: "Player",
    hint: "Player name",
    kind: "text",
    width: 220,
    mandatory: true,
  },
  {
    key: "demos",
    label: "Demos",
    hint: "Number of uploaded demos that include this player",
    kind: "int",
    width: 76,
  },
  {
    key: "duels",
    label: "Duels",
    hint: "Kills + deaths. Suicides are excluded.",
    kind: "int",
    width: 80,
  },
  {
    key: "won",
    label: "Duels won",
    hint: "Kills won in those duels",
    kind: "int",
    width: 96,
  },
  {
    key: "winPercent",
    label: "Duel win %",
    hint: "Duels won ÷ duels",
    kind: "percent",
    width: 104,
  },
  {
    key: "shotsFired",
    label: "Shots fired",
    hint: "Gun bullets fired",
    kind: "int",
    width: 96,
  },
  {
    key: "shotsHit",
    label: "Shots hit",
    hint: "Shots that dealt damage. A shotgun blast counts once.",
    kind: "int",
    width: 88,
  },
  {
    key: "shotsMissed",
    label: "Shots missed",
    hint: "Shots that dealt no damage",
    kind: "int",
    width: 96,
  },
  {
    key: "hitPercent",
    label: "Hit %",
    hint: "Shots hit ÷ shots fired, across all gun shots",
    kind: "percent",
    width: 84,
  },
  {
    key: "inaccurateShots",
    label: "Inaccurate shots (count)",
    hint: "Count of shots above 34% of the weapon's max speed",
    kind: "int",
    width: 140,
  },
  {
    key: "accuracyPercent",
    label: "Accuracy %",
    hint: "Shots hit ÷ shots fired in the 5 seconds before each kill/death (all duels)",
    kind: "percent",
    width: 104,
  },
  {
    key: "missedPerDuel",
    label: "Missed shots per duel",
    hint: "Shots missed ÷ duels",
    kind: "decimal",
    width: 136,
  },
  {
    key: "wonDuelAccuracyPercent",
    label: "Accuracy in won duels",
    hint: "Accuracy in the 5 seconds before kills you won",
    kind: "percent",
    width: 144,
  },
  {
    key: "lostDuelAccuracyPercent",
    label: "Accuracy in lost duels",
    hint: "Accuracy in the 5 seconds before deaths you lost",
    kind: "percent",
    width: 144,
  },
  {
    key: "inaccuratePercent",
    label: "Inaccurate shot %",
    hint: "Shots fired above 34% of the weapon's max speed",
    kind: "percent",
    width: 136,
  },
  {
    key: "inaccurateHitPercent",
    label: "Inaccurate shots that hit %",
    hint: "Inaccurate shots that still dealt damage",
    kind: "percent",
    width: 156,
  },
  {
    key: "firstShotInaccuratePercent",
    label: "First-shot inaccuracy %",
    hint: "First shots of a burst fired while moving too fast",
    kind: "percent",
    width: 148,
  },
  {
    key: "firstShotSpeedAvg",
    label: "First-shot speed avg",
    unit: "u/s",
    hint: "Average movement speed on the first shot of a burst",
    kind: "speed",
    width: 136,
  },
  {
    key: "firstShotStoppedPercent",
    label: "First-shot stopped %",
    hint: "First shots taken while slow enough to be accurate",
    kind: "percent",
    width: 148,
  },
  {
    key: "avgSpeed2s",
    label: "Avg speed (2 s)",
    unit: "u/s",
    hint: "Average movement speed in the 2 seconds before a shot",
    kind: "speed",
    width: 124,
  },
  {
    key: "apm",
    label: "APM avg",
    hint: "Button presses and weapon switches per minute of live time alive",
    kind: "apm",
    width: 88,
  },
];

export function valueFor(player: PlayerStats, key: SortKey): string | number | null {
  return player[key];
}

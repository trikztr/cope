export interface MatchSummary {
  fileName: string;
  map: string;
  server: string;
  rounds: number;
  durationSeconds: number;
  parseMilliseconds: number;
  scoreCt: number | null;
  scoreT: number | null;
  hasUserCommands: boolean;
  demoBuild: number;
  demoCount: number;
}

export interface PlayerStats {
  name: string;
  steamId: string;
  team: string;
  isBot: boolean;
  demos: number;
  duels: number;
  won: number;
  winPercent: number | null;
  shotsFired: number;
  shotsHit: number;
  shotsMissed: number;
  hitPercent: number | null;
  inaccurateShots: number;
  accuracyPercent: number | null;
  missedPerDuel: number | null;
  wonDuelAccuracyPercent: number | null;
  lostDuelAccuracyPercent: number | null;
  inaccuratePercent: number | null;
  inaccurateHitPercent: number | null;
  firstShotInaccuratePercent: number | null;
  firstShotSpeedAvg: number | null;
  firstShotStoppedPercent: number | null;
  avgSpeed2s: number | null;
  apm: number | null;
}

export interface MatchAnalysis {
  match: MatchSummary;
  players: PlayerStats[];
  warnings: string[];
}

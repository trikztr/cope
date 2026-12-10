<script setup lang="ts">
import { computed, reactive, ref, watch } from "vue";
import type { PlayerStats } from "../types";
import {
  columns,
  valueFor,
  type Column,
  type SortKey,
} from "../lib/columns";
import {
  formatApm,
  formatDecimal,
  formatInt,
  formatPercent,
  formatSpeed,
} from "../lib/format";

const props = defineProps<{
  players: PlayerStats[];
}>();

const sortKey = ref<SortKey>("duels");
const sortDirection = ref<"asc" | "desc">("desc");
const teamFilter = ref("all");
const playerQuery = ref("");
const columnsOpen = ref(false);
const playerMenuOpen = ref(false);
const activeSuggestion = ref(-1);

const visible = reactive(
  Object.fromEntries(columns.map((column) => [column.key, true])) as Record<
    SortKey,
    boolean
  >,
);

const teamOptions = computed(() =>
  [...new Set(props.players.map((player) => player.team))]
    .filter((team) => team !== "—")
    .sort((left, right) => left.localeCompare(right)),
);

const teamPlayers = computed(() =>
  teamFilter.value === "all"
    ? props.players
    : props.players.filter((player) => player.team === teamFilter.value),
);

const suggestions = computed(() => {
  const query = playerQuery.value.trim().toLowerCase();
  return teamPlayers.value
    .filter((player) => query.length === 0 || player.name.toLowerCase().includes(query))
    .slice(0, 12);
});

const matchingPlayers = computed(() => {
  const query = playerQuery.value.trim().toLowerCase();
  if (query.length === 0) return [];
  return teamPlayers.value.filter((player) =>
    player.name.toLowerCase().includes(query),
  );
});

const hasSelectedTeam = computed(() => teamFilter.value !== "all");
const hasSelectedPlayer = computed(
  () =>
    hasSelectedTeam.value &&
    playerQuery.value.trim().length > 0 &&
    matchingPlayers.value.length === 1,
);
// Hiding Team/Player only makes sense once a single team and a single player are selected.
const canHideIdentity = computed(
  () => hasSelectedTeam.value && hasSelectedPlayer.value,
);

const visibleColumns = computed(() =>
  columns.filter((column) => isMandatory(column) || visible[column.key]),
);

const filteredRows = computed(() => {
  const query = playerQuery.value.trim().toLowerCase();

  return props.players.filter((player) => {
    if (teamFilter.value !== "all" && player.team !== teamFilter.value) {
      return false;
    }

    return query.length === 0 || player.name.toLowerCase().includes(query);
  });
});

const sortedRows = computed(() => {
  const key = sortKey.value;
  const direction = sortDirection.value === "asc" ? 1 : -1;

  return [...filteredRows.value].sort((left, right) => {
    const a = valueFor(left, key);
    const b = valueFor(right, key);

    if (a === null && b === null) {
      return left.name.localeCompare(right.name);
    }

    // Missing data always sinks to the bottom, regardless of direction.
    if (a === null) return 1;
    if (b === null) return -1;

    const comparison =
      typeof a === "number" && typeof b === "number"
        ? a - b
        : String(a).localeCompare(String(b), undefined, { sensitivity: "base" });

    if (comparison === 0) {
      return left.name.localeCompare(right.name);
    }

    return comparison * direction;
  });
});

const sortedLabel = computed(
  () => columns.find((column) => column.key === sortKey.value)?.label ?? "",
);

const hasFilters = computed(
  () => teamFilter.value !== "all" || playerQuery.value.trim().length > 0,
);

const visibleCount = computed(() => visibleColumns.value.length);
const tableMinWidth = computed(() =>
  visibleColumns.value.reduce((total, column) => total + column.width, 0),
);

function isIdentityColumn(column: Column): boolean {
  return column.key === "team" || column.key === "name";
}

function isMandatory(column: Column): boolean {
  return isIdentityColumn(column) && !canHideIdentity.value;
}

function toggleSort(key: SortKey) {
  if (sortKey.value === key) {
    sortDirection.value = sortDirection.value === "asc" ? "desc" : "asc";
    return;
  }

  sortKey.value = key;
  sortDirection.value = key === "name" || key === "team" ? "asc" : "desc";
}

function clearFilters() {
  teamFilter.value = "all";
  playerQuery.value = "";
  playerMenuOpen.value = false;
  activeSuggestion.value = -1;
}

function setColumnVisible(column: Column, value: boolean) {
  if (isMandatory(column)) return;
  if (!value && visibleColumns.value.length <= 1) return;
  visible[column.key] = value;
}

function showAllColumns() {
  for (const column of columns) {
    visible[column.key] = true;
  }
}

function openPlayerMenu() {
  playerMenuOpen.value = true;
  activeSuggestion.value = -1;
}

function onPlayerInput() {
  playerMenuOpen.value = true;
  activeSuggestion.value = -1;
}

function selectPlayer(player: PlayerStats) {
  playerQuery.value = player.name;
  playerMenuOpen.value = false;
  activeSuggestion.value = -1;
}

function clearPlayer() {
  playerQuery.value = "";
  playerMenuOpen.value = false;
  activeSuggestion.value = -1;
}

function onPlayerKeydown(event: KeyboardEvent) {
  if (event.key === "ArrowDown" || event.key === "ArrowUp") {
    event.preventDefault();
    if (!playerMenuOpen.value) {
      openPlayerMenu();
      return;
    }

    if (suggestions.value.length === 0) return;

    const delta = event.key === "ArrowDown" ? 1 : -1;
    activeSuggestion.value =
      (activeSuggestion.value + delta + suggestions.value.length) %
      suggestions.value.length;
    return;
  }

  if (event.key === "Enter" && playerMenuOpen.value) {
    event.preventDefault();
    const player = suggestions.value[activeSuggestion.value] ?? suggestions.value[0];
    if (player) selectPlayer(player);
    return;
  }

  if (event.key === "Escape") {
    playerMenuOpen.value = false;
  }

  if (event.key === "Tab") {
    playerMenuOpen.value = false;
  }
}

watch(
  () => props.players,
  () => {
    clearFilters();
  },
);

watch(teamFilter, (team) => {
  playerMenuOpen.value = false;
  activeSuggestion.value = -1;

  const query = playerQuery.value.trim();
  if (query.length === 0) return;

  const eligible = props.players.filter(
    (player) => team === "all" || player.team === team,
  );
  if (!eligible.some((player) => player.name.toLowerCase().includes(query.toLowerCase()))) {
    playerQuery.value = "";
  }
});

watch(canHideIdentity, (allowed) => {
  if (!allowed) {
    visible.team = true;
    visible.name = true;
  }
});

watch(visibleColumns, (currentColumns) => {
  if (!currentColumns.some((column) => column.key === sortKey.value)) {
    const fallback =
      currentColumns.find((column) => column.key !== "name" && column.key !== "team") ??
      currentColumns[0];

    if (fallback) {
      sortKey.value = fallback.key;
      sortDirection.value =
        fallback.key === "name" || fallback.key === "team" ? "asc" : "desc";
    }
  }
});

function formatValue(column: Column, player: PlayerStats): string {
  const value = valueFor(player, column.key);

  if (value === null) return "—";

  switch (column.kind) {
    case "percent":
      return formatPercent(value as number | null);
    case "speed":
      return formatSpeed(value as number | null);
    case "apm":
      return formatApm(value as number | null);
    case "decimal":
      return formatDecimal(value as number | null);
    case "int":
      return formatInt(value as number);
    default:
      return String(value);
  }
}

function teamDotClass(team: string): string {
  if (team === "Team A") return "bg-sky-400";
  if (team === "Team B") return "bg-amber-400";
  return "bg-zinc-500";
}

function ariaSort(column: SortKey): "ascending" | "descending" | "none" {
  if (sortKey.value !== column) return "none";
  return sortDirection.value === "asc" ? "ascending" : "descending";
}

defineExpose({
  getRows: () => sortedRows.value,
  getColumns: () => visibleColumns.value,
});
</script>

<template>
  <section class="panel overflow-hidden rise-in">
    <div class="flex flex-wrap items-center justify-between gap-3 border-b border-[#23262d] px-4 py-3.5 sm:px-5">
      <div>
        <p class="eyebrow">Player breakdown</p>
        <h2 class="mt-0.5 text-base font-semibold tracking-tight">Aim, duels & movement</h2>
      </div>
      <div class="flex items-center gap-2 text-xs text-[#8d929d]">
        <span class="hidden sm:inline">Click a header to sort</span>
        <span class="hidden h-3 w-px bg-[#343841] sm:block"></span>
        <span class="hidden md:inline">Scroll horizontally for metrics</span>
        <span class="hidden h-3 w-px bg-[#343841] md:block"></span>
        <span>{{ props.players.length }} players</span>
      </div>
    </div>

    <div class="border-b border-[#23262d] px-4 py-3 sm:px-5">
      <div class="flex flex-wrap items-end gap-x-3 gap-y-2">
        <label class="flex flex-col gap-1">
          <span class="text-[10px] font-semibold uppercase tracking-[0.12em] text-[#6f7580]">Team</span>
          <select
            v-model="teamFilter"
            class="focus-ring h-8 min-w-[140px] rounded-lg border border-[#343841] bg-[#12151a] px-2.5 text-xs text-[#d7dae0] outline-none transition hover:border-[#444a55]"
          >
            <option value="all">All teams</option>
            <option v-for="team in teamOptions" :key="team" :value="team">
              {{ team }}
            </option>
          </select>
        </label>

        <div class="relative flex flex-col gap-1">
          <span class="text-[10px] font-semibold uppercase tracking-[0.12em] text-[#6f7580]">Player</span>
          <div class="relative">
            <svg
              viewBox="0 0 24 24"
              fill="none"
              class="pointer-events-none absolute left-2.5 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-[#6f7580]"
              aria-hidden="true"
            >
              <circle cx="10.5" cy="10.5" r="6.5" stroke="currentColor" stroke-width="1.6" />
              <path d="m15.5 15.5 4 4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
            </svg>
            <input
              v-model="playerQuery"
              type="text"
              autocomplete="off"
              spellcheck="false"
              role="combobox"
              aria-autocomplete="list"
              aria-controls="player-suggestions"
              :aria-expanded="playerMenuOpen"
              placeholder="Search player…"
              class="focus-ring h-8 w-52 rounded-lg border border-[#343841] bg-[#12151a] pl-8 pr-8 text-xs text-[#d7dae0] outline-none transition placeholder:text-[#626873] hover:border-[#444a55]"
              @focus="openPlayerMenu"
              @input="onPlayerInput"
              @keydown="onPlayerKeydown"
              @blur="playerMenuOpen = false"
            />
            <button
              v-if="playerQuery"
              type="button"
              class="focus-ring absolute right-1.5 top-1/2 flex h-5 w-5 -translate-y-1/2 items-center justify-center rounded text-[#7f8590] transition hover:bg-white/5 hover:text-[#e8eaee]"
              aria-label="Clear player filter"
              @mousedown.prevent
              @click="clearPlayer"
            >
              <svg viewBox="0 0 24 24" fill="none" class="h-3 w-3" aria-hidden="true">
                <path d="m7 7 10 10M17 7 7 17" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" />
              </svg>
            </button>

            <div
              v-if="playerMenuOpen"
              class="absolute left-0 top-full z-50 mt-1 max-h-64 w-72 overflow-y-auto overscroll-contain rounded-xl border border-[#343841] bg-[#0f1217] py-1 shadow-2xl shadow-black/60"
            >
              <button
                v-for="(player, index) in suggestions"
                :key="`${player.steamId}-${player.name}`"
                type="button"
                role="option"
                :aria-selected="activeSuggestion === index"
                class="flex w-full items-center justify-between gap-3 px-3 py-1.5 text-left text-xs transition"
                :class="
                  activeSuggestion === index
                    ? 'bg-[#f0a13a]/10 text-[#f0a13a]'
                    : 'text-[#d7dae0] hover:bg-white/[0.04]'
                "
                @mousedown.prevent="selectPlayer(player)"
              >
                <span class="truncate">{{ player.name }}</span>
                <span class="shrink-0 text-[10px] text-[#6f7580]">{{ player.team }}</span>
              </button>

              <p v-if="suggestions.length === 0" class="px-3 py-2 text-xs text-[#6f7580]">
                No players found.
              </p>
              <p
                v-else-if="teamFilter !== 'all'"
                class="border-t border-[#23262d] px-3 pb-1 pt-1.5 text-[10px] text-[#6f7580]"
              >
                Showing {{ teamFilter }} players only.
              </p>
            </div>
          </div>
        </div>

        <button
          v-if="hasFilters"
          type="button"
          class="focus-ring h-8 rounded-lg px-2 text-xs text-[#8d929d] transition hover:bg-white/5 hover:text-[#d7dae0]"
          @click="clearFilters"
        >
          Clear filters
        </button>

        <div class="ml-auto flex items-end gap-2">
          <button
            type="button"
            class="focus-ring flex h-8 items-center gap-2 rounded-lg border border-[#343841] bg-white/[0.02] px-2.5 text-xs text-[#aeb3bc] transition hover:bg-white/[0.04]"
            :aria-expanded="columnsOpen"
            @click="columnsOpen = !columnsOpen"
          >
            <svg viewBox="0 0 24 24" fill="none" class="h-3.5 w-3.5" aria-hidden="true">
              <path d="M4 6h16M7 12h10M10 18h4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
            </svg>
            Columns
            <span class="font-mono text-[10px] text-[#6f7580]">{{ visibleCount }}/{{ columns.length }}</span>
          </button>

          <span class="pb-1 text-[11px] text-[#6f7580]">
            Showing <span class="text-[#aeb3bc]">{{ sortedRows.length }}</span> of
            {{ props.players.length }}
          </span>
        </div>
      </div>

      <div
        v-if="columnsOpen"
        class="mt-3 rounded-xl border border-[#343841] bg-[#0b0d10]/70 p-3"
      >
        <div class="mb-2 flex flex-wrap items-center justify-between gap-2">
          <div>
            <p class="text-[11px] font-semibold uppercase tracking-[0.08em] text-[#8d929d]">
              Show columns
            </p>
            <p class="mt-0.5 text-[10px] text-[#6f7580]">
              <template v-if="canHideIdentity">
                Team and Player can be hidden for this single-player selection.
              </template>
              <template v-else>
                Select a team and a specific player to enable hiding Team/Player.
              </template>
            </p>
          </div>
          <button
            type="button"
            class="focus-ring rounded px-1.5 py-0.5 text-[11px] text-[#f0a13a] transition hover:bg-white/5"
            @click="showAllColumns"
          >
            Show all
          </button>
        </div>

        <div
          class="grid max-h-[60vh] grid-cols-1 gap-1 overflow-y-auto overscroll-contain pr-2 sm:grid-cols-2 lg:grid-cols-3"
        >
          <label
            v-for="column in columns"
            :key="column.key"
            class="flex cursor-pointer items-center gap-2 rounded px-1.5 py-1 text-[11px] text-[#c3c7ce] transition hover:bg-white/[0.04]"
            :class="isMandatory(column) ? 'cursor-default opacity-70' : ''"
          >
            <input
              type="checkbox"
              class="h-3.5 w-3.5 accent-[#f0a13a]"
              :checked="visible[column.key]"
              :disabled="isMandatory(column)"
              @change="setColumnVisible(column, ($event.target as HTMLInputElement).checked)"
            />
            {{ column.label }}
          </label>
        </div>
      </div>
    </div>

    <div class="max-h-[72vh] overflow-auto">
      <table
        class="w-full border-separate border-spacing-0 text-sm"
        :style="{ minWidth: `${tableMinWidth}px` }"
      >
        <thead>
          <tr>
            <th
              v-for="column in visibleColumns"
              :key="column.key"
              scope="col"
              :aria-sort="ariaSort(column.key)"
              :class="[
                'sticky top-0 z-30 border-b border-[#2b2f37] bg-[#11141a] px-3 py-2.5 font-medium text-[#9aa0aa]',
                column.key === 'name'
                  ? 'left-0 z-40 border-r border-[#2b2f37] text-left'
                  : column.kind === 'text'
                    ? 'text-left'
                    : 'text-right',
              ]"
              :style="{ minWidth: `${column.width}px` }"
            >
              <button
                type="button"
                class="focus-ring group inline-flex w-full items-center gap-1.5 rounded px-1 py-0.5 transition hover:text-[#e8eaee]"
                :class="column.kind === 'text' ? 'justify-start' : 'justify-end'"
                :title="column.hint"
                @click="toggleSort(column.key)"
              >
                <span class="whitespace-normal text-[11px] font-semibold uppercase tracking-[0.07em] leading-tight">
                  {{ column.label }}
                </span>
                <span v-if="column.unit" class="text-[10px] font-normal normal-case text-[#626873]">
                  {{ column.unit }}
                </span>
                <svg
                  viewBox="0 0 12 12"
                  fill="none"
                  class="h-2.5 w-2.5 shrink-0 transition"
                  :class="[
                    sortKey === column.key ? 'text-[#f0a13a]' : 'text-[#4d525c] opacity-0 group-hover:opacity-100',
                    sortKey === column.key && sortDirection === 'desc' ? 'rotate-180' : '',
                  ]"
                  aria-hidden="true"
                >
                  <path d="m2.5 7.5 3.5-3.5 3.5 3.5" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" />
                </svg>
              </button>
            </th>
          </tr>
        </thead>

        <tbody>
          <tr
            v-for="(player, index) in sortedRows"
            :key="`${player.steamId}-${player.name}`"
            class="group transition-colors hover:bg-white/[0.025]"
          >
            <td
              v-for="column in visibleColumns"
              :key="column.key"
              class="border-b border-[#1e2229] px-3 py-3 font-mono text-[13px] tabular-nums"
              :class="[
                index === sortedRows.length - 1 ? 'border-b-0' : '',
                column.key === 'name'
                  ? 'sticky left-0 z-20 border-r border-[#23262d] bg-[#0e1014] text-left transition-colors group-hover:bg-[#13161c]'
                  : column.kind === 'text'
                    ? 'text-left text-[#c5c9d0]'
                    : 'text-right text-[#c5c9d0]',
                column.key === 'hitPercent' ? 'font-semibold text-[#e8eaee]' : '',
              ]"
              :style="{ minWidth: `${column.width}px` }"
            >
              <template v-if="column.key === 'team'">
                <span class="inline-flex items-center gap-2 font-sans text-[13px] font-medium text-[#d7dae0]">
                  <span class="h-1.5 w-1.5 rounded-full" :class="teamDotClass(player.team)"></span>
                  {{ player.team }}
                </span>
              </template>

              <template v-else-if="column.key === 'name'">
                <div class="flex items-center gap-2">
                  <span class="max-w-[190px] truncate font-sans font-medium text-[#eef0f3]" :title="player.steamId || player.name">
                    {{ player.name }}
                  </span>
                  <span
                    v-if="player.isBot"
                    class="rounded border border-white/10 bg-white/5 px-1 py-0.5 font-sans text-[9px] font-semibold uppercase tracking-wide text-[#8d929d]"
                  >
                    Bot
                  </span>
                </div>
                <p class="mt-0.5 font-sans text-[11px] text-[#6f7580]">
                  {{ player.duels > 0 ? `${player.won}W · ${player.duels - player.won}L` : "No duels" }}
                </p>
              </template>

              <template v-else>
                {{ formatValue(column, player) }}
              </template>
            </td>
          </tr>

          <tr v-if="sortedRows.length === 0">
            <td :colspan="visibleColumns.length" class="px-4 py-10 text-center text-sm text-[#6f7580]">
              No players match the current filters.
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div class="flex flex-wrap items-center justify-between gap-2 border-t border-[#23262d] px-4 py-2.5 text-[11px] text-[#6f7580] sm:px-5">
      <span>
        Sorted by
        <span class="text-[#aeb3bc]">{{ sortedLabel }}</span>
        {{ sortDirection === "asc" ? "ascending" : "descending" }}
      </span>
      <span title="CSV export follows the current filters, sort order and visible columns.">
        CSV follows filters, sorting and visible columns
      </span>
    </div>
  </section>
</template>

<script setup lang="ts">
import type { MatchSummary } from "../types";
import {
  formatDuration,
  formatInt,
  formatParseTime,
  prettyMap,
} from "../lib/format";

defineProps<{
  match: MatchSummary;
}>();
</script>

<template>
  <section class="rise-in grid gap-4 lg:grid-cols-[1.35fr_1fr]">
    <div class="panel relative overflow-hidden p-5 sm:p-6">
      <div
        class="pointer-events-none absolute -right-16 -top-20 h-56 w-56 rounded-full bg-[#f0a13a]/10 blur-3xl"
      ></div>

      <div class="relative">
        <div class="flex flex-wrap items-start justify-between gap-3">
          <div>
            <p class="eyebrow">{{ match.demoCount > 1 ? "Aggregated report" : "Match report" }}</p>
            <h1 class="mt-1 text-3xl font-semibold tracking-tight sm:text-4xl">
              {{ prettyMap(match.map) }}
            </h1>
          </div>
          <div class="flex flex-wrap items-center gap-2">
            <div
              v-if="match.demoCount > 1"
              class="inline-flex items-center gap-2 rounded-full border border-[#f0a13a]/20 bg-[#f0a13a]/[0.07] px-3 py-1.5 text-[11px] font-medium text-[#f0c27a]"
            >
              {{ match.demoCount }} demos aggregated
            </div>
            <div
              class="inline-flex items-center gap-2 rounded-full border border-emerald-400/20 bg-emerald-400/[0.07] px-3 py-1.5 text-[11px] font-medium text-emerald-300"
            >
              <span class="relative flex h-1.5 w-1.5">
                <span class="absolute inline-flex h-full w-full animate-ping rounded-full bg-emerald-400 opacity-60"></span>
                <span class="relative inline-flex h-1.5 w-1.5 rounded-full bg-emerald-400"></span>
              </span>
              Analyzed locally
            </div>
          </div>
        </div>

        <div v-if="match.demoCount === 1" class="mt-8 grid grid-cols-[1fr_auto_1fr] items-center gap-3">
          <div class="text-left">
            <p class="text-[11px] font-semibold uppercase tracking-[0.16em] text-sky-300">Counter-Terrorists</p>
            <p class="mt-1 font-mono text-4xl font-semibold leading-none tracking-tight text-sky-200 sm:text-5xl">
              {{ match.scoreCt ?? "—" }}
            </p>
          </div>
          <div class="px-2 text-center">
            <p class="font-mono text-xl text-[#4d525c]">:</p>
            <p class="mt-1 text-[10px] uppercase tracking-[0.16em] text-[#6f7580]">
              {{ match.rounds }} rounds
            </p>
          </div>
          <div class="text-right">
            <p class="text-[11px] font-semibold uppercase tracking-[0.16em] text-amber-300">Terrorists</p>
            <p class="mt-1 font-mono text-4xl font-semibold leading-none tracking-tight text-amber-200 sm:text-5xl">
              {{ match.scoreT ?? "—" }}
            </p>
          </div>
        </div>

        <div
          v-else
          class="mt-8 flex flex-wrap items-end justify-between gap-3 rounded-xl border border-[#2b2f37] bg-white/[0.015] px-4 py-4"
        >
          <div>
            <p class="eyebrow">Aggregated sample</p>
            <p class="mt-1 text-2xl font-semibold tracking-tight">
              {{ match.demoCount }} demos
            </p>
          </div>
          <p class="text-sm text-[#8d929d]">
            {{ match.rounds }} rounds total · player-level counters merged by Steam ID
          </p>
        </div>

        <div class="mt-8 flex flex-wrap items-center gap-x-4 gap-y-1.5 border-t border-[#23262d] pt-4 text-xs text-[#7f8590]">
          <span class="max-w-full truncate font-mono text-[#aeb3bc]" :title="match.fileName">
            {{ match.fileName }}
          </span>
          <span class="h-1 w-1 rounded-full bg-[#4a4f59]"></span>
          <span class="truncate" :title="match.server">{{ match.server || "Unknown server" }}</span>
        </div>
      </div>
    </div>

    <div class="grid grid-cols-2 gap-3">
      <div class="panel-soft flex flex-col justify-between px-4 py-4">
        <p class="eyebrow">Demos</p>
        <p class="mt-3 font-mono text-2xl font-semibold text-[#eef0f3]">
          {{ formatInt(match.demoCount) }}
        </p>
      </div>
      <div class="panel-soft flex flex-col justify-between px-4 py-4">
        <p class="eyebrow">Rounds</p>
        <p class="mt-3 font-mono text-2xl font-semibold text-[#eef0f3]">
          {{ formatInt(match.rounds) }}
        </p>
      </div>
      <div class="panel-soft flex flex-col justify-between px-4 py-4">
        <p class="eyebrow">Duration</p>
        <p class="mt-3 font-mono text-2xl font-semibold text-[#eef0f3]">
          {{ formatDuration(match.durationSeconds) }}
        </p>
      </div>
      <div class="panel-soft flex flex-col justify-between px-4 py-4">
        <p class="eyebrow">Parse time</p>
        <p class="mt-3 font-mono text-2xl font-semibold text-[#eef0f3]">
          {{ formatParseTime(match.parseMilliseconds) }}
        </p>
      </div>
      <div class="panel-soft flex flex-col justify-between px-4 py-4">
        <p class="eyebrow">Demo build</p>
        <p class="mt-3 font-mono text-2xl font-semibold text-[#eef0f3]">
          {{ match.demoBuild || "—" }}
        </p>
      </div>
      <div class="panel-soft flex flex-col justify-between px-4 py-4">
        <p class="eyebrow">Input data</p>
        <p class="mt-3 text-sm text-[#c3c7ce]">
          {{ match.hasUserCommands ? "Full input commands" : "Networked buttons (fallback)" }}
        </p>
      </div>
    </div>
  </section>
</template>

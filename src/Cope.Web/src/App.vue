<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from "vue";
import type { MatchAnalysis } from "./types";
import { analyzeDemos } from "./api";
import { downloadCsv } from "./lib/csv";
import { columns as allColumns } from "./lib/columns";
import { prettyMap } from "./lib/format";
import UploadPanel from "./components/UploadPanel.vue";
import MatchOverview from "./components/MatchOverview.vue";
import StatsTable from "./components/StatsTable.vue";
import DefinitionsPanel from "./components/DefinitionsPanel.vue";

const result = ref<MatchAnalysis | null>(null);
const loading = ref(false);
const error = ref<string | null>(null);
const abortController = ref<AbortController | null>(null);
const tableRef = ref<InstanceType<typeof StatsTable> | null>(null);

const hasPlayers = computed(() => (result.value?.players.length ?? 0) > 0);

async function handleAnalyze(files: File[]) {
  abortController.value?.abort();
  const controller = new AbortController();
  abortController.value = controller;

  loading.value = true;
  error.value = null;

  try {
    const analysis = await analyzeDemos(files, controller.signal);
    if (!controller.signal.aborted) {
      result.value = analysis;
    }
  } catch (caught) {
    if (caught instanceof DOMException && caught.name === "AbortError") {
      return;
    }

    error.value =
      caught instanceof Error ? caught.message : "Something went wrong while reading the demo.";
  } finally {
    if (abortController.value === controller) {
      loading.value = false;
    }
  }
}

function cancelAnalysis() {
  abortController.value?.abort();
  loading.value = false;
}

function reset() {
  abortController.value?.abort();
  abortController.value = null;
  loading.value = false;
  error.value = null;
  result.value = null;
}

function exportCsv() {
  if (!result.value) return;

  const rows = tableRef.value?.getRows() ?? result.value.players;
  const columns = tableRef.value?.getColumns() ?? allColumns;
  if (rows.length === 0) return;

  const map = result.value.match.map.replace(/[^a-z0-9_-]+/gi, "-");
  const date = new Date().toISOString().slice(0, 10);
  downloadCsv(rows, columns, `cope-${map}-${date}.csv`);
}

onBeforeUnmount(() => abortController.value?.abort());
</script>

<template>
  <div class="min-h-dvh">
    <header class="mx-auto max-w-[1520px] px-4 pb-2 pt-6 sm:px-6 sm:pt-8">
      <div class="flex items-center justify-between gap-4">
        <div class="flex items-center gap-3">
          <div
            class="flex h-10 w-10 items-center justify-center rounded-xl border border-[#f0a13a]/30 bg-gradient-to-b from-[#f0a13a]/20 to-[#f0a13a]/5 text-[#f0a13a] shadow-[0_0_30px_rgba(240,161,58,0.12)]"
          >
            <svg viewBox="0 0 24 24" fill="none" class="h-5 w-5" aria-hidden="true">
              <circle cx="12" cy="12" r="6.5" stroke="currentColor" stroke-width="1.6" />
              <path d="M12 2v4.5M12 17.5V22M2 12h4.5M17.5 12H22" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
              <circle cx="12" cy="12" r="1.4" fill="currentColor" />
            </svg>
          </div>
          <div>
            <div class="flex items-center gap-2">
              <span class="text-lg font-bold tracking-[0.14em] text-[#f2f3f5]">COPE</span>
              <span class="rounded border border-[#343841] bg-white/[0.03] px-1.5 py-0.5 text-[9px] font-semibold tracking-[0.12em] text-[#8d929d]">
                CS2
              </span>
            </div>
            <p class="text-[11px] text-[#6f7580]">Counter-Strike demo intelligence, locally</p>
          </div>
        </div>

        <div class="flex items-center gap-2">
          <div
            class="hidden items-center gap-2 rounded-full border border-[#2b2f37] bg-white/[0.02] px-3 py-1.5 text-[11px] text-[#8d929d] sm:flex"
          >
            <svg viewBox="0 0 24 24" fill="none" class="h-3.5 w-3.5 text-emerald-400" aria-hidden="true">
              <path d="M12 3 5 6v5c0 4.4 3 8.4 7 9.5 4-1.1 7-5.1 7-9.5V6l-7-3Z" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round" />
              <path d="m9 12 2 2 4-4" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
            Local-only analysis
          </div>
          <a
            href="https://github.com/saul/demofile-net"
            target="_blank"
            rel="noreferrer"
            class="focus-ring hidden rounded-lg border border-[#2b2f37] px-3 py-1.5 text-[11px] text-[#8d929d] transition hover:border-[#3d424c] hover:text-[#c3c7ce] sm:block"
            title="Powered by DemoFile.Net"
          >
            DemoFile.Net
          </a>
        </div>
      </div>
    </header>

    <main class="mx-auto max-w-[1520px] px-4 pb-16 pt-6 sm:px-6 sm:pt-8">
      <template v-if="result">
        <div class="mb-4 flex flex-wrap items-center justify-between gap-3">
          <div>
            <p class="eyebrow">Results</p>
            <h2 class="mt-0.5 text-lg font-semibold tracking-tight">
              {{ prettyMap(result.match.map) }} · {{ result.players.length }} players
              <span v-if="result.match.demoCount > 1" class="text-[#8d929d]">
                · {{ result.match.demoCount }} demos
              </span>
            </h2>
          </div>
          <div class="flex items-center gap-2">
            <button
              type="button"
              class="focus-ring inline-flex items-center gap-2 rounded-lg border border-[#343841] bg-white/[0.02] px-3.5 py-2 text-sm text-[#c3c7ce] transition hover:border-[#444a55] hover:bg-white/[0.04]"
              @click="reset"
            >
              <svg viewBox="0 0 24 24" fill="none" class="h-4 w-4" aria-hidden="true">
                <path d="M4 7v5h5M20 17v-5h-5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
                <path d="M5.5 16a7.5 7.5 0 0 0 12.6 1M18.5 8A7.5 7.5 0 0 0 6 7" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
              </svg>
              New demo
            </button>
            <button
              type="button"
              class="focus-ring inline-flex items-center gap-2 rounded-lg bg-[#f0a13a] px-3.5 py-2 text-sm font-semibold text-[#17120a] transition hover:bg-[#f6b45b] disabled:cursor-not-allowed disabled:opacity-50"
              :disabled="!hasPlayers"
              @click="exportCsv"
            >
              <svg viewBox="0 0 24 24" fill="none" class="h-4 w-4" aria-hidden="true">
                <path d="M12 4v11m0 0 4-4m-4 4-4-4" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" />
                <path d="M5 19h14" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" />
              </svg>
              Export CSV
            </button>
          </div>
        </div>

        <MatchOverview :match="result.match" />

        <div
          v-if="error"
          class="mt-4 flex items-start gap-2.5 rounded-lg border border-red-500/25 bg-red-500/[0.07] px-4 py-3 text-sm text-red-200"
        >
          <svg viewBox="0 0 24 24" fill="none" class="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true">
            <path d="M12 8v5m0 3.5v.5M10.3 3.9 2.7 17a2 2 0 0 0 1.7 3h15.2a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0Z" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" />
          </svg>
          {{ error }}
        </div>

        <div
          v-if="result.warnings.length > 0"
          class="mt-4 rounded-lg border border-amber-400/20 bg-amber-400/[0.055] px-4 py-3"
        >
          <div class="flex items-start gap-2.5">
            <svg viewBox="0 0 24 24" fill="none" class="mt-0.5 h-4 w-4 shrink-0 text-amber-300" aria-hidden="true">
              <circle cx="12" cy="12" r="9" stroke="currentColor" stroke-width="1.5" />
              <path d="M12 8v4.5m0 3v.5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" />
            </svg>
            <div class="space-y-1 text-[13px] leading-relaxed text-amber-100/90">
              <p v-for="warning in result.warnings" :key="warning">{{ warning }}</p>
            </div>
          </div>
        </div>

        <div class="mt-4">
          <StatsTable ref="tableRef" :players="result.players" />
        </div>

        <DefinitionsPanel />
      </template>

      <UploadPanel
        v-else
        :loading="loading"
        :error="error"
        @analyze="handleAnalyze"
        @cancel="cancelAnalysis"
        @clear-error="error = null"
      />
    </main>

    <footer class="mx-auto max-w-[1520px] border-t border-[#1d2026] px-4 py-5 text-[11px] text-[#5c616b] sm:px-6">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <span>COPE · built on DemoFile.Net · demos are deleted after analysis</span>
        <span class="font-mono">tickrate 64 · no database · no accounts</span>
      </div>
    </footer>
  </div>
</template>

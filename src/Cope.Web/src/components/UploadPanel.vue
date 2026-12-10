<script setup lang="ts">
import { computed, ref } from "vue";
import { formatBytes } from "../lib/format";

const props = defineProps<{
  loading: boolean;
  error: string | null;
}>();

const emit = defineEmits<{
  analyze: [files: File[]];
  cancel: [];
  clearError: [];
}>();

const input = ref<HTMLInputElement | null>(null);
const selectedFiles = ref<File[]>([]);
const dragOver = ref(false);
const localError = ref<string | null>(null);

const message = computed(() => props.error ?? localError.value);
const totalSize = computed(() =>
  selectedFiles.value.reduce((sum, file) => sum + file.size, 0),
);
const selectedSize = computed(() =>
  selectedFiles.value.length > 0 ? formatBytes(totalSize.value) : "",
);
const visibleFiles = computed(() => selectedFiles.value.slice(0, 4));
const hiddenCount = computed(() => Math.max(0, selectedFiles.value.length - 4));

const allowedSuffixes = [".dem", ".zip", ".rar", ".bz2", ".gz", ".zst"];
const maxTotalBytes = 4 * 1024 * 1024 * 1024;

function openPicker() {
  if (!props.loading) input.value?.click();
}

function isSupported(fileName: string): boolean {
  const lower = fileName.toLowerCase();
  return allowedSuffixes.some((suffix) => lower.endsWith(suffix));
}

function chooseFiles(files: File[]) {
  if (files.length === 0) return;

  localError.value = null;

  if (files.length > 25) {
    selectedFiles.value = [];
    localError.value = "Select at most 25 files at a time.";
    return;
  }

  const unsupported = files.find((file) => !isSupported(file.name));
  if (unsupported) {
    selectedFiles.value = [];
    localError.value = `'${unsupported.name}' is not supported. Use .dem, .zip, .rar, .bz2, .gz or .zst.`;
    return;
  }

  const total = files.reduce((sum, file) => sum + file.size, 0);
  if (total > maxTotalBytes) {
    selectedFiles.value = [];
    localError.value = "The combined upload is larger than the 4 GB limit.";
    return;
  }

  selectedFiles.value = files;
  emit("clearError");
}

function onInput(event: Event) {
  const target = event.target as HTMLInputElement;
  chooseFiles(Array.from(target.files ?? []));
  target.value = "";
}

function onDrop(event: DragEvent) {
  dragOver.value = false;
  if (props.loading) return;
  chooseFiles(Array.from(event.dataTransfer?.files ?? []));
}

function onKeydown(event: KeyboardEvent) {
  if (event.key === "Enter" || event.key === " ") {
    event.preventDefault();
    openPicker();
  }
}

function removeFile(index: number) {
  if (props.loading) return;
  selectedFiles.value = selectedFiles.value.filter((_, position) => position !== index);
}

function startAnalysis() {
  if (selectedFiles.value.length > 0 && !props.loading) {
    emit("analyze", selectedFiles.value);
  }
}
</script>

<template>
  <section class="rise-in mx-auto max-w-3xl">
    <div
      class="panel relative overflow-hidden p-6 sm:p-10"
      :class="dragOver ? 'border-[#f0a13a]/60' : ''"
      @dragover.prevent="dragOver = true"
      @dragleave.prevent="dragOver = false"
      @drop.prevent="onDrop"
    >
      <div
        class="pointer-events-none absolute -right-20 -top-24 h-64 w-64 rounded-full bg-[#f0a13a]/10 blur-3xl"
      ></div>

      <div class="relative">
        <div class="mb-8 flex items-center gap-3">
          <div
            class="flex h-11 w-11 items-center justify-center rounded-xl border border-[#f0a13a]/30 bg-[#f0a13a]/10 text-[#f0a13a]"
          >
            <svg viewBox="0 0 24 24" fill="none" class="h-6 w-6" aria-hidden="true">
              <circle cx="12" cy="12" r="7" stroke="currentColor" stroke-width="1.5" />
              <path d="M12 2v4M12 18v4M2 12h4M18 12h4" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" />
              <circle cx="12" cy="12" r="1.5" fill="currentColor" />
            </svg>
          </div>
          <div>
            <p class="eyebrow">Demo intake</p>
            <h2 class="text-lg font-semibold tracking-tight">Drop CS2 demos or archives</h2>
          </div>
        </div>

        <div
          role="button"
          tabindex="0"
          class="focus-ring group flex cursor-pointer flex-col items-center justify-center rounded-xl border border-dashed px-5 py-12 text-center transition"
          :class="
            dragOver
              ? 'border-[#f0a13a]/70 bg-[#f0a13a]/[0.06]'
              : 'border-[#343841] bg-black/15 hover:border-[#f0a13a]/50 hover:bg-white/[0.02]'
          "
          @click="openPicker"
          @keydown="onKeydown"
        >
          <div
            class="mb-4 flex h-14 w-14 items-center justify-center rounded-full border border-[#343841] bg-[#12151a] text-[#f0a13a] transition group-hover:border-[#f0a13a]/40"
          >
            <svg viewBox="0 0 24 24" fill="none" class="h-6 w-6" aria-hidden="true">
              <path d="M12 16V4m0 0L7.5 8.5M12 4l4.5 4.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
              <path d="M4 15v3.5A1.5 1.5 0 0 0 5.5 20h13a1.5 1.5 0 0 0 1.5-1.5V15" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
            </svg>
          </div>
          <p class="text-base font-semibold">
            {{ dragOver ? "Release to add files" : "Drag & drop demos or archives" }}
          </p>
          <p class="mt-1.5 max-w-md text-sm text-[#8d929d]">
            Or click to browse. Select multiple demos to build a larger sample.
            Everything stays on this machine.
          </p>
          <div class="mt-6 flex flex-wrap items-center justify-center gap-x-3 gap-y-1 text-[11px] text-[#6f7580]">
            <span class="font-mono">.dem</span>
            <span class="font-mono">.zip</span>
            <span class="font-mono">.rar</span>
            <span class="font-mono">.bz2</span>
            <span class="font-mono">.gz</span>
            <span class="font-mono">.zst</span>
            <span class="h-1 w-1 rounded-full bg-[#4a4f59]"></span>
            <span>up to 4 GB total</span>
          </div>
        </div>

        <input
          ref="input"
          type="file"
          accept=".dem,.zip,.rar,.bz2,.gz,.zst"
          multiple
          class="hidden"
          @change="onInput"
        />

        <div
          v-if="message"
          class="mt-4 flex items-start gap-2.5 rounded-lg border border-red-500/25 bg-red-500/[0.07] px-3.5 py-3 text-sm text-red-200"
        >
          <svg viewBox="0 0 24 24" fill="none" class="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true">
            <path d="M12 8v5m0 3.5v.5M10.3 3.9 2.7 17a2 2 0 0 0 1.7 3h15.2a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0Z" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" />
          </svg>
          <span>{{ message }}</span>
        </div>

        <div
          v-if="selectedFiles.length > 0"
          class="mt-4 rounded-lg border border-[#2c3038] bg-[#12151a] px-4 py-3"
        >
          <div class="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
            <div>
              <p class="text-sm font-medium">
                {{ selectedFiles.length }} {{ selectedFiles.length === 1 ? "file" : "files" }}
                <span class="text-[#7f8590]">· {{ selectedSize }}</span>
              </p>
              <p class="text-xs text-[#7f8590]">
                Raw demos and archives are combined into one sample.
              </p>
            </div>

            <div class="flex items-center gap-2">
              <button
                v-if="loading"
                type="button"
                class="focus-ring rounded-lg border border-[#343841] px-3 py-2 text-sm text-[#c3c7ce] transition hover:bg-white/5"
                @click="emit('cancel')"
              >
                Cancel
              </button>
              <button
                v-else
                type="button"
                class="focus-ring inline-flex items-center gap-2 rounded-lg bg-[#f0a13a] px-4 py-2 text-sm font-semibold text-[#17120a] transition hover:bg-[#f6b45b] disabled:cursor-not-allowed disabled:opacity-50"
                :disabled="loading"
                @click="startAnalysis"
              >
                Analyze {{ selectedFiles.length }} {{ selectedFiles.length === 1 ? "file" : "files" }}
                <svg viewBox="0 0 24 24" fill="none" class="h-4 w-4" aria-hidden="true">
                  <path d="M5 12h14m-5-5 5 5-5 5" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" />
                </svg>
              </button>
            </div>
          </div>

          <div class="mt-3 space-y-1.5">
            <div
              v-for="(file, index) in visibleFiles"
              :key="`${file.name}-${file.size}-${index}`"
              class="flex items-center justify-between gap-3 rounded-md border border-[#23262d] bg-black/20 px-2.5 py-1.5 text-xs"
            >
              <div class="flex min-w-0 items-center gap-2">
                <svg viewBox="0 0 24 24" fill="none" class="h-3.5 w-3.5 shrink-0 text-[#f0a13a]" aria-hidden="true">
                  <path d="M6 2.75h7l5 5V21.25H6z" stroke="currentColor" stroke-width="1.4" stroke-linejoin="round" />
                  <path d="M13 2.75v5h5" stroke="currentColor" stroke-width="1.4" stroke-linejoin="round" />
                </svg>
                <span class="truncate text-[#c3c7ce]" :title="file.name">{{ file.name }}</span>
                <span class="shrink-0 text-[#6f7580]">{{ formatBytes(file.size) }}</span>
              </div>
              <button
                v-if="!loading"
                type="button"
                class="focus-ring shrink-0 rounded p-1 text-[#7f8590] transition hover:bg-white/5 hover:text-red-300"
                :aria-label="`Remove ${file.name}`"
                @click="removeFile(index)"
              >
                <svg viewBox="0 0 24 24" fill="none" class="h-3.5 w-3.5" aria-hidden="true">
                  <path d="m7 7 10 10M17 7 7 17" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
                </svg>
              </button>
            </div>
            <p v-if="hiddenCount > 0" class="px-1 text-[11px] text-[#6f7580]">
              +{{ hiddenCount }} more {{ hiddenCount === 1 ? "file" : "files" }}
            </p>
          </div>
        </div>

        <div v-if="loading" class="mt-5">
          <div class="mb-2 flex items-center justify-between text-xs">
            <span class="flex items-center gap-2 text-[#c3c7ce]">
              <svg viewBox="0 0 24 24" fill="none" class="spin h-4 w-4 text-[#f0a13a]" aria-hidden="true">
                <path d="M21 12a9 9 0 1 1-3.1-6.8" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" />
              </svg>
              Expanding archives and parsing rounds, shots and duels…
            </span>
            <span class="text-[#6f7580]">larger samples take a few seconds</span>
          </div>
          <div class="h-1.5 overflow-hidden rounded-full bg-[#20242b]">
            <div class="scanline h-full w-full bg-[#f0a13a]/25"></div>
          </div>
        </div>
      </div>
    </div>

    <div class="mt-5 grid gap-3 sm:grid-cols-3">
      <div class="panel-soft px-4 py-3.5">
        <p class="eyebrow mb-1">01 · Upload</p>
        <p class="text-sm text-[#c3c7ce]">Pick one or more demos, or a zip containing several.</p>
      </div>
      <div class="panel-soft px-4 py-3.5">
        <p class="eyebrow mb-1">02 · Aggregate</p>
        <p class="text-sm text-[#c3c7ce]">Stats are merged per Steam ID for a bigger sample.</p>
      </div>
      <div class="panel-soft px-4 py-3.5">
        <p class="eyebrow mb-1">03 · Sort & export</p>
        <p class="text-sm text-[#c3c7ce]">Click a header to sort, or download the table as CSV.</p>
      </div>
    </div>
  </section>
</template>

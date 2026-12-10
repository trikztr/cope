<script setup lang="ts">
const definitions = [
  {
    term: "Demos / sample size",
    body: "The number of uploaded demos that include this player. Raw counters are summed across demos by Steam ID, then percentages are recalculated from those totals rather than averaged across matches.",
  },
  {
    term: "Team",
    body: "Team A is every player first seen on CT; Team B is every player first seen on T. This keeps each roster grouped when the teams swap sides at halftime. Players in more than one demo show Mixed because Team A/B labels are per demo.",
  },
  {
    term: "Duels / Duels won / Duel win %",
    body: "Every non-suicide kill is one duel for the winner and one for the victim. Duels won = kills. Duel win % = duels won ÷ (kills + deaths).",
  },
  {
    term: "Shots / Hits / Missed / Hit %",
    body: "Gun bullets only — knives, grenades and utility are excluded. A shot counts as a hit when it produces at least one player_hurt event. One shotgun trigger pull is one shot and one hit, even if several pellets connect.",
  },
  {
    term: "Shots inaccurate",
    body: "The number of shots taken above the 34% movement-speed threshold. This is the same classification used by Inaccurate %.",
  },
  {
    term: "Accuracy % / Missed per duel",
    body: "Accuracy % is hits ÷ shots fired during duels, where a duel is the 5 seconds before a kill or death. Missed per duel is missed shots ÷ duels. Hit % remains the overall accuracy across every gun shot, not just duels.",
  },
  {
    term: "Accuracy in won / lost duels",
    body: "For each kill, the killer's shots in the 5 seconds before the kill count toward won-duel accuracy. The victim's shots in the 5 seconds before death count toward lost-duel accuracy. A multi-kill can therefore include the same shot in more than one duel.",
  },
  {
    term: "Inaccurate %",
    body: "Shots fired while moving faster than 34% of the weapon's max speed. 34% is the point where CS2 movement inaccuracy starts. Speed is derived from position changes because CS2 demos do not network player velocity.",
  },
  {
    term: "Inaccurate hit %",
    body: "Of the inaccurate shots, the share that still dealt damage.",
  },
  {
    term: "First shot metrics",
    body: "A first shot is the first trigger pull after at least 0.5 seconds without shooting. First-shot speed is the horizontal speed on that shot. Stopped % is the share below the 34% speed threshold.",
  },
  {
    term: "Avg speed 2s",
    body: "The average horizontal speed during the two seconds before each shot, averaged across all shots.",
  },
  {
    term: "APM",
    body: "Discrete inputs (movement, attack, jump, crouch, walk, reload, use, zoom) plus weapon-slot changes, per minute of live round time while alive. Demos recorded after 2026-11-11 use full input commands; older demos fall back to networked button states.",
  },
];
</script>

<template>
  <details class="panel group mt-4 overflow-hidden">
    <summary
      class="focus-ring flex cursor-pointer list-none items-center justify-between gap-3 px-4 py-3.5 sm:px-5 [&::-webkit-details-marker]:hidden"
    >
      <div class="flex items-center gap-2.5">
        <span
          class="flex h-7 w-7 items-center justify-center rounded-md border border-[#343841] bg-[#12151a] text-[#9aa0aa]"
        >
          <svg viewBox="0 0 24 24" fill="none" class="h-3.5 w-3.5" aria-hidden="true">
            <circle cx="12" cy="12" r="9" stroke="currentColor" stroke-width="1.5" />
            <path d="M12 11v5m0-8.5v.5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" />
          </svg>
        </span>
        <div>
          <p class="text-sm font-medium text-[#e8eaee]">How these stats are calculated</p>
          <p class="text-[11px] text-[#6f7580]">Definitions, thresholds and known limitations</p>
        </div>
      </div>
      <svg
        viewBox="0 0 24 24"
        fill="none"
        class="h-4 w-4 text-[#7f8590] transition-transform group-open:rotate-180"
        aria-hidden="true"
      >
        <path d="m6 9 6 6 6-6" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
      </svg>
    </summary>

    <div class="grid gap-px border-t border-[#23262d] bg-[#23262d] sm:grid-cols-2">
      <div
        v-for="definition in definitions"
        :key="definition.term"
        class="bg-[#0e1014] px-4 py-4 sm:px-5"
      >
        <h3 class="text-xs font-semibold uppercase tracking-[0.08em] text-[#f0a13a]/90">
          {{ definition.term }}
        </h3>
        <p class="mt-2 text-[13px] leading-relaxed text-[#aeb3bc]">
          {{ definition.body }}
        </p>
      </div>
      <div class="bg-[#0e1014] px-4 py-4 sm:col-span-2 sm:px-5">
        <h3 class="text-xs font-semibold uppercase tracking-[0.08em] text-[#f0a13a]/90">
          Scope & limitations
        </h3>
        <p class="mt-2 text-[13px] leading-relaxed text-[#aeb3bc]">
          Warmup and freeze time are excluded when the demo contains round events.
          Shots are not filtered by whether an enemy was visible, so wallbangs and
          smoke spam are included. Crouching is not treated specially. Accuracy and
          speed are approximations derived from server position updates, and duel
          accuracy uses a 5-second window rather than exact target attribution.
          Multi-demo rows are aggregated by Steam ID; team becomes Mixed
          because those labels are per demo.
        </p>
      </div>
    </div>
  </details>
</template>

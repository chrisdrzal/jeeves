<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { CalendarDays, Clock, MapPin } from 'lucide-vue-next'

const sampleAppointments = [
  {
    dayOffset: 0,
    time: '10:30 AM',
    title: 'DEMO — Coffee with Jamie Example',
    location: 'The Fictional Corner Cafe',
  },
  {
    dayOffset: 1,
    time: 'All day',
    title: 'DEMO — Day off (sample event)',
    location: '',
  },
  {
    dayOffset: 3,
    time: '2:00 PM',
    title: 'DEMO — Project check-in',
    location: 'Imaginary Meeting Room',
  },
  {
    dayOffset: 5,
    time: '9:15 AM',
    title: 'DEMO — Dentist appointment',
    location: 'Sample Smile Dental',
  },
  {
    dayOffset: 6,
    time: '6:00 PM',
    title: 'DEMO — Dinner with the Example family',
    location: '123 Pretend Street',
  },
]

const today = ref(new Date())
const calendarDays = computed(() =>
  Array.from({ length: 7 }, (_, dayOffset) => {
    const date = new Date(today.value)
    date.setHours(0, 0, 0, 0)
    date.setDate(date.getDate() + dayOffset)

    return {
      date,
      appointments: sampleAppointments.filter((appointment) => appointment.dayOffset === dayOffset),
    }
  }),
)

let dateRefreshInterval: ReturnType<typeof setInterval>

onMounted(() => {
  dateRefreshInterval = setInterval(() => {
    today.value = new Date()
  }, 60_000)
})

onUnmounted(() => clearInterval(dateRefreshInterval))
</script>

<template>
  <section
    aria-labelledby="calendar-placeholder-title"
    class="overflow-hidden rounded-[28px] border border-slate-700/70 bg-[rgba(15,23,42,0.85)] shadow-inner shadow-slate-950/30"
  >
    <div class="border-b border-slate-700/70 bg-[#081d2a]/70 p-5 sm:p-6">
      <div class="flex flex-wrap items-start justify-between gap-4">
        <div class="flex items-center gap-3">
          <div class="flex h-12 w-12 items-center justify-center rounded-2xl bg-sky-500/15 text-sky-300 ring-1 ring-sky-400/30">
            <CalendarDays class="h-6 w-6" />
          </div>
          <div>
            <h2 id="calendar-placeholder-title" class="text-xl font-semibold text-slate-100 sm:text-2xl">
              Upcoming appointments
            </h2>
            <p class="mt-1 text-sm text-slate-400">Today and the next six days</p>
          </div>
        </div>
        <span class="rounded-full border border-amber-400/40 bg-amber-400/10 px-3 py-1.5 text-xs font-bold tracking-wide text-amber-200">
          UNDER CONSTRUCTION — DEMO DATA
        </span>
      </div>

      <p class="mt-5 rounded-xl border border-sky-400/30 bg-sky-500/10 px-4 py-3 text-sm font-medium leading-relaxed text-sky-100">
        TODO: Set up Google Calendar access through Home Assistant, authorize my Google account, and connect Jeeves to the calendar entities.
      </p>
    </div>

    <div class="grid grid-cols-1 gap-3 p-4 sm:grid-cols-2 lg:grid-cols-4 xl:grid-cols-7 sm:p-5">
      <article
        v-for="(day, index) in calendarDays"
        :key="day.date.toISOString()"
        class="min-h-40 rounded-2xl border p-3"
        :class="index === 0
          ? 'border-sky-400/50 bg-sky-500/[0.08]'
          : 'border-slate-700/80 bg-slate-900/50'"
      >
        <div class="border-b border-slate-700/70 pb-3">
          <div class="text-xs font-medium uppercase tracking-[0.14em] text-slate-400">
            {{ new Intl.DateTimeFormat(undefined, { weekday: 'short' }).format(day.date) }}
            <span v-if="index === 0" class="ml-1 text-sky-300">Today</span>
          </div>
          <div class="mt-1 text-lg font-semibold text-slate-100">
            {{ new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric' }).format(day.date) }}
          </div>
        </div>

        <div v-if="day.appointments.length" class="mt-3 space-y-2">
          <div
            v-for="appointment in day.appointments"
            :key="`${appointment.dayOffset}-${appointment.title}`"
            class="rounded-xl border border-sky-400/20 bg-sky-500/[0.08] p-2.5"
          >
            <div class="flex items-center gap-1.5 text-xs font-semibold text-sky-200">
              <Clock class="h-3.5 w-3.5 shrink-0" />
              <span>{{ appointment.time }}</span>
            </div>
            <p class="mt-1.5 text-sm font-medium leading-snug text-slate-100">
              {{ appointment.title }}
            </p>
            <div v-if="appointment.location" class="mt-1.5 flex items-start gap-1 text-xs leading-snug text-slate-400">
              <MapPin class="mt-0.5 h-3 w-3 shrink-0" />
              <span>{{ appointment.location }}</span>
            </div>
          </div>
        </div>
        <p v-else class="mt-3 text-sm text-slate-500">No appointments</p>
      </article>
    </div>
  </section>
</template>

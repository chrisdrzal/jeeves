<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { CalendarDays, Clock, MapPin, RefreshCw } from 'lucide-vue-next'
import { useHomeAssistantStore } from '@/stores/homeAssistant'
import type { HomeAssistantCalendarEvent } from '@/services/homeAssistantService'

type Appointment = HomeAssistantCalendarEvent & {
  key: string
  time: string
  calendarName: string
}

const ha = useHomeAssistantStore()
const today = ref(new Date())
const appointments = ref<Appointment[]>([])
const loading = ref(false)
const calendarError = ref('')
const calendarIds = computed(() =>
  Object.keys(ha.entities).filter((entityId) => entityId.startsWith('calendar.')),
)
const calendarQueryKey = computed(() => `${ha.connected}|${calendarIds.value.join(',')}`)

const calendarDays = computed(() =>
  Array.from({ length: 7 }, (_, dayOffset) => {
    const date = new Date(today.value)
    date.setHours(0, 0, 0, 0)
    date.setDate(date.getDate() + dayOffset)
    const dateKey = formatDate(date)

    return {
      date,
      appointments: appointments.value.filter(
        (appointment) => formatDate(parseCalendarDate(appointment.start)) === dateKey,
      ),
    }
  }),
)

function pad(value: number): string {
  return String(value).padStart(2, '0')
}

function formatDate(date: Date): string {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

function formatLocalDateTime(date: Date): string {
  return `${formatDate(date)} ${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`
}

function parseCalendarDate(value: string): Date {
  const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value)
  if (dateOnly) {
    return new Date(Number(dateOnly[1]), Number(dateOnly[2]) - 1, Number(dateOnly[3]))
  }

  return new Date(value.replace(' ', 'T'))
}

function formatAppointmentTime(value: string): string {
  if (/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return 'All day'
  }

  return new Intl.DateTimeFormat(undefined, {
    hour: 'numeric',
    minute: '2-digit',
  }).format(parseCalendarDate(value))
}

function calendarName(entityId: string): string {
  return String(ha.entities[entityId]?.attributes.friendly_name ?? entityId)
}

let refreshInterval: ReturnType<typeof setInterval>
let requestId = 0

async function refreshCalendar(): Promise<void> {
  today.value = new Date()
  const thisRequest = ++requestId

  if (!ha.connected || calendarIds.value.length === 0) {
    appointments.value = []
    calendarError.value = ''
    loading.value = false
    return
  }

  const start = new Date(today.value)
  start.setHours(0, 0, 0, 0)
  const end = new Date(start)
  end.setDate(end.getDate() + 7)

  loading.value = true
  calendarError.value = ''

  try {
    const eventsByCalendar = await ha.getCalendarEvents(
      calendarIds.value,
      formatLocalDateTime(start),
      formatLocalDateTime(end),
    )
    if (thisRequest !== requestId) return

    appointments.value = Object.entries(eventsByCalendar).flatMap(([entityId, events]) =>
      events.map((event) => ({
        ...event,
        key: `${entityId}-${event.start}-${event.summary}`,
        time: formatAppointmentTime(event.start),
        calendarName: calendarName(entityId),
      })),
    )
  } catch (cause) {
    if (thisRequest !== requestId) return
    calendarError.value = cause instanceof Error
      ? cause.message
      : `Could not load calendar events (${String(cause)})`
    appointments.value = []
  } finally {
    if (thisRequest === requestId) {
      loading.value = false
    }
  }
}

watch(calendarQueryKey, () => {
  void refreshCalendar()
}, { immediate: true })

onMounted(() => {
  refreshInterval = setInterval(() => {
    void refreshCalendar()
  }, 5 * 60_000)
})

onUnmounted(() => {
  clearInterval(refreshInterval)
  requestId += 1
})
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
            <p class="mt-1 text-sm text-slate-400">
              Today and the next six days
              <span v-if="ha.connected" class="text-emerald-400">· Home Assistant connected</span>
              <span v-else class="text-amber-300">· Home Assistant disconnected</span>
            </p>
          </div>
        </div>
        <div class="flex items-center gap-3">
          <span class="rounded-full border border-sky-400/40 bg-sky-400/10 px-3 py-1.5 text-xs font-bold tracking-wide text-sky-200">
            HOME ASSISTANT · READ ONLY
          </span>
          <button
            type="button"
            class="rounded-lg border border-slate-600/70 bg-slate-800/70 p-2 text-slate-300 transition hover:bg-slate-700 disabled:cursor-not-allowed disabled:opacity-50"
            :disabled="!ha.connected || loading || calendarIds.length === 0"
            aria-label="Refresh calendar events"
            @click="refreshCalendar"
          >
            <RefreshCw class="h-4 w-4" :class="{ 'animate-spin': loading }" />
          </button>
        </div>
      </div>
      <p v-if="calendarError || ha.error" role="alert" class="mt-4 text-sm text-rose-300">
        {{ calendarError || ha.error }}
      </p>
      <div v-else-if="!ha.connected" class="mt-4">
        <p class="text-sm text-slate-400">Connect Home Assistant to load your calendar events.</p>
        <button
          v-if="!ha.started"
          type="button"
          class="mt-3 rounded-lg border border-sky-500/50 bg-sky-500/20 px-4 py-2 text-sm font-medium text-sky-100 disabled:opacity-50"
          :disabled="ha.connecting"
          @click="ha.connect()"
        >
          {{ ha.connecting ? 'Connecting…' : 'Connect Home Assistant' }}
        </button>
      </div>
      <p v-else-if="calendarIds.length === 0" class="mt-4 text-sm text-slate-400">
        No calendar entities were found in Home Assistant. Check the Google Calendar integration in Home Assistant.
      </p>
      <p v-else-if="loading" class="mt-4 text-sm text-slate-400">
        Loading calendar events…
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
            :key="appointment.key"
            class="rounded-xl border border-sky-400/20 bg-sky-500/[0.08] p-2.5"
          >
            <div class="flex items-center gap-1.5 text-xs font-semibold text-sky-200">
              <Clock class="h-3.5 w-3.5 shrink-0" />
              <span>{{ appointment.time }}</span>
            </div>
            <p class="mt-1.5 text-sm font-medium leading-snug text-slate-100">
              {{ appointment.summary }}
            </p>
            <div v-if="appointment.location" class="mt-1.5 flex items-start gap-1 text-xs leading-snug text-slate-400">
              <MapPin class="mt-0.5 h-3 w-3 shrink-0" />
              <span>{{ appointment.location }}</span>
            </div>
            <p class="mt-1.5 text-xs text-slate-500">{{ appointment.calendarName }}</p>
          </div>
        </div>
        <p v-else class="mt-3 text-sm text-slate-500">
          {{ loading ? 'Loading…' : 'No appointments' }}
        </p>
      </article>
    </div>
  </section>
</template>
